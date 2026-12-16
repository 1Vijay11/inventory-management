using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: see ILayoutProfileService. Reading copies CategoryService; saving settings copies the outbox pattern
// (phone first, then a queued row); create / rename / delete are direct calls like AccountSettingsService.
public class LayoutProfileService : ILayoutProfileService
{
	public const string OfflineMessage = "Connect to the internet to make, rename or delete a layout profile.";

	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IOutboxService _outbox;

	public LayoutProfileService(HttpClient http, LogService logService, ILocalDatabaseService localDb, IOutboxService outbox)
	{
		_http = http;
		_log = logService.GetLogger(nameof(LayoutProfileService));
		_localDb = localDb;
		_outbox = outbox;
	}

	public event Action? ProfilesChanged;

	// ═══════════════════════════════════════════════════════════════
	//  READ
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<LayoutProfileModel>> GetProfilesAsync()
	{
		var cached = await LoadFromCacheAsync();
		_ = RefreshInBackgroundAsync();
		return cached;
	}

	private async Task RefreshInBackgroundAsync()
	{
		try
		{
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background layout profile refresh couldn't reach the server.");
		}
	}

	// Throws when the server can't be reached (the caller decides what that means). A server "no" is only logged.
	public async Task RefreshAsync()
	{
		var response = await _http.GetAsync("layout-profiles/");
		if (!response.IsSuccessStatusCode)
		{
			_log.Warn("Layout profile refresh got status {0}.", (int)response.StatusCode);
			return;
		}
		var fresh = await response.Content.ReadJsonAsync<List<LayoutProfileResponse>>() ?? new();

		var changed = await SaveToCacheAsync(fresh);
		if (changed) ProfilesChanged?.Invoke();
	}

	// Replaces the whole layout table with the server's list, EXCEPT the settings of a profile that still has a change waiting
	// in the outbox: the server doesn't have that change yet, so its copy is older than ours (Review Focus 2).
	// Returns true when something is different from before.
	private async Task<bool> SaveToCacheAsync(List<LayoutProfileResponse> fresh)
	{
		var connection = await _localDb.GetConnectionAsync();
		var changed = false;

		// Inside the transaction only use "db" (cache-flow-complete.md §1). The outbox is checked IN here, so a change saved
		// a moment ago can't slip in between "check" and "write" and get overwritten.
		await connection.RunInTransactionAsync(db =>
		{
			var waitingIds = new HashSet<int>();
			foreach (var row in db.Table<OutboxEntry>().ToList())   // the outbox is tiny, so look at every row
			{
				if (row.Operation == OutboxOperation.UpdateLayoutProfile) waitingIds.Add(row.EntityId);
			}

			var oldRows = new Dictionary<int, LayoutProfileCacheEntry>();
			foreach (var row in db.Table<LayoutProfileCacheEntry>().ToList()) oldRows[row.Id] = row;

			var newRows = new List<LayoutProfileCacheEntry>();
			foreach (var profile in fresh)
			{
				var row = new LayoutProfileCacheEntry
				{
					Id = profile.Id,
					Name = profile.Name,
					SettingsJson = profile.Settings.ValueKind == System.Text.Json.JsonValueKind.Object ? profile.Settings.GetRawText() : "",
					UpdatedAt = profile.UpdatedAt,
				};

				oldRows.TryGetValue(profile.Id, out var old);
				// Ours is newer (still queued, or saved after this answer was made: review fix #2): keep our settings + time
				if (old is not null && LayoutCacheRules.KeepCachedSettings(old.UpdatedAt, profile.UpdatedAt, waitingIds.Contains(profile.Id)))
				{
					row.SettingsJson = old.SettingsJson;
					row.UpdatedAt = old.UpdatedAt;
				}

				if (old is null || old.Name != row.Name || old.SettingsJson != row.SettingsJson) changed = true;
				newRows.Add(row);
			}
			if (oldRows.Count != newRows.Count) changed = true;   // one was deleted somewhere else

			if (changed)
			{
				db.DeleteAll<LayoutProfileCacheEntry>();
				db.InsertAll(newRows);
			}
		});

		return changed;
	}

