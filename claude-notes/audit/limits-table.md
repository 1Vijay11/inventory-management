# Limits table: one set of numbers for the app and the server

*Written 2026-12-01 in F5e Step 1 (F5e came before F5a, so this file is the master copy).*

- **App:** `Services/offline/FieldLimits.cs` (one `const` per row + `CheckText`, `CheckWholeNumber`, `CheckMoney`, `CheckWebLink`).
- **Server:** `inventory/limits.py` (one constant per row, same names in Python style, e.g. `CATEGORY_NAME_MAX`) + `inventory/readers.py`
  (`read_text`, `read_whole_number`, `read_money`, `read_yes_no`, `read_id_list`, `read_web_link`, `body_as_dict`), written in F5a
  from this table. Views start using them in F5b (products) and F5c (markets). New passwords: `password_rules.PasswordMaxLength`.
- **Change a number → change it here, in `FieldLimits.cs` and in `limits.py`, together** (same rule as `UploadRules` / `files.py`).
  If the app allowed more than the server, a saved change would bounce later as a Sync Issue; if it allowed less, the user would be
  blocked for no reason.

## Rule for every text (user, 2026-12-01)

**Spaces before or after a text are never saved, only spaces in the middle.** Every app service trims every text before it checks
and saves it (product name, description, pattern notes, pattern name + link, category / subcategory names, market name + notes,
expense description). Both limits count the trimmed text, so "  Bunny  " is 5 characters. The server's readers (F5a) trim too.
**Passwords are never trimmed** (a space in a password is part of the password).

**No title-casing (user, 2026-12-01, F5b P1).** Category and subcategory names are stored exactly as typed (trimmed only), so
`iPhone cases` or a lowercase acronym stays as written. The server's 4 `.title()` calls and the app's `NameRules.ToServerTitleCase`
are gone, so the phone shows what the server stores. Names saved before this keep the capitals they already have.

## The numbers

