using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2: see IFieldService. Reading copies LayoutProfileService (cache first, refresh in the background).
// Every change is a direct call (AD-2, nothing is queued): on success the list is downloaded again, so the cache matches.
public class FieldService : IFieldService
{
	// AD-2, the same sentence as AccountSettingsService
	public const string OfflineMessage = FriendlyMessages.ChangesOnAllDevicesOffline;   // FIX-1: the sentence lives in FriendlyMessages

	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;

	// The list GetFieldsAsync read last. IsOn looks in here, so a page can ask "is SKU on?" without waiting.
	private List<FieldDefinitionModel> _lastRead = new();

	public FieldService(HttpClient http, LogService logService, ILocalDatabaseService localDb)
	{
		_http = http;
		_log = logService.GetLogger(nameof(FieldService));
		_localDb = localDb;
	}

	public event Action? Changed;

	// ═══════════════════════════════════════════════════════════════
	//  READ: cache first, then ask the server in the background
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<FieldDefinitionModel>> GetFieldsAsync()
	{
		var cached = await LoadFromCacheAsync();
		_lastRead = cached;
		_ = RefreshInBackgroundAsync();
		return cached;
	}

	public bool IsOn(string key)
	{
		foreach (var field in _lastRead)
		{
			if (field.IsBuiltin && field.Key == key) return field.Enabled;
		}

		// The list was never downloaded on this device yet (first start offline): show what the app always showed
		// (SKU, description, photo, patterns), the same four that existing accounts got switched on in migration 0045.
		return key == "sku" || key == "description" || key == "photo" || key == "patterns";
	}

	private async Task RefreshInBackgroundAsync()
	{
		try
		{
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background field list refresh couldn't reach the server.");
		}
	}

	// Throws when the server can't be reached (the caller decides what that means). A server "no" is only logged.
	private async Task RefreshAsync()
	{
		var response = await _http.GetAsync("fields/");
		if (!response.IsSuccessStatusCode)
		{
			_log.Warn("Field list refresh got status {0}.", (int)response.StatusCode);
			return;
		}
		var fresh = await response.Content.ReadJsonAsync<List<FieldDefinitionModel>>();
		if (fresh is null) return;

		var cached = await LoadFromCacheAsync();
		if (IsSame(SortForForm(fresh), cached)) return;

		await SaveToCacheAsync(fresh);
		_lastRead = await LoadFromCacheAsync();
		Changed?.Invoke();
	}

	// Same "compare as JSON text" approach as AccountSettingsService
	private static bool IsSame(List<FieldDefinitionModel> fresh, List<FieldDefinitionModel> cached)
	{
		return JsonSerializer.Serialize(fresh) == JsonSerializer.Serialize(cached);
	}

