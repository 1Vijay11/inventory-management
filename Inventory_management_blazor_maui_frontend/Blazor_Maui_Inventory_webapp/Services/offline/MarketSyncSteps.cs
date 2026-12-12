using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// ═══════════════════════════════════════════════════════════════
//  The MARKET half of the sync engine.
// ═══════════════════════════════════════════════════════════════
// SyncEngine does the general work for every outbox row: pick the oldest Pending row, check whether it must wait
// (Blocked), mark it InFlight, send it, sort out the answer (retry later / Failed / done).
// For a market row it asks THIS class the two market-specific questions:
//   1. BuildRequest       — "which URL, which method, which body?"
//   2. HandleSuccessAsync — "the server said yes: what do we change on the phone?"
// Same shape as the product code inside SyncEngine. It lives in its own file so SyncEngine.cs doesn't grow to
// 1000 lines, and so every market sync rule is in one place.
public class MarketSyncSteps
{
	private readonly Logger _log;
	private readonly IOutboxService _outbox;
	private readonly IMarketService _markets;
	private readonly ISaleService _sales;

	public MarketSyncSteps(LogService logService, IOutboxService outbox, IMarketService markets, ISaleService sales)
	{
		_log = logService.GetLogger(nameof(MarketSyncSteps));
		_outbox = outbox;
		_markets = markets;
		_sales = sales;
	}

	// Is this one of ours? (Market, sale and expense rows.)
	public static bool Handles(OutboxOperation operation)
	{
		var kind = OutboxOperationInfo.KindOf(operation);
		return kind == OutboxEntityKind.Market || kind == OutboxEntityKind.Sale || kind == OutboxEntityKind.Expense;
	}

	// ═══════════════════════════════════════════════════════════════
	//  1. THE REQUEST  (URLs and bodies: claude-notes/market-mode/02-backend-endpoints.md)
	// ═══════════════════════════════════════════════════════════════
	// Always build the URL from entry.EntityId, never from an id inside the payload: EntityId is what gets
	// rewritten when a phone-only id becomes a real one.