	// Review fix #2: the sync engine sent a settings change and the server answered with the saved profile. Put the server's
	// copy (and, most importantly, its NEW updated_at) in the cache, so a slower refresh answered before this save can be
	// recognised as older and doesn't put the old settings back. Skipped when a newer change for it is still queued.
	public async Task ApplyServerReplyAsync(LayoutProfileResponse reply)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.RunInTransactionAsync(db =>
		{
			foreach (var queued in db.Table<OutboxEntry>().ToList())
			{
				if (queued.Operation == OutboxOperation.UpdateLayoutProfile && queued.EntityId == reply.Id) return;   // newer one waiting
			}

			var row = db.Find<LayoutProfileCacheEntry>(reply.Id);
			if (row is null) return;   // deleted on this phone meanwhile
			row.Name = reply.Name;
			if (reply.Settings.ValueKind == System.Text.Json.JsonValueKind.Object) row.SettingsJson = reply.Settings.GetRawText();
			row.UpdatedAt = reply.UpdatedAt;
			db.Update(row);
		});
	}

	private async Task<List<LayoutProfileModel>> LoadFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<LayoutProfileCacheEntry>().OrderBy(r => r.Id).ToListAsync();

		var profiles = new List<LayoutProfileModel>();
		foreach (var row in rows)
		{
			profiles.Add(new LayoutProfileModel
			{
				Id = row.Id,
				Name = row.Name,
				Settings = LayoutSettings.FromJson(row.SettingsJson),   // a broken row gives defaults, never a crash
				UpdatedAt = DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc),   // SQLite forgot it was UTC
			});
		}
		return profiles;
	}

	// ═══════════════════════════════════════════════════════════════
	//  THIS DEVICE'S PROFILE (Task 5)
	// ═══════════════════════════════════════════════════════════════

	// Only one GetCurrentAsync at a time: Home and the settings screen asking at the same moment on a new device must not
	// make two profiles.
	private readonly SemaphoreSlim _pickLock = new(1, 1);

	public async Task<LayoutProfileModel> GetCurrentAsync()
	{
		await _pickLock.WaitAsync();
		try
		{
			var platform = DeviceInfo.Current.Platform.ToString();   // "WinUI", "Android", "iOS"
			var savedId = await LoadDeviceProfileIdAsync();
			var profiles = await LoadFromCacheAsync();

			// Step 1: the usual case: this device's profile is in the cache. Show it now, refresh in the background.
			var picked = LayoutProfilePicker.Pick(profiles, savedId, LayoutSettings.ProfileNameFor(platform));
			if (picked is int cachedId && cachedId == savedId)
			{
				_ = RefreshInBackgroundAsync();
				return FindById(profiles, cachedId);
			}

			// Step 2: anything else (first time, or the profile was deleted elsewhere) is decided from the server's list
			try
			{
				await RefreshAsync();
				profiles = await LoadFromCacheAsync();
			}
			catch (Exception ex)
			{
				_log.Debug(ex, "Couldn't reach the server to pick this device's layout profile; using the cache.");
			}
			picked = LayoutProfilePicker.Pick(profiles, savedId, LayoutSettings.ProfileNameFor(platform));

			// Step 3: link to an existing one
			if (picked is int existingId)
			{
				await SaveDeviceProfileIdAsync(existingId);
				DeleteOldAppSettingsFile();   // the account already has its layout, the old device file is no longer needed
				_log.Info("This device now uses layout profile {0}.", existingId);
				return FindById(profiles, existingId);
			}

			// Step 4: make this device's own profile: the platform defaults + the old AppSettings.json values (once)
			var settings = WithOldAppSettingsIfAny(LayoutSettings.DefaultsFor(platform));
			var (success, created, error) = await CreateAsync(LayoutSettings.ProfileNameFor(platform), settings);
			if (success && created is not null)
			{
				await SaveDeviceProfileIdAsync(created.Id);
				DeleteOldAppSettingsFile();
				_log.Info("Made layout profile {0} \"{1}\" for this device.", created.Id, created.Name);
				return created;
			}

			// Step 5: offline on a brand-new device: defaults for now (Id 0 = not saved anywhere), try again next start
			_log.Info("No layout profile yet ({0}); using this device's defaults for now.", error);
			return new LayoutProfileModel { Id = 0, Name = LayoutSettings.ProfileNameFor(platform), Settings = settings };
		}
		finally
		{
			_pickLock.Release();
		}
	}

	public async Task UseProfileAsync(int profileId)
	{
		await SaveDeviceProfileIdAsync(profileId);
		ProfilesChanged?.Invoke();   // pages re-read GetCurrentAsync and redraw with the other profile
	}

	private static LayoutProfileModel FindById(List<LayoutProfileModel> profiles, int id)
	{
		foreach (var profile in profiles)
		{
			if (profile.Id == id) return profile;
		}
		throw new InvalidOperationException($"Layout profile {id} isn't in the list");   // Pick only returns ids from the list
	}

	private async Task<int?> LoadDeviceProfileIdAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var row = await connection.FindAsync<DeviceStateEntry>(1);
		return row?.LayoutProfileId;
	}

	private async Task SaveDeviceProfileIdAsync(int profileId)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.InsertOrReplaceAsync(new DeviceStateEntry { Id = 1, LayoutProfileId = profileId });
	}

	// ── the old device-wide settings file (KI-1). Read once into the first profile, then deleted. ──

	private static string OldAppSettingsPath => Path.Combine(FileSystem.AppDataDirectory, "AppSettings.json");

	// The 4 values the old file had that still mean something (same property names as the old AppSettings class)
	private class OldAppSettings
	{
		public bool ShowOutOfStock { get; set; } = true;
		public bool ShowDiscontinued { get; set; } = false;
		public string CurrentInventorySort { get; set; } = "name";
		public int InventoryHomePagePaginationAmount { get; set; } = 100;
	}

	private LayoutSettings WithOldAppSettingsIfAny(LayoutSettings defaults)
	{
		try
		{
			if (!File.Exists(OldAppSettingsPath)) return defaults;
			var old = System.Text.Json.JsonSerializer.Deserialize<OldAppSettings>(File.ReadAllText(OldAppSettingsPath));
			if (old is null) return defaults;

			_log.Info("Copying the old AppSettings.json values into this device's first layout profile.");
			return LayoutSettings.WithOldAppSettings(defaults, old.CurrentInventorySort, old.ShowOutOfStock, old.ShowDiscontinued,
				old.InventoryHomePagePaginationAmount);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "The old AppSettings.json couldn't be read; using the defaults.");
			return defaults;
		}
	}

	private void DeleteOldAppSettingsFile()
	{
		try
		{
			if (File.Exists(OldAppSettingsPath)) File.Delete(OldAppSettingsPath);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't delete the old AppSettings.json (it's no longer read, so it does no harm).");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  SAVE SETTINGS: works offline
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, string? Error)> SaveSettingsAsync(int profileId, LayoutSettings settings)
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<LayoutProfileCacheEntry>(profileId);
			if (row is null) return (false, "That layout profile no longer exists.");

			// Queue first, then change the cache (the same order as CategoryService): if the app stops in between, the server
			// still gets the change and the next refresh shows it. The payload is the WHOLE settings: the last change wins.
			await _outbox.EnqueueAsync(OutboxOperation.UpdateLayoutProfile, profileId, new UpdateLayoutSettingsRequest { Settings = settings.Copy() });

			// B-29: only the settings column is written, so a refresh landing since the FindAsync above keeps its new
			// name and time (writing "row" back would put the old ones over them). "row" is only used to know it exists.
			var json = settings.ToJson();
			await connection.RunInTransactionAsync(db => LayoutCacheWrites.SaveSettingsJson(db, profileId, json));

			ProfilesChanged?.Invoke();
			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Saving layout settings for profile {0} failed.", profileId);
			return (false, "Something went wrong saving the layout. Please try again.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  CREATE / RENAME / DELETE: online only (D3)
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, LayoutProfileModel? Profile, string? Error)> CreateAsync(string name, LayoutSettings settings)
	{
		var clean = (name ?? "").Trim();
		var problem = await CheckNameAsync(clean, exceptId: null);
		if (problem is not null) return (false, null, problem);

		var cached = await LoadFromCacheAsync();
		if (cached.Count >= FieldLimits.LayoutProfilesMax)
		{
			return (false, null, $"You can have at most {FieldLimits.LayoutProfilesMax} layout profiles.");
		}

		var (reply, error) = await SendAsync(() => _http.PostJsonAsync("layout-profiles/create/",
			new CreateLayoutProfileRequest { Name = clean, Settings = settings }), "create");
		if (reply is null) return (false, null, error);

		await RefreshAfterChangeAsync();
		var profile = new LayoutProfileModel
		{
			Id = reply.Id,
			Name = reply.Name,
			Settings = LayoutSettings.FromJson(reply.Settings.ValueKind == System.Text.Json.JsonValueKind.Object ? reply.Settings.GetRawText() : null),
			UpdatedAt = reply.UpdatedAt,
		};
		return (true, profile, null);
	}

	public async Task<(bool Success, string? Error)> RenameAsync(int profileId, string name)
	{
		var clean = (name ?? "").Trim();
		var problem = await CheckNameAsync(clean, exceptId: profileId);
		if (problem is not null) return (false, problem);

		var (reply, error) = await SendAsync(() => _http.PutJsonAsync($"layout-profiles/{profileId}/update/",
			new RenameLayoutProfileRequest { Name = clean }), "rename");
		if (reply is null) return (false, error);

		await RefreshAfterChangeAsync();
		return (true, null);
	}

	public async Task<(bool Success, string? Error)> DeleteAsync(int profileId)
	{
		var cached = await LoadFromCacheAsync();
		if (cached.Count <= 1) return (false, "You need at least one layout profile.");

		HttpResponseMessage response;
		try
		{
			response = await _http.DeleteAsync($"layout-profiles/{profileId}/delete/");
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't reach the server to delete layout profile {0}.", profileId);
			return (false, OfflineMessage);
		}

		// 404 = already deleted on another device: that's what we wanted
		if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
		{
			var error = await ReadErrorAsync(response);
			return (false, error);
		}

		// A queued settings change for it can't be sent any more (the server would say 404). SyncEngine drops those too,
		// this just saves the trip.
		await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.LayoutProfile, profileId);
		await RefreshAfterChangeAsync();
		return (true, null);
	}

	// ── helpers ──

	// The same rules as the server: 1-40 characters, not the same as another profile's name (capitals ignored)
	private async Task<string?> CheckNameAsync(string clean, int? exceptId)
	{
		var problem = FieldLimits.CheckText(clean, "Layout profile name", FieldLimits.LayoutNameMin, FieldLimits.LayoutNameMax);
		if (problem is not null) return problem;

		foreach (var profile in await LoadFromCacheAsync())
		{
			if (profile.Id == exceptId) continue;
			if (string.Equals(profile.Name, clean, StringComparison.OrdinalIgnoreCase))
			{
				return $"A layout profile called {clean} already exists.";
			}
		}
		return null;
	}

	// Sends a create / rename and reads the profile back. (null, message) when it didn't work.
	private async Task<(LayoutProfileResponse? Reply, string? Error)> SendAsync(Func<Task<HttpResponseMessage>> send, string what)
	{
		_log.Info("Layout profile {0}.", what);
		HttpResponseMessage response;
		try
		{
			response = await send();
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't reach the server for layout profile {0}.", what);
			return (null, OfflineMessage);
		}

		if (!response.IsSuccessStatusCode) return (null, await ReadErrorAsync(response));

		var reply = await response.Content.ReadJsonAsync<LayoutProfileResponse>();
		if (reply is null) return (null, "Something went wrong. Please try again.");
		return (reply, null);
	}

	private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
	{
		var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
		return FriendlyMessages.ForReply((int)response.StatusCode, error?.Code, error?.Error);
	}

	// After a create / rename / delete the server has the truth: download the list again so the cache matches it.
	// If that fails the change still happened; the next refresh catches up.
	private async Task RefreshAfterChangeAsync()
	{
		try
		{
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Refresh after a layout profile change failed; the next one catches up.");
		}
	}
}
