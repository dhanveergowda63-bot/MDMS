# MDMS C# web app

Server-rendered frontend (`Mdms.Web/`) built with **ASP.NET Core MVC + Razor Views**. It shows the same three role areas as the React app, and gets all of its data from the MDMS API over HTTP.

- It references only `backend/Mdms.Contracts` (the request and response shapes). It **never** references `Mdms.Data` and has no database connection string.
- All filtering, sorting and paging is done by the API. The current page, filters and sort live in the address, so a refresh or a shared link keeps them.
- The API address comes from configuration (`ApiSettings:BaseUrl`), not hard-coded.

## Run it

You need the .NET 10 SDK and the API running with a seeded database (see `backend/Mdms.Data/README.md`).

```powershell
# Terminal 1 — the API (http://localhost:5184)
dotnet run --project backend/Mdms.Api --launch-profile http

# Terminal 2 — this web app (http://localhost:5210)
dotnet run --project web-csharp/Mdms.Web --launch-profile http
```

Open **http://localhost:5210** and log in with a seeded user's email and password (the seed password is the `Seed:DevPassword` used when the database was seeded).

| Setting | Where | Default |
|---|---|---|
| `ApiSettings:BaseUrl` | `appsettings.json` | `http://localhost:5184/` |
| `ApiSettings:TimeoutSeconds` | `appsettings.json` | `15` |

## Folder structure

```
Mdms.Web/
  Controllers/          one controller per area: Account, EndUser, Zone, Enterprise, Profile, Errors
  Views/
    Shared/             layout, header, sidebar, and reusable parts (_StatCard, _MeterTable, _Pager, _BarChart, _Donut, ...)
    Account/  EndUser/  Zone/  Enterprise/  Profile/  Errors/
  ViewModels/           page models per area (never API or database entities straight from the database)
    Shared/  Account/  EndUser/  Zone/  Enterprise/  Profile/
  ViewComponents/       NotificationBell (the header bell with the real unread count)
  Services/ApiClient/   typed HttpClients: Auth, Profile (/me), Zones, Meters, Users, Bills, Alerts, Notifications, AuditLogs, Settings; BearerTokenHandler
  Infrastructure/       sign-in (Auth/) and ApiExceptionFilter (API errors -> friendly pages)
  Services/Pdf/         PdfReports: bill, zone consumption and audit-log PDFs (QuestPDF)
  Services/Export/      CsvFile (BOM, formula-injection guard) and ExportTables (columns of each CSV export)
  Ui/                   formatting (₹, kWh, India dates), URL state, status colours, icons, menus, charts
  Options/              ApiSettings
  wwwroot/css, js       one stylesheet (light/dark themes, print), one small script
```

## How a page gets its data

```
Browser -> Controller -> typed API client (HttpClient) -> MDMS API -> PostgreSQL
                      <- DTO from Mdms.Contracts       <- JSON
       <- Razor view  <- ViewModel
```

Example: `/zone/meters?status=Active&sort=-lastReadingAt&page=2` → `ZoneController.Meters` → `MetersApiClient.ListAsync` → `GET /api/v1/meters?zoneId=1&status=Active&sort=-lastReadingAt&page=2&pageSize=10`.

## Sign-in and roles

- Login calls `POST /api/v1/auth/login`. The user's id, name, role, zone and the API's **token** are stored in an **encrypted, HttpOnly cookie** (`mdms.auth`); the browser's JavaScript never sees the token. The cookie ends when the token does.
- `BearerTokenHandler` adds `Authorization: Bearer <token>` to every API call. If the API answers 401 (token expired) the user is signed out and sent to Login; 403 shows **Access denied**.
- Each area has its own authorization policy. A customer opening `/zone/...` or `/enterprise/...` gets **Access denied**; a signed-out visitor goes to **Login** and is sent back to the page afterwards.
- Zone pages always use the zone from the cookie, never from the URL. A zone admin opening another zone's meter gets **404**, and so does a customer opening someone else's bill.

