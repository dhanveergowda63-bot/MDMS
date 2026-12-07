# MDMS Phase 2 — 10-minute demo script

Order: logins → 401/403 → create/edit/deactivate → password reset → CSV import/export → reports/PDF → charts → map → notifications.
Everything is shown in the **C# app** (http://localhost:5210); the React app uses the same API.

## Before the demo (15 minutes earlier)

- [ ] Use a **freshly seeded local database**, not the shared one. It has unread notifications for the demo accounts and uses none of the shared free-tier quota. See README, "Set up and run" steps 2–4.
- [ ] Check `Email__Username` / `Email__Password` (Ethereal) are set in `.env`. A reset requested from the C# app already links to the C# app, so leave `Email__AppBaseUrl` unset.
- [ ] Start the API and the C# app. The API log must say `Database: localhost/...`.
- [ ] Open these tabs:
  1. http://localhost:5210/login
  2. https://ethereal.email/messages (logged in)
  3. A PowerShell window in the repo root
- [ ] Keep `docs/demo/customers-valid.csv` and `docs/demo/customers-with-errors.csv` handy.
- [ ] Optional: run `./scripts/security-check.ps1` once (README, "Security checks") so its output is ready to show.
- [ ] Zoom the browser to 125% so the audience can read it.

Accounts (all use the seed password): **enterprise** `divya.kapoor1@example.com` · **zone admin** `chatur.acharya2@example.com` · **customer** `aatmaja.ahuja10@example.com`.

---

## 1. Logins for 3 roles — 1:00

| Click | Say |
|---|---|
| Log in as the **customer**. | "One API serves both frontends. Login returns a signed JWT. The C# app keeps it in an encrypted, HttpOnly cookie, so browser scripts never see it." |
| Point at the sidebar: Dashboard, Bills, Meter Data, Alerts. Log out. | "Each role gets its own menu and its own area." |
| Log in as the **zone admin** and show the dashboard. Log out. | "A zone admin only ever sees Mangalore. The zone comes from the token, never from the URL." |
| Log in as **enterprise** and stay logged in. | "Enterprise sees every zone." |

## 2. 401 and 403 — 1:00

| Click | Say |
|---|---|
| In a second browser window (private), open `localhost:5210/enterprise/dashboard`. | "Not signed in: sent to login." |
| Sign in there as the customer, then open `/enterprise/dashboard`. **Access denied.** Open `/user/bills/24`: **404**. | "Wrong role gives 403. Another customer's bill gives 404, as if it didn't exist, so we leak nothing." |
| In PowerShell: `./scripts/security-check.ps1 -Password ...` (or show the prepared output). | "The same rules at the API level: 35 checks for missing, expired, tampered and unsigned tokens, wrong roles, and zone admins changing ids in the URL. All pass." |

## 3. Create / edit / deactivate — 1:30 (zone admin)

| Click | Say |
|---|---|
| Log in as the **zone admin**. **User Management → Add customer**: name, email, phone → save. Toast. | "Validation runs in the form and again in the API. The new customer gets a 'set your password' email." |
| **Meter Management → Add meter**: pick that customer, address, tariff, date, latitude/longitude → save. | "A meter can only belong to an active customer of my zone." |
| Open the meter → **Edit** → change the address → save. | "Every change writes an audit-log entry with who did it." |
| Tick the meter in the list → **Deactivate** → confirm. Status badge turns grey. | "Deactivating is a status change, so history is kept." |

## 4. Password reset — 1:00

| Click | Say |
|---|---|
| Log out → **Forgot password?** → enter the customer's email → "Check your email". | "The answer is the same whether or not the email exists." |
| Ethereal tab → open the newest message → click the link. | "Ethereal catches development mail. The link lasts 30 minutes, works once, and the database only stores its hash." |
| Enter a new password (the rules tick green) → **Password updated** → log in with it. | |

## 5. CSV import / export — 1:30 (zone admin)

| Click | Say |
|---|---|
| **User Management → Import CSV** → upload `customers-with-errors.csv` → **Preview**. | "Every row is checked before anything is saved: email format, phone format, and duplicates in the file and in the database." |
| Show the errors per row. No Import button. **Download error report**. | "It's all or nothing. One bad row and nothing is saved." |
| Upload `customers-valid.csv` → Preview → **Import** → "Imported 3 customers". | "Saved in one transaction, into my zone only. The zone comes from the token, not the file." |
| **Meter Management → Export CSV** and open it in Excel. | "Exports respect the page's filters and sort. Cells that start with = or + are neutralised, so Excel can't run them as formulas." |

## 6. Reports and PDF — 1:00

| Click | Say |
|---|---|
| **Reports & Analytics** → scroll to **Consumption report** → set From/To → **Show report**. | "Totals, daily average, average per meter and peak day, all calculated from API data." |
| Tick 2–3 meters in **Meters** → Show report. | "Compare meters. Dates are validated: From must be before To, at most one year." |
| **Download PDF**. | "The same period as a PDF, generated on the server with QuestPDF." |
| *(optional)* As the customer: **Bills → a bill → Download PDF**. | |

## 7. Charts — 0:45

| Click | Say |
|---|---|
| Scroll up to **Zone consumption** and click **Day / Week / Month / Year**. | "Chart.js, served from our own server with no CDN. The chosen range is in the URL, so a refresh or a shared link keeps it." |
| Click the theme toggle (moon icon). | "The charts follow light and dark theme." |

## 8. Map — 0:45 (enterprise)

| Click | Say |
|---|---|
| Log in as **enterprise** → Dashboard → the map. Click a zone. | "Every zone on a map (MapLibre with free OpenFreeMap tiles; meters now store coordinates too). Clicking a zone loads its consumption this month and its open alerts from the API." |

## 9. Notifications — 0:45

| Click | Say |
|---|---|
| Click the **bell**: unread count and the newest items. | "This is the real unread count from the API." |
| **View all notifications** → **Unread** tab → **Mark as read** on one. Toast; the count drops. | "Every action is a form post with an anti-forgery token, and the page redirects back, so the count is always correct." |
| **Mark all as read** → the badge disappears. | |

**Close (0:15):** "Phase 3 adds live meter readings, the billing run and real SMS. The API is ready for both frontends."

---

### If something goes wrong

| Problem | Do this |
|---|---|
| Map stays grey | Say "tiles come from OpenFreeMap and need internet", then move on |
| No Ethereal email | Show the "Check your email" page and skip to the next step |
| Bell shows 0 unread | You are on a database where everything is read: skip to the Notifications page and show the All tab |
| An error page | The API stopped: restart it. The C# app shows "Cannot reach the MDMS API" rather than crashing, which is worth saying |
