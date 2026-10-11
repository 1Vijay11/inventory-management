using System.Net;
using System.Text.Json;
using System.Net;
using System.Text;
using System.Text.Json;
using NLog;
using Blazor_Maui_Inventory_webapp.Http;
public class SyncEngine : ISyncEngine
{
	private static readonly Logger _log = LogManager.GetLogger("Sync");

	private readonly HttpClient _http;
	private readonly IOutboxService _outbox;
	private readonly IProductService _products;

	private readonly SemaphoreSlim _drainLock = new(1, 1);   // only one drain at a time
	private bool _started;

	public SyncEngine(HttpClient http, IOutboxService outbox, IProductService products)
	{
		_http = http;
		_outbox = outbox;
		_products = products;
	}

	public void Start()
	{
		if (_started) return;          // already running
		_started = true;
		_ = Task.Run(RunLoopAsync);    // fire and forget on a background thread
	}

	private async Task RunLoopAsync()
	{
		await _outbox.ResetInFlightAsync();                        // clean up after a crash
		var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));   // wakes up every 10 seconds
		while (await timer.WaitForNextTickAsync())
		{
			await DrainAsync();
		}
	}

	public async Task DrainAsync()
	{
		if (!await _drainLock.WaitAsync(0)) return;   // a drain is already running, skip - whole point of hte semaphore , alow one fetch at a time in order not to have dropped calls ever 

		try
		{
			while (true)
			{
				var entry = await _outbox.GetNextPendingAsync();
				if (entry is null) break;                 // nothing left to send

				var keepGoing = await SendEntryAsync(entry);
				if (!keepGoing) break;                    // server unreachable, try next tick
			}
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Sync drain crashed.");
		}
		finally
		{
			_drainLock.Release();
		}
	}

	// Returns true if the loop should carry on with the next entry
	private async Task<bool> SendEntryAsync(OutboxEntry entry)
	{
		// Mark it InFlight first so the rest of the app knows it is being sent
		entry.Status = OutboxStatus.InFlight;
		entry.AttemptCount++;
		await _outbox.SaveAsync(entry);
		_log.Info("Sending outbox entry {0} ({1}), attempt {2}.", entry.Id, entry.Operation, entry.AttemptCount);

		try
		{
			// Step 3 only knows ChangeStock
			var payload = JsonSerializer.Deserialize<StockChangePayload>(entry.PayloadJson)!;
			var response = await _http.SendAsync(BuildStockRequest(entry, payload));

			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<StockChangeResponse>();
				await _outbox.RemoveAsync(entry.Id);       // server has it, so the row is done
				_log.Info("Outbox entry {0} sent and removed.", entry.Id);

				if (result is not null)
				{
					await _products.ReconcileStockAsync(payload.ProductId, result.Stock);
				}
				return true;
			}

			// Not logged in right now, so keep the entry and try later
			if (response.StatusCode == HttpStatusCode.Unauthorized)
			{
				entry.Status = OutboxStatus.Pending;
				await _outbox.SaveAsync(entry);
				return false;
			}

			// Any other error: park it as Failed (step 4 will handle these properly)
			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			entry.Status = OutboxStatus.Failed;
			entry.LastError = error?.Error ?? $"HTTP {(int)response.StatusCode}";
			await _outbox.SaveAsync(entry);
			_log.Warn("Outbox entry {0} failed: {1}", entry.Id, entry.LastError);
			return true;     // a failed entry must not block the ones behind it
		}
		catch (Exception ex)
		{
			// Most likely no connection, so put it back and wait for the next tick
			entry.Status = OutboxStatus.Pending;
			entry.LastError = "Couldn't reach the server.";
			await _outbox.SaveAsync(entry);
			_log.Info("Outbox entry {0} not sent ({1}). Will retry.", entry.Id, ex.GetType().Name);
			return false;
		}
	}

	private static HttpRequestMessage BuildStockRequest(OutboxEntry entry, StockChangePayload payload)
	{
		var body = new StockChangeRequest { Action = payload.Action };
		var json = JsonSerializer.Serialize(body, HttpClientJsonExtensions.JsonOptions);

		// StringContent (not PostAsJsonAsync) so Django gets a Content-Length, same as PostJsonAsync
		var request = new HttpRequestMessage(HttpMethod.Post, $"products/{payload.ProductId}/change-stock/")
		{
			Content = new StringContent(json, Encoding.UTF8, "application/json")
		};

		// Same key on every retry. Django will use it in step 5 to ignore duplicates.
		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);
		return request;
	}
}