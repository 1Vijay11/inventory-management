# Privacy Policy

**{INSERT_APP_NAME_HERE}**
Version {EFFECTIVE_DATE} · Effective {EFFECTIVE_DATE}
[Version française](/fr/privacy)

This policy explains what personal information {INSERT_APP_NAME_HERE} ("the app", "we", "us") collects, why, where it's kept,
for how long, and what you can do about it. We wrote it in plain language on purpose. If anything is unclear, ask us
(section 13).

---

## 1. Who we are

The app is run by **{INSERT_LEGAL_NAME_HERE}**, based in Alberta, Canada. We're responsible for the personal information
described in this policy.

**Privacy Officer:** the person responsible for privacy at {INSERT_LEGAL_NAME_HERE} has the title *Privacy Officer* and can be
reached at **{PRIVACY_EMAIL}**. That person also answers questions about how our service providers outside Canada handle
your information (section 6).

## 2. The short version

- We collect what's needed to run your account and your inventory and market records. Nothing more.
- **No ads. No analytics or tracking tools. We never sell or rent your information.**
- Your business data (products, photos, patterns, sales) is **yours**. You can download it or delete it at any time.
- The app is for **adults (18+)** only.

## 3. What we collect

### 3.1 Your account
- **Username, email address, and password.** We never store your password itself. We store a one-way scrambled version
  (a "hash", using Argon2) that can check a password but can't be turned back into it.
- **If you sign in with Google:** Google tells us your Google account's permanent ID number and your email address, and
  confirms that Google has verified that email. **That's all we ask Google for.** We don't ask for your name, photo,
  contacts or anything else, and we don't keep any Google access to your account.
- **Proof of what you agreed to:** each version of these terms you accepted, when, the internet (IP) address you accepted from,
  and that you confirmed you're 18 or older. When the terms change and you accept the new version, the record of the earlier
  one is kept too.

### 3.2 Keeping your account safe
- **Signed-in devices:** a name for each device you sign in on (for example "Pixel 7"), its type (Android/Windows), and when it
  signed in, so you can see your devices and sign one out. Each device gets its own sign-in key, which we store only in scrambled form.
- **Security log:** a record of security events (signing in, wrong passwords, lockouts, codes sent, wrong codes, sign-in paused,
  password changes and resets, Google connected or disconnected, account deleted), with the username, IP address, the app or browser details sent with the request, and the time.
- **One-time codes** we email you (codes to confirm your email, sign-in codes, password reset codes). We store these only in
  scrambled form, and they stop working within minutes.
- **Wrong-password counters** (username + IP address) used to lock an account for 15 minutes after 5 wrong passwords.

### 3.3 Your business data (what you put into the app)
- **Inventory:** products (SKU, name, price, stock, descriptions, pattern notes), categories and subcategories. If you use them,
  also each product's **cost**, low-stock level, colour, size and the date it was added, and the **product fields** you make yourself
  (their names, kinds and pick-list options) with the values you type into them. These are kept like the rest of your inventory:
  they're in your data download and are deleted with your account.
- **Product photos** you upload. We shrink them and **remove hidden information such as the GPS location** stored
  inside photos before saving them.
- **Pattern files** you upload (PDFs, images, and documents such as Word, Excel, PowerPoint, OpenDocument or text files) and pattern links. These are private: only you can open them.
- **Business profile:** the display name the app shows for you (it starts as your username), and, if you fill them in, your
  business name, your type of business, and a **business logo**. We shrink the logo and remove hidden information from it the same
  way as product photos. It's private and counts towards your storage.
- **Settings and layouts:** your account settings (for example whether you use categories) and your **layout profiles**: how the
  app looks on your devices (colours, light or dark, which columns and totals show, sort order, filters). These are preferences
  about the app, not information about you.
- **Markets and sales:** market sessions, sales, items sold (with the product's cost at the time, if you set one), payment type (cash/card), discounts, tips, expenses, notes, stock counts,
  and your in-progress cart.
- **Customer age group:** when you record a sale, you can pick a rough age group for the buyer (child, teen, young adult, adult)
  for your own sales statistics. It's your guess, it's never linked to a name or any other detail about that person, and we
  can't identify anyone from it.
- **Technical copies of replies:** when the app sends a change, the server keeps a copy of its reply for a while, so that a change
  sent twice (for example after a dropped connection) isn't saved twice.

### 3.4 What we do NOT collect
We don't collect your location, contacts, camera or microphone, advertising IDs, or browsing activity. The app has no analytics,
crash-reporting or advertising tools inside it. Card numbers never pass through the app (it records *that* a sale was paid by card,
nothing about the card).

## 4. Why we use it

| Information | Used to |
|---|---|
| Account details | Create your account, sign you in, email you sign-in codes and important account messages |
| Google ID + email | Sign you in with Google |
| Consent record | Prove what you agreed to and that you confirmed you're an adult |
| Devices, security log, counters, codes | Keep your account safe, stop password-guessing, investigate problems or attacks |
| Business data | Run the app: show, sync and calculate your inventory and market statistics |
| Copies of replies | Stop changes from being saved twice |

We use your information **only for these purposes**. If we ever want to use it for something new, we'll update this policy and
ask you again first (section 12).

**Emails:** we only send emails you need for your account (confirming your email, sign-in codes, password changes, security notices, account
deletion, and notices about changes to this policy). We don't send newsletters or marketing.

## 5. On your device

The app keeps a copy of your data on your phone or computer so it works offline:
- Your **sign-in key** is kept in your device's secure storage (encrypted by the operating system).
- An **offline copy** of your data, cached photos, and files waiting to upload are kept in the app's private folder. The app itself
  doesn't add extra encryption to this copy, so we recommend keeping a screen lock on your device (Android encrypts its storage by
  default; on Windows, BitLocker or Device Encryption does the same).