	// ═══════════════════════════════════════════════════════════════
	//  WRITE: online only (AD-2)
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, string? Error)> CreateAsync(string label, string kind, List<string>? choices)
	{
		// The same checks as the server, so the person hears "no" right away (and offline, before the AD-2 message)
		var clean = (label ?? "").Trim();
		var fields = await LoadFromCacheAsync();
		var problem = CheckLabel(clean, fields, exceptId: null);
		if (problem is not null) return (false, problem);

		var customCount = 0;
		foreach (var field in fields)
		{
			if (!field.IsBuiltin) customCount++;
		}
		if (customCount >= FieldLimits.CustomFieldsMax)
		{
			return (false, $"You can have at most {FieldLimits.CustomFieldsMax} custom fields.");
		}

		var request = new CreateFieldRequest { Label = clean, Kind = kind };
		if (kind == FieldValueRules.KindChoice)
		{
			var (options, optionsProblem) = CheckOptions(choices ?? new List<string>());
			if (optionsProblem is not null) return (false, optionsProblem);
			request.Choices = options;
		}

		return await SendAsync(() => _http.PostJsonAsync("fields/create/", request), $"create \"{FieldLimits.ShortForLog(clean)}\"");
	}

	public async Task<(bool Success, string? Error)> UpdateAsync(int fieldId, UpdateFieldRequest changes)
	{
		var fields = await LoadFromCacheAsync();
		var field = FindById(fields, fieldId);
		if (field is null) return (false, "That field no longer exists.");

		if (changes.Label is not null)
		{
			changes.Label = changes.Label.Trim();
			var problem = CheckLabel(changes.Label, fields, exceptId: fieldId);
			if (problem is not null) return (false, problem);
		}

		if (changes.Choices is not null)
		{
			if (field.Kind != FieldValueRules.KindChoice) return (false, "Only pick-list fields have options.");
			var (options, optionsProblem) = CheckOptions(changes.Choices);
			if (optionsProblem is not null) return (false, optionsProblem);
			changes.Choices = options;
		}

		return await SendAsync(() => _http.PutJsonAsync($"fields/{fieldId}/update/", changes), $"update {fieldId}");
	}

	// Swaps the field with the one above (up = true) or below it on the form: two small updates, one per field.
	public async Task<(bool Success, string? Error)> MoveAsync(int fieldId, bool up)
	{
		var fields = await LoadFromCacheAsync();   // already in form order

		// Step 1: find the field and its neighbour
		var index = -1;
		for (var i = 0; i < fields.Count; i++)
		{
			if (fields[i].Id == fieldId) index = i;
		}
		if (index < 0) return (false, "That field no longer exists.");
		var otherIndex = up ? index - 1 : index + 1;
		if (otherIndex < 0 || otherIndex >= fields.Count) return (true, null);   // already first / last: nothing to do

		var moving = fields[index];
		var other = fields[otherIndex];

		// Step 2: swap their positions. If they happen to have the same number, the moving one goes one step past the other.
		var newPositionForMoving = other.Position;
		var newPositionForOther = moving.Position;
		if (newPositionForMoving == newPositionForOther)
		{
			newPositionForMoving = up ? Math.Max(0, other.Position - 1) : other.Position + 1;
		}

		var (success, error) = await SendAsync(() => _http.PutJsonAsync($"fields/{moving.Id}/update/",
			new UpdateFieldRequest { Position = newPositionForMoving }), $"move {moving.Id}");
		if (!success) return (false, error);

		if (newPositionForOther != other.Position)
		{
			return await SendAsync(() => _http.PutJsonAsync($"fields/{other.Id}/update/",
				new UpdateFieldRequest { Position = newPositionForOther }), $"move {other.Id}");
		}
		return (true, null);
	}

	public async Task<(bool Success, string? Error)> DeleteAsync(int fieldId)
	{
		_log.Info("Deleting product field {0}.", fieldId);
		HttpResponseMessage response;
		try
		{
			response = await _http.DeleteAsync($"fields/{fieldId}/delete/");
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't reach the server to delete product field {0}.", fieldId);
			return (false, OfflineMessage);
		}

		// 404 = already deleted on another device: that's what we wanted
		if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
		{
			return (false, await ReadErrorAsync(response));
		}

		// The server removed the values from its products. The phone's cached products still have them until the next product
		// refresh, but nothing shows them: a value whose field isn't in the list is ignored (D7), and ids are never reused.
		await RefreshAfterChangeAsync();
		return (true, null);
	}

	// ═══════════════════════════════════════════════════════════════
	//  COUNT VALUES (D13: no endpoint, the phone has every product)
	// ═══════════════════════════════════════════════════════════════

	public async Task<int> CountValuesAsync(int fieldId)
	{
		var key = fieldId.ToString();
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<ProductCacheEntry>().ToListAsync();

		var count = 0;
		foreach (var row in rows)
		{
			var values = ProductCustomValues.FromJson(row.CustomValuesJson);
			if (values.ContainsKey(key)) count++;
		}
		return count;
	}

	// ── helpers ──

	// The same rules as the server: "Field name" 1-40 characters, not the same as another field's name (capitals ignored, D14).
	// Built-in names count too: a custom field can't be called "Cost".
	// Public (P3-2 Step 5) so the field sheet can run it first and put the reason under the NAME box. Null = fine.
	public static string? CheckLabel(string clean, List<FieldDefinitionModel> fields, int? exceptId)
	{
		var problem = FieldLimits.CheckText(clean, "Field name", FieldLimits.FieldLabelMin, FieldLimits.FieldLabelMax);
		if (problem is not null) return problem;

		foreach (var field in fields)
		{
			if (field.Id == exceptId) continue;
			if (string.Equals(field.Label, clean, StringComparison.OrdinalIgnoreCase))
			{
				return $"A field called {clean} already exists.";
			}
		}
		return null;
	}

	// The pick-list options: the same rules as the server's read_choice_list, plus "at least one" (the server's view says that)
	// Public (P3-2 Step 5) so the field sheet can run it first and put the reason under the OPTIONS box.
	public static (List<string>? Options, string? Problem) CheckOptions(List<string> choices)
	{
		var (options, problem) = FieldValueRules.CleanOptions(choices);
		if (problem is not null) return (null, problem);
		if (options is null || options.Count == 0) return (null, "A pick list needs at least one option.");
		return (options, null);
	}

	private static FieldDefinitionModel? FindById(List<FieldDefinitionModel> fields, int id)
	{
		foreach (var field in fields)
		{
			if (field.Id == id) return field;
		}
		return null;
	}

	// Sends one create / update. Couldn't reach the server -> the AD-2 message. The server said no -> its own message.
	// On success the whole list is downloaded again (the server decided the position, the cleaned name...).
	private async Task<(bool Success, string? Error)> SendAsync(Func<Task<HttpResponseMessage>> send, string what)
	{
		_log.Info("Product field {0}.", what);
		HttpResponseMessage response;
		try
		{
			response = await send();
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't reach the server for product field {0}.", what);
			return (false, OfflineMessage);
		}

		if (!response.IsSuccessStatusCode) return (false, await ReadErrorAsync(response));

		await RefreshAfterChangeAsync();
		return (true, null);
	}

	private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
	{
		var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
		return FriendlyMessages.ForReply((int)response.StatusCode, error?.Code, error?.Error);
	}

	// If this fails the change still happened on the server; the next refresh catches up.
	private async Task RefreshAfterChangeAsync()
	{
		try
		{
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Refresh after a product field change failed; the next one catches up.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  CACHE (one row per field)
	// ═══════════════════════════════════════════════════════════════

	private async Task<List<FieldDefinitionModel>> LoadFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<FieldDefinitionCacheEntry>().ToListAsync();

		var fields = new List<FieldDefinitionModel>();
		foreach (var row in rows)
		{
			fields.Add(new FieldDefinitionModel
			{
				Id = row.Id,
				Key = row.Key,
				Label = row.Label,
				Kind = row.Kind,
				Choices = ReadChoices(row.ChoicesJson),
				Enabled = row.Enabled,
				Position = row.Position,
				IsBuiltin = row.IsBuiltin,
				// SQLite forgets a date was UTC (see AccountSettingsService): without this the cache never "matches" the server
				UpdatedAt = DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc),
			});
		}
		return SortForForm(fields);
	}

	// Replaces the whole table with the server's list in one transaction (nothing is ever queued for fields, so the
	// server's list is always the truth).
	private async Task SaveToCacheAsync(List<FieldDefinitionModel> fields)
	{
		var rows = new List<FieldDefinitionCacheEntry>();
		foreach (var field in fields)
		{
			rows.Add(new FieldDefinitionCacheEntry
			{
				Id = field.Id,
				Key = field.Key,
				Label = field.Label,
				Kind = field.Kind,
				ChoicesJson = JsonSerializer.Serialize(field.Choices ?? new List<string>()),
				Enabled = field.Enabled,
				Position = field.Position,
				IsBuiltin = field.IsBuiltin,
				UpdatedAt = field.UpdatedAt,
			});
		}

		var connection = await _localDb.GetConnectionAsync();
		await connection.RunInTransactionAsync(db =>
		{
			db.DeleteAll<FieldDefinitionCacheEntry>();
			db.InsertAll(rows);
		});
	}

	// A broken row gives an empty list, never a crash
	private static List<string> ReadChoices(string? json)
	{
		try
		{
			return JsonSerializer.Deserialize<List<string>>(json ?? "[]") ?? new List<string>();
		}
		catch (JsonException)
		{
			return new List<string>();
		}
	}

	// The form order, the same as the server's: Position first, then Id for two fields with the same Position
	private static List<FieldDefinitionModel> SortForForm(List<FieldDefinitionModel> fields)
	{
		var sorted = new List<FieldDefinitionModel>(fields);
		sorted.Sort((a, b) =>
		{
			if (a.Position != b.Position) return a.Position.CompareTo(b.Position);
			return a.Id.CompareTo(b.Id);
		});
		return sorted;
	}
}
