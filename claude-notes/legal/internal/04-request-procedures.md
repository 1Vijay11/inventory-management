# Handling privacy requests (internal)

*Written 2026-11-28 (L3). What to do when someone emails {PRIVACY_EMAIL}. Promised in the Privacy Policy §9: **answer within 30 days,
free of charge.** (PIPEDA: 30 days; Alberta PIPA: 45; Quebec: 30. We use the shortest.) Log every request in `05-request-log.md`.*

---

## First, for every request

1. **Log it** (date received = day 1 of the 30).
2. **Reply within 2 days** to say you got it and when they'll hear back.
3. **Check it's really them**, without asking for more than needed:
   - the email comes **from the account's email address**, or
   - they confirm one detail only the owner would know (their username, roughly when they signed up, a product name).
   Never ask for ID documents. If you can't confirm it's them, say so politely and don't act on it.
4. Need longer (rare)? PIPEDA allows one extra 30 days if you tell them why within the first 30. Avoid it.

## Access ("what do you have about me?")

- Most of it they can get themselves: **Account → Your data** (account file + CSVs) and opening their files in the app. Tell them how.
- If they want more (or can't sign in): send them
  - the export zip (generate it as them: in the Django shell, or ask them to sign in),
  - plus what the export doesn't include, in plain words: their signed-in devices list, and their **security log** rows
    (AuthEvent: event, time, IP, device; last 90 days).
- Explain the purposes and who handles it: point to the Privacy Policy sections.

## Correction

- Most things they can edit in the app. For anything else (e.g. a username), change it in Django admin, tell them it's done, and log it.
- If you disagree that something is wrong (rare), add a note saying they disagree, and tell them.

## Deletion by email (can't sign in)

1. Confirm it's them (above).
2. Delete the account the same way the app does, so files are removed too. Two ways:
   - **Best:** set a temporary password for them in admin, sign in as them, use Account → Delete account (this runs the exact app path:
     files, rows, goodbye email). Never keep or reuse that password.
   - Or ask Claude for a small admin action that calls the same delete code (not built yet; build it if requests ever come in).
3. Reply that it's done, and what's still kept for a while (security log 90 days, backups {BACKUP_DAYS} days): same wording as the
   delete-account page.

## Withdrawing consent

Same as deletion (the app can't run without the data). Offer the export first.

## Complaints

1. Thank them, take it seriously, look into it, and answer within 30 days with what you found and what you changed.
2. Tell them they can also complain to the Office of the Privacy Commissioner of Canada (priv.gc.ca), the Alberta OIPC (oipc.ab.ca), or
   for Quebec residents the Commission d'accès à l'information (cai.gouv.qc.ca).
3. If the complaint shows a breach → `02-breach-plan.md`.

## A commissioner contacts you

Be polite and prompt, answer what's asked, keep copies of everything, and talk to the lawyer before sending anything long. ⚖️

## Someone under 18 has an account

Confirm with the account owner if possible, then delete the account (deletion steps above) and log it.

## Requests from police or courts

Only with a valid legal order (warrant, production order, subpoena). Check it with the lawyer first ⚖️, give only what the order covers,
and log it. Don't hand anything over on an informal request.
