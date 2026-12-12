# Breach plan (internal)

*Written 2026-11-28 (L3). What to do if personal information is lost, stolen, seen by someone who shouldn't, or might have been.
Read it once now; follow it step by step if it ever happens. Not legal advice. ⚖️ Have the lawyer confirm at L8.*

**Rule zero: write everything down as you go** (time, what you saw, what you did) in `03-breach-register.md`. Even if it turns out to be
nothing. The law requires a record of **every** breach, and notes made at the time are worth far more than memories later.

---

## What counts as a breach

Any loss of, unauthorised access to, or unauthorised disclosure of personal information, by accident or attack. Examples for this app:
- someone gets into the server, database (Neon), file storage (R2) or email provider account;
- a secret leaks (`.env`, `SECRET_KEY`, R2 key, Google client secret, database password), e.g. pushed to GitHub;
- a bug lets one user see another user's products, files or sales;
- a laptop with a database copy or `.env` is lost or stolen;
- an email with codes/links goes to the wrong person in bulk;
- the audit log shows someone got into accounts that aren't theirs (many successful sign-ins from one IP, etc.).

---

## Step 1: Contain (first hour)

Stop it getting worse. Pick what fits:

| Problem | Action |
|---|---|
| Someone may have sign-in tokens | Sign **everyone** out: `python manage.py shell -c "from knox.models import AuthToken; AuthToken.objects.all().delete()"` (also removes every device row). Users just sign in again; unsent offline changes are kept on their devices |
| `SECRET_KEY` leaked | New key in Render's environment, redeploy. (Makes outstanding email codes useless; tokens are separate, so also do the line above) |
| R2 / database / email / Google secret leaked | Make a new key in that provider's dashboard, put it in Render's environment, delete the old key, redeploy |
| A bug exposes data | Turn off the affected endpoint (comment out its URL in `api_url.py`, deploy) until fixed |
| Admin account compromised | Change its password; check admin's history (Django admin → recent actions) |
| Ongoing attack | Render dashboard → suspend the service. The app keeps working offline; changes sync later |

Keep evidence: **don't delete logs or rows** while investigating. Copy what matters (AuthEvent rows, Render logs) somewhere safe first.

## Step 2: Assess (as soon as possible, within days)

Answer and write down:
1. **What** information? (emails? passwords (hashed)? business data? pattern files? IPs?)
2. **Whose**, and **how many** people? (AuthEvent and table queries; a list of affected accounts)
3. **When** did it start and end? How was it found?
4. **Real risk of significant harm?** Think about:
   - **how sensitive** it is (emails + hashed passwords + business records = moderate; a list of emails alone = low; anything letting
     someone sign in as the user = high), and
   - **how likely** it is to be misused (an attacker on purpose = likely; an encrypted laptop that was lost = unlikely).
   "Significant harm" includes humiliation, damage to reputation or relationships, financial loss, identity theft, loss of business.

**Quebec wording:** a "confidentiality incident" with a "risk of serious injury". Same test in practice.

## Step 3: Report, if there's a real risk of significant harm

Do all that apply, **as soon as feasible** (don't wait to have every answer; reports can be updated):

| Who | When it applies | How |
|---|---|---|
| **Office of the Privacy Commissioner of Canada** (PIPEDA) | Real risk of significant harm, any affected person | Breach report form on priv.gc.ca |
| **Office of the Information and Privacy Commissioner of Alberta** (PIPA s.34.1) | Real risk of significant harm (you're an Alberta business) | Breach notification form on oipc.ab.ca. "Without unreasonable delay" |
| **Commission d'accès à l'information du Québec** (Law 25) | Risk of serious injury **and** a Quebec resident is affected | Incident form on cai.gouv.qc.ca |
| **The affected people** | Real risk of significant harm | Email each one directly (template below) |
| Others who can reduce the harm | e.g. Google if Google sign-in is involved; the police for theft/extortion | Phone/email |

Look up each commissioner's current form when it happens; the forms change. Knowingly failing to report or keep records under PIPEDA
can mean a fine, so when unsure, report.

### Email template for affected users (fill in, keep it plain)
> **Subject:** Important: a security problem affecting your {INSERT_APP_NAME_HERE} account
>
> On {DATE} we found that {WHAT HAPPENED, one or two sentences}. It affected {WHAT INFORMATION} for your account between {START} and {END}.
>
> **What we've done:** {e.g. signed every device out, fixed the problem, changed our keys}.
> **What you can do:** {e.g. sign in again; if you use the same password elsewhere, change it there; watch for emails pretending to be us}.
>
> We're sorry. If you have questions, reply to this email or write to {PRIVACY_EMAIL}. You also have the right to complain to the Office
> of the Privacy Commissioner of Canada (priv.gc.ca) or the Office of the Information and Privacy Commissioner of Alberta (oipc.ab.ca)
> [Quebec residents: the Commission d'accès à l'information, cai.gouv.qc.ca].
>
> {INSERT_LEGAL_NAME_HERE}

French version: translate at the time (or keep a pre-translated copy once the French documents are checked).

## Step 4: Record (always, even with no report)

Fill in a row in `03-breach-register.md`. Keep each record **at least 5 years** (Quebec's register rule; PIPEDA's 24 months is covered
by that). ⚖️

## Step 5: Learn

Within a couple of weeks: what let it happen, what change stops it next time (a code fix, a test, a setting), and whether the Privacy
Policy or this plan needs updating. Write it in the register row.

---

## Prepared in advance (so a bad day is shorter)

- [ ] Render, Neon, Cloudflare, email provider, Google Cloud: **2-step sign-in turned on** for your account on each (P-3)
- [ ] Know where each secret is set (Render environment) and how to make a new one (`06-service-providers.md`)
- [ ] The "sign everyone out" command above tested once on your PC
- [ ] `{PRIVACY_EMAIL}` mailbox exists and you see its mail