	public HttpRequestMessage BuildRequest(OutboxEntry entry)
	{
		switch (entry.Operation)
		{
			case OutboxOperation.StartMarket:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Post, "markets/create/", Read<StartMarketRequest>(entry));
			case OutboxOperation.EndMarket:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Post, $"markets/{entry.EntityId}/end/", new { });
			case OutboxOperation.UpdateMarketNotes:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Put, $"markets/{entry.EntityId}/update/", Read<SaveNotesRequest>(entry));

			case OutboxOperation.CreateExpense:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Post, "market-expenses/create/", Read<CreateExpenseRequest>(entry));
			case OutboxOperation.DeleteExpense:
				return SyncEngine.BuildDeleteRequest(entry, $"market-expenses/{entry.EntityId}/delete/");

			case OutboxOperation.CreateSale:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Post, "sales/create/", Read<SalePayload>(entry).Request);
			case OutboxOperation.UpdateSale:
				return SyncEngine.BuildJsonRequest(entry, HttpMethod.Put, $"sales/{entry.EntityId}/update/", Read<UpdateSaleRequest>(entry));
			case OutboxOperation.DeleteSale:
				return SyncEngine.BuildDeleteRequest(entry, $"sales/{entry.EntityId}/delete/");
			case OutboxOperation.RemoveSaleItem:
				return SyncEngine.BuildDeleteRequest(entry, $"sale-items/{Read<SaleItemPayload>(entry).SaleItemId}/delete/");

			default:
				throw new NotSupportedException($"MarketSyncSteps can't send {entry.Operation}.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  2. THE SERVER SAID YES
	// ═══════════════════════════════════════════════════════════════
	// Returns true = carry on with the next row, false = stop this round (we couldn't read the answer).
	// The order inside each case matters, and every step is safe to run twice: if the app dies half way, the row is
	// still there, it is sent again with the SAME idempotency key, the server replays its saved answer, and the
	// steps simply run again.

	public async Task<bool> HandleSuccessAsync(OutboxEntry entry, HttpResponseMessage response)
	{
		switch (entry.Operation)
		{
			case OutboxOperation.StartMarket:
				{
					var created = await response.Content.ReadJsonAsync<StartMarketResponse>();
					if (created is null) return await KeepForLaterAsync(entry);

					await _markets.ReplaceLocalMarketAsync(entry.EntityId, created);                               // 1. cache: -1 -> real id (+ the server's snapshot)
					await _outbox.ReplaceEntityIdAsync(OutboxEntityKind.Market, entry.EntityId, created.Market.Id); // 2. queued rows: -1 -> real id (also inside sale / expense payloads)
					await _outbox.RemoveAsync(entry.Id);                                                            // 3. done with this row
					return true;
				}

			case OutboxOperation.EndMarket:
			case OutboxOperation.UpdateMarketNotes:
				{
					var market = await response.Content.ReadJsonAsync<MarketModel>();
					await _outbox.RemoveAsync(entry.Id);
					if (market is not null) await _markets.ReconcileMarketAsync(market);   // only saved if nothing else is queued for it
					return true;
				}

			case OutboxOperation.CreateExpense:
				{
					var created = await response.Content.ReadJsonAsync<MarketExpenseModel>();
					if (created is null) return await KeepForLaterAsync(entry);

					await _markets.ReplaceLocalExpenseAsync(entry.EntityId, created);
					await _outbox.ReplaceEntityIdAsync(OutboxEntityKind.Expense, entry.EntityId, created.Id);
					await _outbox.RemoveAsync(entry.Id);
					return true;
				}

			case OutboxOperation.CreateSale:
				{
					var created = await response.Content.ReadJsonAsync<SaleWithItemsResponse>();
					if (created is null) return await KeepForLaterAsync(entry);
					LogStockClamped(created);   // F3b

					// Which phone-only line became which real line
					var realIdByLocalItemId = MatchSaleLines(Read<SalePayload>(entry), created);

					await _sales.ReplaceLocalSaleAsync(entry.EntityId, created, realIdByLocalItemId);              // 1. cache: sale + lines -> real ids
					await _outbox.ReplaceEntityIdAsync(OutboxEntityKind.Sale, entry.EntityId, created.Sale.Id);     // 2. queued rows for the sale -> real sale id
					await _outbox.ReplaceSaleItemIdsAsync(created.Sale.Id, realIdByLocalItemId);                    // 3. ...and inside them, the real line ids
					await _outbox.RemoveAsync(entry.Id);                                                            // 4. done with this row
					return true;
				}

			case OutboxOperation.UpdateSale:
			case OutboxOperation.RemoveSaleItem:
				{
					var sale = await response.Content.ReadJsonAsync<SaleWithItemsResponse>();
					if (sale is not null) LogStockClamped(sale);   // F3b
					await _outbox.RemoveAsync(entry.Id);
					if (sale is not null) await _sales.ReconcileSaleAsync(sale);   // only saved if nothing else is queued for it
					return true;
				}

			case OutboxOperation.DeleteExpense:
			case OutboxOperation.DeleteSale:
				{
					await _outbox.RemoveAsync(entry.Id);   // the cache already lost it when the user deleted it
					return true;
				}

			default:
				await _outbox.RemoveAsync(entry.Id);
				return true;
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  HELPERS
	// ═══════════════════════════════════════════════════════════════

	// The server said yes but we can't read its answer: put the row back and try again next round.
	// (The retry uses the same idempotency key, so the server just replays the same answer.)
	private async Task<bool> KeepForLaterAsync(OutboxEntry entry)
	{
		_log.Warn("Outbox entry {0} ({1}): server said yes but the reply couldn't be read. Will retry.", entry.Id, entry.Operation);
		entry.Status = OutboxStatus.Pending;
		await _outbox.SaveAsync(entry);
		return false;
	}

	// Phone-only line id -> real line id. Lines are matched by product: a sale never has the same product twice
	// (the cart keeps one line per product, and the server merges duplicates anyway).
	// F3b: the server says its stock for these products was lower than the quantity sold (it stopped at 0).
	// Only logged: the user was already told by the phone's own check when they saved the sale. If the two differ
	// (e.g. another device sold the same item), this line in the log is where to look.
	private void LogStockClamped(SaleWithItemsResponse sale)
	{
		if (sale.StockClampedProductIds.Count == 0) return;
		_log.Info("Server: stock for product(s) {0} was lower than the amount sold in sale {1}; it stopped at 0.",
			string.Join(", ", sale.StockClampedProductIds), sale.Sale.Id);
	}

	private static Dictionary<int, int> MatchSaleLines(SalePayload sent, SaleWithItemsResponse created)
	{
		var realIdByLocalId = new Dictionary<int, int>();
		for (var i = 0; i < sent.LocalItemIds.Count && i < sent.Request.Items.Count; i++)
		{
			var productId = sent.Request.Items[i].ProductId;
			var serverLine = created.Items.FirstOrDefault(item => item.ProductId == productId);
			if (serverLine is not null) realIdByLocalId[sent.LocalItemIds[i]] = serverLine.Id;
		}
		return realIdByLocalId;
	}

	// Payloads are saved with the default JSON settings (see OutboxService.EnqueueAsync), so read them the same way.
	private static T Read<T>(OutboxEntry entry)
	{
		return JsonSerializer.Deserialize<T>(entry.PayloadJson)
			?? throw new InvalidOperationException($"Outbox entry {entry.Id} has an unreadable payload.");
	}
}