- **Which layout profile this device uses** is kept only on that device.
- A **technical log** (errors and activity, which can include your username and product names, but never passwords or codes) is kept
  on your device to help fix problems. **It's never sent to us**, and it's deleted when you sign out.

When you sign out with nothing waiting to sync, the app deletes the offline copy from that device. If changes are still waiting
to sync, it keeps them until you sign in again. When you delete your account, the app deletes everything from that device, and your other
devices remove their copy the next time the app is opened there online.

## 6. Who else handles your information

We use a few companies to run the app. They handle your information **only to provide their service to us**, under their own
security and data-protection terms. We don't share your information with anyone else unless the law requires it (for example, a valid
court order).

| Company | What they do for us | What they handle |
|---|---|---|
| **Render** | Runs our server | Everything you send to the app passes through it; server logs |
| **Neon** | Our database | Your account and business data |
| **Cloudflare (R2)** <!-- needs K4 --> | File storage | Product photos, logos and pattern files |
| **{EMAIL_PROVIDER}** | Sends our emails | Your email address and the email's contents (codes, security notices) |
| **Google** | "Sign in with Google" (only if you use it) | Google learns you signed in to our app |

**Information stored outside Canada.** These companies store information in **{HOSTING_COUNTRIES}**. While it's there, it's
protected by our agreements with them, but it may be accessible to courts, law enforcement and national security authorities of
those countries under their laws. To ask about how these providers handle your information, contact our Privacy Officer at
{PRIVACY_EMAIL}.

The app stores its own fonts and design files, so opening the app doesn't contact any other company.

## 7. How long we keep it

| Information | Kept |
|---|---|
| Account, consent record, business data, business profile and logo, settings and layout profiles, photos, pattern files | Until you delete them or delete your account |
| An account whose email was never confirmed | Deleted 7 days after it was created (it can't hold any data) |
| Signed-in devices | Until you sign out that device, or 30 days after the device was last used |
| Security log | **90 days**, also after your account is deleted (to investigate attacks or misuse) |
| One-time codes, links, sign-in attempts | Deleted within about a day after they expire |
| Wrong-password counters | At most 1 day |
| Copies of replies | 90 days |
| Server logs (our hosting provider) | {SERVER_LOG_DAYS} days |
| Database backups | Up to {BACKUP_DAYS} days. Deleted information can stay in a backup until that backup expires; we never restore it into the app except to recover from a disaster |

The deletion of old rows runs automatically every day.

## 8. How we protect it

- All connections between the app and our server are encrypted (HTTPS).
- Passwords, codes and sign-in keys are stored only in scrambled form.
- Every sign-in with a password needs a code we email you. Google sign-ins are protected by Google's own checks.
- Accounts lock for 15 minutes after 5 wrong passwords, and our server limits how fast anyone can try.
- Each account can only ever see its own data. Photos, logos and pattern files are private and only open for their owner.
- You can see every device signed in to your account and sign any of them out.

No system is perfectly secure. If a breach ever happens that could cause you significant harm, we'll tell you and the privacy
commissioners as the law requires (section 11).

## 9. Your rights and choices

You can:
- **See and download your information:** in the app, *Account → Your data* gives you a file with your account details and all your
  records (as spreadsheet-friendly CSV files). Your photos and pattern files can be opened and saved from the app.
- **Correct it:** edit your products and records in the app, or change your password in *Account*. For anything you can't change
  yourself, email {PRIVACY_EMAIL}.
- **Delete your account:** in the app, *Account → Delete account*. This deletes your account, your business data, photos and pattern
  files. If you can't sign in, see [Delete your account](/delete-account).
- **Withdraw your consent:** the app can't work without the information in section 3, so withdrawing consent means deleting your
  account. You can download your data first.
- **Ask us a question or make a complaint:** email {PRIVACY_EMAIL}. We'll answer within **30 days**, free of charge. To protect you,
  we may ask you to write from your account's email address or confirm a detail about your account.

If you're not satisfied with our answer, you can complain to:
- the **Office of the Privacy Commissioner of Canada** (priv.gc.ca),
- the **Office of the Information and Privacy Commissioner of Alberta** (oipc.ab.ca),
- if you live in Quebec, the **Commission d'accès à l'information du Québec** (cai.gouv.qc.ca).

## 10. Adults only

The app is a business tool for adults. You must be **18 or older** to use it, and we ask you to confirm this when you sign up. We
don't knowingly collect information from anyone under 18. If we learn that an account belongs to someone under 18, we'll delete it.
If you believe a minor has an account, tell us at {PRIVACY_EMAIL}.

## 11. If something goes wrong

If a breach of security involving your personal information creates a real risk of significant harm to you, we'll notify you as soon
as we can, and report it to the Office of the Privacy Commissioner of Canada, the Office of the Information and Privacy Commissioner of
Alberta and, where it affects Quebec residents, the Commission d'accès à l'information du Québec. We keep a record of every breach,
however small.

## 12. Changes to this policy

The version date is at the top of this page.
- **Small changes** (fixing wording, a new contact address) take effect when we publish them.
- **Important changes** (new kinds of information, a new purpose, a new kind of company handling your information): the app will
  show you the new version and ask you to accept it before you continue. You can still download your data or delete your account
  without accepting.

## 13. Contact

Privacy questions, requests and complaints: **{PRIVACY_EMAIL}**
Everything else: **{SUPPORT_EMAIL}**
{INSERT_LEGAL_NAME_HERE}, Alberta, Canada
