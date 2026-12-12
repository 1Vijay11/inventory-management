# G26: wipe a deleted account's data from its other devices (plan)

*Written 2026-11-28. Gap found while drafting L2 (`drafts/README.md` §6). **User picked A; ✅ built the same day.***

> **As built:** `DeletedAccountToken` model (migration 0031, applied to the dev DB) · `inventory/authentication.py`
> (`TokenAuthWithDeletedCheck`, replaces knox's class in `REST_FRAMEWORK`) · `account_delete` saves each token_key before deleting ·
> `cleanup.py` sweeps notes after 31 days · App: `SessionEvents.AccountWasDeleted` + `RaiseAccountDeleted()` (same `SessionExpired` event,
> fewer moving parts than a second event), `AuthHeaderHandler` reads the 401 body (`BodyContainsAsync`, shared with terms_required),
> `AuthService.ForgetDeletedAccountAsync()` + shared private `WipeDeletedAccountFromDeviceAsync()` (DeleteAccountAsync uses it too),
> `MainLayout.OnSessionExpired` wipes first when the flag is set, `Login.razor` message. Backend test 8/8 (rolled back); Debug + Release
> build 0 errors. **Known edge:** if the 401 arrives while a page outside MainLayout is open (e.g. Accept Terms), MainLayout isn't listening;
> same as a normal 401 today. The next page change goes through MainLayout's startup check.

## The problem

You delete your account on your phone. Your PC still has the app with your account's offline copy (products, sales, photos).
Next time the PC talks to the server, it gets a **401** (its token was deleted with the account). Today `AuthHeaderHandler` treats every
401 the same way (A3c): clear the token, **keep the cache and unsent changes**, go to Login. That's right for "session expired" or "signed
out from another device" (you'll sign back in and the cache is still useful), but for a **deleted** account that cache belongs to nobody
and stays on the PC forever. The delete-account page would have to admit that.

The difficulty: knox answers the same `401 "Invalid token."` whether the token expired, was signed out, or the account was deleted.
The app can't tell them apart.

## Option A: the server says "account deleted" ⭐ suggested

1. **Backend, new table `DeletedAccountToken`**: when an account is deleted, *before* deleting, save the **token_key** (knox's first
   15 characters of each of that user's tokens; not the token itself, not linked to any user, no personal info) with the time.
2. **Backend, a small authentication class** `TokenAuthWithDeletedCheck(knox.auth.TokenAuthentication)`: if knox says "invalid token",
   check whether its key is in `DeletedAccountToken`. If yes → `401 {"status": "account_deleted", "error": "This account was deleted."}`.
   Otherwise the normal 401. Used in `REST_FRAMEWORK` instead of knox's class.
3. **Backend, clean-up**: rows older than **31 days** are swept by `cleanup.py`. *Why 31:* a knox token dies after 30 days unused
   anyway, so after that the device would get a plain 401 for "expired" no matter what.
4. **App, `AuthHeaderHandler`**: on a 401 whose body says `account_deleted` → raise a new `SessionEvents.AccountDeleted` instead of
   `SessionExpired`. **App, MainLayout**: on that event, delete this user's cache file, photos, pending files and log (same lines as
   `DeleteAccountAsync`'s local clean-up, moved into one shared method `WipeLocalDataForCurrentUserAsync`), then go to Login with
   "This account was deleted."
5. Normal expiry / sign-out-elsewhere / password reset: **unchanged** (cache kept, as A3c decided).

**Size:** 1 model + migration, 1 small class, 3 lines in `account_delete`, 1 sweep line; app: 1 event, ~15 lines in the handler/layout,
1 method moved. **Mini test:** sign in on Windows + Android, delete on Android → open Windows → it goes to Login saying "This account was
deleted", and the user's cache file is gone. A normal "sign out all other devices" → the other device keeps its cache.

## Option B: every 401 wipes the cache when nothing is unsent (app only)

On any 401: if the outbox is empty → delete the cache (exactly what Log out already does); if changes are unsent → keep everything
(as now). No server change.

- Simpler (app only, ~10 lines).
- But it **changes A3c for everyone**: an expired session would re-download everything (photos too) after signing in again.
- And a deleted account **with unsent changes** still leaves its cache behind forever.

## Why A

It fixes exactly the deleted case, leaves the decided A3c behaviour alone, and covers the "unsent changes" case too. The new table holds
no personal information and empties itself after 31 days.
