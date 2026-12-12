# P1-prep Task 2 mini test: phone cache versions (run 2026-12-11, Windows, Debug)

How it was run: start the Windows app (`bin/Debug/.../Blazor_Maui_Inventory_webapp.exe`), wait 15–25 s, close it, read the new lines
of `%LOCALAPPDATA%\User Name\com.companyname.blazor_maui_inventory_webapp\Data\logs\app.log`. The cache file is
`local_cache_u1.db3` in the same folder (Python's `sqlite3` reads / sets `PRAGMA user_version`).

| Case | Setup | Expected | Seen |
|---|---|---|---|
| a1 | file from before cache versions (version 0), app needs 1 | one rebuild line, then the data comes from the server | `Cache for u1 is version 0, app needs 1: rebuilding from the server. 0 unsent change(s) dropped (pre-release rule).` then `Home page loaded: 82 rows` ✅ |
| a2 | start again | no rebuild line, products from the cache | 0 rebuild lines, `Loaded 148 product(s) from the local cache.` ✅ |
| b | review | the version is written after the drops | `PRAGMA user_version = …` is the last statement of `UpgradeIfNeededAsync` ✅ |
| c | 1 dummy row put in `OutboxEntry`, temporary build with `CurrentVersion = 2` | warning names 1 dropped change; the row is gone | `Cache for u1 is version 1, app needs 2: … 1 unsent change(s) dropped` ✅, dummy rows left: 0 ✅ |
| d | the file is now version 2, back to the real build (1) | left alone, warning, the app still works | `Cache for u1 is version 2, newer than this app's 1. Left as it is.` + `Loaded 148 product(s)` ✅ |

Afterwards the file was set back to version 1 (so DATA-1's bump to 2 rebuilds it properly) and the temporary `CurrentVersion = 2`
was reverted (only `= 1` is committed).

**To test on Android later:** same idea, but the log is inside the app's private folder. Simplest: install the new build over the
old one and check that Home loads normally after the first start (the rebuild is invisible apart from a short reload).