## Error handling

| Situation | What the user sees |
|---|---|
| API not running or too slow | "Cannot reach the MDMS API" (503); the header and menu still work |
| Record not found | 404 page |
| Any other API error | 500 page |
| Wrong role | Access denied (403) |

## Saving

These forms save through the API (PUT). Field errors from the API (400) show under the matching field:

| Form | API call |
|---|---|
| Zone admin → Settings | `PUT /api/v1/zones/{zoneId}/settings` (the API only lets a zone admin save their own zone) |
| Enterprise → Settings & Configuration | `PUT /api/v1/enterprise-settings` (enterprise role only) |
| Profile → Profile | `PUT /api/v1/me` (name and phone; the email is the login and is read-only; the header updates straight away) |
| Profile → Security | `PUT /api/v1/me/password` (wrong current password or a weak new one shows under the field) |
| Profile → Notifications | `GET` / `PUT /api/v1/me/notification-preferences` |

Every save also writes an "Edit" entry to the audit log, with the user who saved it.

## Downloads: PDF and CSV

All the data comes through the typed API clients, so the API's role and zone checks still apply. The controllers only lay the data out.

| Download | Route | Who |
|---|---|---|
| Bill PDF: the bill values and its stored daily rows (no tariff maths here) | `/user/bills/{id}/pdf` | customer, own bills only |
| Zone consumption PDF for a chosen period (at most 366 days) | `/zone/reports/pdf?from=&to=` | zone admin, own zone |
| Audit log PDF (up to 2,000 entries) | `/enterprise/audit-logs/pdf` + the page's filters | enterprise |
| Meters CSV | `/zone/meters/export.csv`, `/enterprise/meters/export.csv` | zone admin (own zone), enterprise |
| Customers / users CSV | `/zone/users/export.csv`, `/enterprise/users/export.csv` | zone admin (own zone), enterprise |
| Audit log CSV | `/enterprise/audit-logs/export.csv` | enterprise |

- **PDF header.** Every PDF starts with the title, the period, the zone/meter context and the time it was generated (IST). QuestPDF runs under its Community licence, set in `Program.cs`.
- **CSV contents.** The Export CSV buttons pass on the search, filters and sort that are in the address. The controller pages through every result, 100 rows per API call.
- **CSV safety.** A text cell starting with `=`, `+`, `-` or `@` gets a leading `'`, so a spreadsheet does not run it as a formula. That is why phone numbers show as `'+91 …`; the CSV import removes that quote again.
- **CSV format.** Files are UTF-8 with a BOM, so Excel shows ₹ and names correctly, and are named like `MDMS-meters-2026-12-05.csv`.

### Manual check: a customer cannot download someone else's bill

1. Log in as customer A, open **Bills**, open a bill and click **Download PDF**. Note the bill id in the address (`/user/bills/48`).
2. Log out and log in as customer B. Open `/user/bills/48/pdf`. You get the **404** page, not a PDF. `/user/bills/48` is a 404 too.
3. Log in as a zone admin and open the same address. You get **Access denied**, because only customers have the `/user` pages.
4. The API refuses it as well: `GET /api/v1/bills/48` with customer B's token answers `404`.

## CSV import (zone admin)

**Meter Management → Import CSV** (or **User Management → Import CSV**) opens `/zone/import`:

1. **Upload.** Choose a `.csv` file. **Template** downloads the right header line with an example row.
2. **Preview.** Every row is shown with its problems, and nothing is saved yet. If any row has an error there is no import button; **Download error report** gives a CSV with the line, column, value and message of each error.
3. **Import.** The confirm button sends the same file again. The API checks it once more and saves all rows in one transaction, or none.
4. **Result.** The page shows how many rows were imported.

The rules and the all-or-nothing behaviour are described in the main README, under "CSV import".

## Not done yet (waiting for the API)

- **Consumption charts from readings**: there is no readings endpoint yet. The customer pages use the daily rows of each bill; zone and enterprise reports use counts.
