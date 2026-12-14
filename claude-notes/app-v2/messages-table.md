# FIX-1 messages table (Phase 2 Task 14, Q17): what the app says when something goes wrong

**Status: APPROVED by you on 2026-12-14, as written.** Code it exactly like this (Task 14 Steps 2 to 4).

Rules (never-again 1): no "server", "HTTP", "cache", "sync", no status numbers like 404. Say what happened in plain words
and what to do next. One exception you set: the page name **"Sync problems"** stays.

## 1. When the app asks the internet for something and it says no

The API sends a short `code` with most "no" answers. The app picks the sentence like this:

1. A code from the table below → that row's sentence.
2. No code, but the API sent its own sentence (for example "A category with this name already exists.") → that sentence,
   as long as it has none of the banned words. Otherwise step 3.
3. Otherwise → by the kind of answer (section 2).

| Code | When it happens | What you see |
|---|---|---|
| `throttled` | Too many tries in a short time (sign in, codes) | The API's own sentence, which says how long to wait: "Too many attempts. Please wait 2 minutes and try again." |
| `locked_out` | Too many wrong passwords | The API's own: "Too many wrong passwords. For your security, please wait 15 minutes and try again." |
| `app_update_required` | This app is too old for the API | "Please update the app to keep going." (and the update panel shows, like today) |
| `request_too_big` | A photo or upload over the limit | **That's too big to send. If it's a photo, try a smaller one.** |
| `not_found` | The thing was deleted (often on another device) | **We couldn't find that. It may have been deleted on another device.** |
| `server_error` | Something broke on our side | **Something went wrong on our side. Please try again in a moment.** |
| `request_id_reused`, `invalid_request_id` | An app mistake when sending a change (shouldn't happen) | **That didn't go through. Please try again.** |
| `bad_request`, `invalid` | What was sent didn't make sense | **That didn't work. Check what you entered and try again.** |

## 2. No code and no usable sentence: by the kind of answer

| Kind of answer | What you see |
|---|---|
| Couldn't be done as sent (400, 422) | **That didn't work. Check what you entered and try again.** |
| Signed out (401) | **Please sign in again.** |
| Not allowed (403) | **You can't do that with this account.** |
| Not there (404) | **We couldn't find that. It may have been deleted on another device.** |
| Changed elsewhere (409) | **This was changed on another device. Go back, open it again and retry.** |
| Too big (413) | **That's too big to send. If it's a photo, try a smaller one.** |
| App too old (426) | **Please update the app to keep going.** |
| Too many tries (429) | **Too many tries. Please wait a minute and try again.** |
| Broke on our side (500 to 599) | **Something went wrong on our side. Please try again in a moment.** |
| Anything else | **That didn't work. Please try again.** |

## 3. The app's own sentences

| Where | Today | New |
|---|---|---|
| No internet (19 places: sign in, sign up, codes, account, devices, products) | "Couldn't reach the server. Check your connection and try again." | **Couldn't connect. Check your internet and try again.** |
| Settings that change on every device, while offline (moved into one place) | "Connect to the internet to change this. It changes it on all your devices." | unchanged (you approved it in DATA-4) |
| Device list / sign devices out / download your data, when it fails | "Couldn't load your devices (HTTP 500)." and the like | **Couldn't load your devices.** / **Couldn't sign that device out.** / **Couldn't sign the other devices out.** / **Couldn't download your data.**, each followed by the section 1 or 2 sentence |
| Delete a product that's still being sent | "This product is being sent to the server right now. Try again in a moment." | **This product is still being sent. Try again in a moment.** |
| Delete a product in unsent sales | "…sale(s) that haven't been sent to the server yet…" | **This product is in 2 sales that haven't been sent yet. Try again once they're sent.** |
| Change a sale that's still being sent | "This sale is being sent to the server right now…" | **This sale is still being sent. Try again in a moment.** |

## 4. The Sync problems page (why a change couldn't be sent)

| Today | New |
|---|---|
| "The server is having problems. Will retry." | **Couldn't send this yet. It will try again by itself.** |
| "Server error 503. Will retry." | **Something went wrong on our side. It will try again by itself.** |
| "Couldn't reach the server." | **Couldn't connect. It will send by itself when you're back online.** |
| "The server couldn't save this change (error 400)." / "HTTP 400" | **Couldn't save this change.** + the section 1 or 2 sentence (e.g. "A category with this name already exists.") |
| "The server saved this change, but this app couldn't read its answer. Updating the app should fix it." | **This change was saved, but the app couldn't read the reply. Updating the app should fix it.** |
| "The server's answer couldn't be read. Will retry." | **The reply couldn't be read. It will try again by itself.** |
| "This product no longer exists on the server (it was deleted somewhere else)." | **This product was deleted on another device.** |
| "This category / subcategory / market no longer exists on the server." | **This category (subcategory, market) was deleted on another device.** |
| "This sale (or its market) no longer exists on the server." | **This sale (or its market) was deleted on another device.** |
| "This product doesn't exist on the server, so it can't be sold." (Discard box) | **This product was deleted on another device, so it can't be sold.** |
| "This market doesn't exist on the server." (Discard box) | **This market was deleted on another device.** |
| "Discard this sale? It isn't saved on the server, so it is removed from this phone and its stock goes back." | **Discard this sale? It was never sent, so it's removed from this device and its stock goes back.** |

## 5. What stays as it is

- **The log file** keeps the numbers (they help find bugs); the log lines say "status 500" instead of "HTTP 500", so a search
  for `HTTP {` finds nothing left over.
- **"Sync problems"**: your own name for that page and its menu item.
- The `/design` demo badge "Synced" becomes **"Sent"**, so the showcase follows the rule too.

## In code (after your OK)

`Services/App/FriendlyMessages.cs`: `ForReply(status, code, apiSentence)` (sections 1 + 2), `CouldNotConnect`,
`ChangesOnAllDevicesOffline`. A console check (`minitests/p2/messagecheck`) proves every row gives its sentence and that no
sentence anywhere contains a banned word.

## How it was built (2026-12-14)

`Services/App/FriendlyMessages.cs` holds every sentence above. Services call `FriendlyMessages.ForReply(status, code, error)`
after a "no", `FriendlyMessages.CouldNotConnect` when the request never got through, and `WithReason("Couldn't load your
devices.", ...)` where the screen says what failed first. One difference from the table: `bad_request` keeps the API's own
sentence (the API puts that code on every 400, even the useful ones). Check: `minitests/p2/messagecheck` (`dotnet run`).