| Field | Rule | `FieldLimits` constant(s) | Where it's typed in the app |
|---|---|---|---|
| product name | 3–255 characters | `ProductNameMin/Max` | AddProduct, EditProduct |
| SKU | optional text, 0–50 characters, unique per account when filled in (DATA-1, 2026-12-12) | `SkuMaxLength` | AddProduct, EditProduct |
| price | money 0.00–9,999.99 | `PriceMin/Max` | AddProduct, EditProduct |
| stock | whole number 0–1,000,000 | `StockMin/Max` | AddProduct, EditProduct |
| description, pattern notes (`patternDescription`) | 0–5,000 characters | `DescriptionMax` | AddProduct, EditProduct |
| category / subcategory name | 3–100 characters | `CategoryNameMin/Max` (used by `NameRules`) | product pages: new + inline rename boxes |
| pattern name (link or file) | 1–255 characters | `PatternNameMin/Max` | EditProduct |
| pattern link | `http://` or `https://` only, ≤ 500 | `WebLinkMax`, `CheckWebLink`, `IsWebLink` | EditProduct |
| market name | 1–255 characters | `MarketNameMin/Max` | MarketStart |
| market notes | 0–5,000 characters | `MarketNotesMax` | MarketStart, MarketDetail |
| expense description | 1–255 characters | `ExpenseDescriptionMin/Max` | MarketDetail |
| expense amount | money 0.00–999,999.99 | `ExpenseAmountMin/Max` | MarketDetail |
| discount, tip | money 0.00–99,999.99 | `DiscountTipMin/Max` | SaleNew, SaleEdit |
| sale total | must fit 999,999.99 | `SaleTotalMax` | (worked out, not typed) |
| sale line quantity | whole number 1–10,000 | `SaleQuantityMin/Max` | SaleEdit (SaleNew adds one at a time) |
| lines per sale | at most 200 | `SaleLinesMax` | SaleNew, SaleEdit |
| category id list (a product's categories) | at most 100 ids | `ProductCategoriesMax` (checked in `ProductService`) | product pages (category ticks) |
| `change-stock` action | exactly `add` or `minus` | *server only* | — |
| search text | ≤ 100 characters (never sent) | `SearchTextMax` | Home, SaleNew, MarketDetail ×2 |
| money typed in a text box | ≤ 12 characters (app only: "$999,999.99" is 11) | `MoneyTextMax` | MarketDetail amount, SaleNew / SaleEdit discount + tip |
| username (signup) | 3–30 characters, only `a–z A–Z 0–9 . _ -`, starts with a letter or number (F8a, V1); unique ignoring capitals (database index, migration 0038) | `UsernameMin/Max` + `CheckUsername` (server: `account_rules.check_username`) | Signup |
| "Username or email" box on Login (F8c) | ≤ 254 characters (an email's maximum; the server accepts either one) | `EmailMax` | Login |
| email | ≤ 254 characters | `EmailMax` | Signup, ForgotPassword… |
| password | ≤ 128 characters (server gets the same cap in F5a) | `PasswordMax` | Login, Signup, LinkGoogle, AccountSettings |
| emailed code | exactly 6 digits | `CodeLength` | VerifyCode, ForgotPassword, AccountSettings |
| "type DELETE" box | 6 characters | `DeleteWordLength` | AccountSettings |
| low stock level (DATA-4) | whole number 0–100,000, or empty (= no warnings) | `LowStockMin/Max` | Settings (temporary) |
| display name (DATA-4) | 1–50 characters (starts as the username) | `DisplayNameMin/Max` | Settings (temporary) |
| business name (DATA-4) | 0–100 characters | `BusinessNameMax` | Settings (temporary) |
| business type (DATA-4) | one of "", handmade, clothing, food, art, resale, other | `BusinessProfileModel.BusinessTypes` | Settings (temporary) |
| layout profile name (DATA-4) | 1–40 characters, unique per account ignoring capitals; at most 10 profiles | `LayoutNameMin/Max`, `LayoutProfilesMax` | Settings (temporary) |
| layout settings JSON (DATA-4) | ≤ 20 KB; unknown keys dropped; wrong type → refused naming the key; list items ≤ 40 characters, ≤ 30 items; page size 10–500 | *server: `layout_settings.py`* (the app builds it from `LayoutSettings`) | — |
| business logo (DATA-4) | a real JPEG/PNG/WebP ≤ 15 MB, stored as a 512 px WebP, counts towards the 1 GB | `UploadRules.CheckPhoto` + `CheckStorage` | Settings (temporary) |
| field name (DATA-2) | 1–40 characters, unique per account ignoring capitals (built-ins too); at most 30 custom fields | `FieldLabelMin/Max`, `CustomFieldsMax` | Settings (temporary) |
| pick-list options (DATA-2) | 1–50 options, each 1–50 characters, none twice ignoring capitals; a pick list needs at least 1 | `ChoicesMax`, `ChoiceMin/Max` (`FieldValueRules.CleanOptions`) | Settings (temporary) |
| custom value: text / long text (DATA-2) | 0–500 / 0–5,000 characters | `FieldTextMax`, `FieldLongTextMax` | Add / Edit Product |
| custom value: whole number / decimal (DATA-2) | −1,000,000 to 1,000,000; decimal at most 3 places (refused, never rounded), plain form only (no `1e3`) | `FieldNumberMin/Max`, `FieldDecimalPlaces` | Add / Edit Product |
| custom value: money (DATA-2) | 0.00–999,999.99 (rounded to cents) | `FieldMoneyMin/Max` | Add / Edit Product |
| custom value: yes/no, date, pick list (DATA-2) | `true` / `false`; `2026-12-31` form, years 1900–2100; 1–50 characters (an old option is kept) | `FieldDateMinYear/MaxYear`, `ChoiceMin/Max` | Add / Edit Product |
| product cost / low stock / colour / size (DATA-2) | 0.00–9,999.99 / 0–100,000 / 0–50 / 0–50 characters, all optional | `CostMin/Max`, `LowStockMin/Max`, `ColourSizeMax` | Add / Edit Product |

## The sentences (the server's readers must use the same words)

| Checker | Problem | Sentence |
|---|---|---|
| text (trimmed first) | contains the NUL character `\0` (F5a, checked before the lengths) | `{Label} contains a character that can't be saved.` |
| | shorter than min, min = 1 | `{Label} can't be empty.` |
| | shorter than min, min > 1 | `{Label} must be at least {min} characters.` |
| | longer than max (trimmed text) | `{Label} must be {max} characters or fewer.` |
| whole number | outside min–max | `{Label} must be a whole number from {min} to {max}.` (numbers written like `1,000,000`) |
| money | outside min–max | `{Label} must be from {min} to {max}.` (written like `0.00` and `9,999.99`) |
| password (`CheckPasswordLength`, NOT trimmed) | longer than 128 | `{Label} must be 128 characters or fewer.` (labels: `Password`, `New password`, `Current password`) |
| code (`CheckCode`) | not exactly 6 digits 0–9 | `The code is 6 digits.` |
| username (`CheckUsername`, trimmed first; F8a) | empty | `Username is required.` |
| | shorter than 3 | `Username must be at least 3 characters.` |
| | longer than 30 | `Username must be 30 characters or fewer.` |
| | a character other than `a–z A–Z 0–9 . _ -`, or doesn't start with a letter or number | `Username can only use letters, numbers, dots, underscores and dashes, and must start with a letter or number.` |
| | (server only) not text | `Username must be text.` |
| web link | longer than 500 | `Link must be 500 characters or fewer.` |
| | not http(s) | `Link must start with http:// or https://.` |

Other sentences (app services, Step 2):

| Where | Sentence |
|---|---|
| pattern link left empty | `Link can't be empty.` (text checker, label "Link") |
| a product's categories | `A product can have at most 100 categories.` |
| sale with too many products | `A sale can have at most 200 different products. Remove some from the cart.` |
| adding to the cart (SaleNew) | `A sale can have at most 200 different products.` / `A sale can have at most 10000 of one product.` |
| sale line quantity (SaleNew / SaleEdit) | `Quantity of '{product}' must be a whole number from 1 to 10,000.` / `Quantity must be a whole number from 1 to 10,000.` |
| sale money that doesn't fit | `Subtotal must be from 0.00 to 999,999.99.` / `Total must be from 0.00 to 999,999.99.` |

Labels the app uses: `Product name`, `SKU`, `Price`, `Stock`, `Description` (product AND expense), `Pattern notes`, `Pattern name`,
`Link`, `Market name`, `Notes`, `Amount`, `Discount`, `Tip`, `Quantity`, `Category name`, `Subcategory name`.

Examples: `Category name must be 100 characters or fewer.`, `Product name must be at least 3 characters.` (already the server's
words today), `Price must be from 0.00 to 9,999.99.`

## Server-only sentences (the app never sends these values, only someone going around the app)

Decided in F5a (`06-fix-plan.md` "F5a REVISED", R1–R2). The app has no matching check because it can't produce these values:

| Reader | Problem | Sentence |
|---|---|---|
| `read_text` | not text (a number, list, dict, true/false) | `{Label} must be text.` |
| `read_whole_number` / `read_money` | the wrong kind of value (`"abc"`, `true`, `12.7` for a whole number, NaN, `1e400`) | the same sentence as "outside min–max" above (R1) |
| `read_yes_no` | not a real true/false | `{Label} must be true or false.` |
| `read_id_list` | not a list, or an item that isn't an id | `{Label} must be a list of ids.` |
| `body_as_dict` | the body is a JSON list / number / string | `The request body must be a JSON object.` |
| `change_stock` view (F5b) | `action` is anything but `"add"` / `"minus"` (or missing) | `Action must be "add" or "minus".` |

**Control characters (R2):** only NUL (`\0`) is refused, on both sides, because Postgres can't store it. Line breaks, tabs and every
other character are allowed. **Old "not a number" messages** (e.g. `Discount must be a number, 0 or more.`) go away in F5c, when
the market views switch to these readers.
