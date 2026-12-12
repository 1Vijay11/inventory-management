# P1-prep: every change, with where / what / why (2026-12-11)

Branch `v2/p1-prep`, 4 commits (`fe5f7cc`, `2c76eb5`, `86fc0f5`, `eca0fe5`). Plan: `features/P1-prep.md`. Copied from the files as they
are now. New whole files are described by their structure (they're fully commented, read them top to bottom); changes to existing
files are shown exactly.

---

## Task 1 · `seed_demo` command (ACC-6)

**New file:** `Inventory_management_django_backend/inventory/management/commands/seed_demo.py` (313 lines).
Run: `SEED_DEMO_PASSWORD='…' venv/Scripts/python.exe manage.py seed_demo [--replace] [--running-market]`.

How it's laid out, top to bottom:
1. **The data lists**: `CATEGORY_NAMES`, `SUBCATEGORIES` (8 × (name, category, children) = 30 products), `ADJECTIVES` × `THINGS`
   (12 × 10 = 120 standalone names), `DESCRIPTIONS`, `MARKET_NAMES` (14, no seasons), `PAST_MIDNIGHT_MARKET_INDEX = 6`, `EXPENSES`.
2. **`handle()`**: Step 1 safety checks, all BEFORE any write: local database only, username rules (`check_username`), password
   from `--password` or `SEED_DEMO_PASSWORD` + the normal password rules (`validate_password`), existing account needs `--replace`,
   the email must not belong to another account. Then `--replace` deletes the old account with `delete_user_account` (same as
   "Delete my account"). Steps 2 + 3 run in ONE `transaction.atomic()`: all or nothing. Prints the summary line.
3. **`refuse_unless_local_database()`**: the host from `settings.DATABASES` must be `localhost` / `127.0.0.1` / empty.
4. **`create_account()`**: `create_user` + `UserSecurity` (activated, terms accepted, 18+) + one `TermsAcceptance` (`how="signup"`),
   the same rows signup makes, so sign-in works normally (password → code in the runserver terminal).
5. **`create_products()` / `create_one_product()`**: categories, subcategories with their children, then the 120 standalone products;
   price 5.00–80.00 in 0.50 steps, ~10 % stock 0, ~5 % discontinued, ~1 in 3 with a description.
6. **`create_markets()`**: market days worked out **backwards** from the last Saturday at least a week ago (2–3 weeks apart), flipped to
   oldest first; normal markets 10:00–16:00, the 7th ("Night Market") 18:00 → 01:00. `--running-market` adds "Today's Market".
7. **`fill_market()`**: picks 40 products "on the table", makes the sales first (lines worked out in Python so the discount can never
   be bigger than the subtotal; totals by the API's own `recalculate_sale_totals`), then the stock snapshots (sold + 0–8 left over),
   then 1–3 expenses.

**Why `random.Random(2026)`:** the same numbers every run (586 sales, 1,430 lines, 24 expenses), so stats can be compared before and
after a change (DATA-1 uses this).

**Mini test:** `minitests/p1-prep/t_seed.py` → 9/9. By hand: fake Neon `DATABASE_URL` → refused; weak password → the rule sentences;
email owned by another account → refused.

---

## Task 2 · Phone cache versions (AD-5)

**New file:** `Services/offline/CacheSchema.cs`: `CurrentVersion = 1` and `CacheTableNames` (the 10 cache tables). The big comment at the
top explains why and the release rule (after the first release an upgrade must keep the outbox).

**`Services/offline/LocalDatabaseService.cs`**, in `GetConnectionAsync`, right after the three old `DROP TABLE IF EXISTS` lines and
BEFORE the `CreateTableAsync` calls (added):
```csharp
			// AD-5: if this file was made by an older app version whose cache had a different shape, rebuild it first.
			// Must run BEFORE the CreateTableAsync calls below, so they create the tables in the new shape.
			await UpgradeIfNeededAsync(connection, key);
```
**Same file, new method** (above `ClearAllCachesAsync`):
```csharp
	private async Task UpgradeIfNeededAsync(SQLiteAsyncConnection connection, string key)
	{
		// Step 1: the number SQLite keeps inside the file (0 for every file made before cache versions existed)
		var fileVersion = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");
		if (fileVersion == CacheSchema.CurrentVersion)
		{
			return;   // the normal case: nothing to do
		}

		// A file NEWER than this app means someone went back to an older build. ... leave it alone and say so in the log.
		if (fileVersion > CacheSchema.CurrentVersion)
		{
			_log.Warn("Cache for {0} is version {1}, newer than this app's {2}. Left as it is.", key, fileVersion, CacheSchema.CurrentVersion);
			return;
		}

		// Step 2: how many unsent changes are about to be dropped, so the log says it loudly (pre-release rule, see CacheSchema).
		var unsentChanges = 0;
		try
		{
			unsentChanges = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM OutboxEntry");
		}
		catch (SQLiteException)
		{
			unsentChanges = 0;   // a brand-new file has no outbox table yet
		}
		_log.Warn("Cache for {0} is version {1}, app needs {2}: rebuilding from the server. {3} unsent change(s) dropped (pre-release rule).",
			key, fileVersion, CacheSchema.CurrentVersion, unsentChanges);

		// Step 3: drop every cache table. "IF EXISTS" so a table that was never made doesn't stop the rest.
		foreach (var tableName in CacheSchema.CacheTableNames)
		{
			await connection.ExecuteAsync($"DROP TABLE IF EXISTS \"{tableName}\"");
		}

		// Step 4, LAST on purpose: save the new number. If the app is closed halfway through step 3, the file still has the
		// old number, so the next start simply rebuilds again.
		await connection.ExecuteAsync($"PRAGMA user_version = {CacheSchema.CurrentVersion}");
	}
```
**Why the number goes into the SQL text:** `PRAGMA` can't take a `?` parameter. It's our own constant, never typed by a user.

**Mini test (run on Windows):** cases a–d in `minitests/p1-prep/cache_versions.md`, all as expected. Flow doc: `cache-flow-complete.md` §1b.

---

## Task 3 · "Please update" (ACC-5, AD-13)

**New file (server):** `inventory/app_version.py`:
- `parse_version("1.2.3")` → `(1, 2, 3)`; anything that isn't dots and digits → `None`. A tuple compares number by number, so `10.0` is
  newer than `9.0` (as text it would look older).
- `AppVersionMiddleware.is_too_old(request)`: Step 1 only `/api/`; Step 2 switch off (`MIN_APP_VERSION` empty) → pass; Step 3 no header
  → pass (Postman, scripts, and the Google callback, which is opened in a browser); Step 4 unreadable header → pass + warning; Step 5
  `version < minimum` → the 426.

**`inventory-management-webapp/settings.py`**, after `APP_NAME` (added):
```python
# ACC-5 (app v2): the oldest app version the API still accepts, e.g. "1.2". Older apps get "please update" (inventory/app_version.py).
# Empty = switched off (the normal state until a server change really needs it).
MIN_APP_VERSION = os.getenv("MIN_APP_VERSION", "")
```
and in `MIDDLEWARE`, right after `CommonMiddleware` (added):
```python
    'inventory.app_version.AppVersionMiddleware',   # ACC-5: too-old app → 426 "please update" (before any view runs)
```

**`Http/AuthHeaderHandler.cs`**: a constant at the top of the class (added):
```csharp
	private const string AppVersionHeader = "X-App-Version";
```
In `SendAsync`, after `string? sentToken = null;` (added). Its own check, not inside the token branch: that branch only runs when
signed in, and sign-in requests need the header too:
```csharp
		if (IsOurServer(request))
		{
			request.Headers.Remove(AppVersionHeader);   // a retried request already has it; never send it twice
			request.Headers.Add(AppVersionHeader, AppInfo.Current.VersionString);
		}
```
After the 403 `terms_required` block (added):
```csharp
			if ((int)response.StatusCode == 426 && await BodyContainsAsync(response, "\"app_update_required\""))
			{
				_log.Warn("Server says this app version ({0}) is too old: showing the update panel.", AppInfo.Current.VersionString);
				_sessionEvents.RaiseUpdateRequired();
			}
```

**`Auth/SessionEvents.cs`**, at the end of the class (added):
```csharp
	public event Action? UpdateRequired;
	public bool UpdateIsRequired { get; private set; }

	public void RaiseUpdateRequired()
	{
		UpdateIsRequired = true;
		UpdateRequired?.Invoke();
	}
```
`UpdateIsRequired` stays true until the app is closed: only installing a newer version can fix it.

**`Services/offline/SyncEngine.cs`**, after the 429 branch (added):
```csharp
			if ((int)response.StatusCode == 426)
			{
				entry.Status = OutboxStatus.Pending;
				entry.LastError = "Waiting for the app to be updated.";
				await _outbox.SaveAsync(entry);
				_log.Warn("Outbox entry {0}: the server needs a newer app version (426). Kept for later.", entry.Id);
				return false;   // stop this round: every other row would get the same answer
			}
```

**New files (app):** `Components/Layout/UpdateRequiredPanel.razor` (+ `.razor.css`): shows only when `Sessions.UpdateIsRequired`,
subscribes to `UpdateRequired`, redraws through `InvokeAsync(StateHasChanged)` (the event comes from an HTTP reply, not the UI thread),
unsubscribes in `Dispose`. Full-screen, plain look until the design system.

**`Components/Routes.razor`**, after `</Router>` (added), outside the Router so it covers signed-out pages too:
```razor
@* ACC-5: outside the Router on purpose, so it covers every page, signed in or not *@
<UpdateRequiredPanel />
```

**Mini test:** `minitests/p1-prep/t_app_version.py` → 8/8 with the switch on, 1/1 off. App side: your test below.
Flow doc: `auth/03-auth-flow-explained.md` §21.

---

## Task 4 · Bugs B-2 and B-3

**`inventory/api_views.py`, `create_device_token`**: new Step 0 at the top (added):
```python
    device_name = str(request.data.get('device_name') or '')[:100]
    platform = str(request.data.get('platform') or '')[:30]
```
and both later places now use `device_name` / `platform` (replaced the two `(request.data.get(...) or '')[:100]` / `[:30]` pairs in
the `DeviceSession.objects.create(...)` call and in the `log_auth_event(...)` metadata).
**Why at the top:** the crash came AFTER the token was made, so a bad value left a sign-in token with no device row. Reading first
means a bad value can't get that far. The mini test `t_device_name.py` failed on the old code (6/7, the number case) and passes now (7/7).

**`Services/Categories/CategoryService.cs`, `SaveCategoriesToCacheAsync`** (replaced the separate `DeleteAllAsync` + `InsertAllAsync`):
```csharp
		var rows = categories.Select(c => new CategoryCacheEntry { Id = c.Id, Name = c.Name }).ToList();

		// Inside the transaction only use "db" (the rule in cache-flow-complete.md §1), never the async connection.
		await connection.RunInTransactionAsync(db =>
		{
			db.DeleteAll<CategoryCacheEntry>();
			db.InsertAll(rows);
		});
```
**`Services/SubCategories/SubCategoryService.cs`, `SaveSubCategoriesToCacheAsync`**: the same change for subcategories.
**Why:** both steps are now all-or-nothing, like the products save. Checked: emptied tables refilled with 8 categories + 21 subcategories.
