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

Open **http://localhost:5210** and use one of the **demo account** buttons under the login form, or log in with any seeded user's email.

| Setting | Where | Default |
|---|---|---|
| `ApiSettings:BaseUrl` | `appsettings.json` | `http://localhost:5184/` |
| `ApiSettings:TimeoutSeconds` | `appsettings.json` | `15` |
| `DemoAccounts:Customer` / `ZoneAdmin` / `Enterprise` | `appsettings.json` | the seeded demo emails |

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
  Services/ApiClient/   typed HttpClients: Zones, Meters, Users, Bills, Alerts, Notifications, AuditLogs, Settings
  Infrastructure/       sign-in (Auth/) and ApiExceptionFilter (API errors -> friendly pages)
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

- Signing in stores the user's id, name, role and zone in an **encrypted, HttpOnly cookie** (`mdms.auth`).
- Each area has its own authorization policy. A customer opening `/zone/...` or `/enterprise/...` gets **Access denied**; a signed-out visitor goes to **Login** and is sent back to the page afterwards.
- Zone pages always use the zone from the cookie, never from the URL. A zone admin opening another zone's meter gets **404**, and so does a customer opening someone else's bill.
- **Temporary:** the API has no login endpoint yet, so sign-in finds the account by email and does not check the password, like the React app's demo login. When `POST /api/v1/auth/login` exists, only `AccountController.FindAccountAsync` changes, and the JWT goes into the same cookie.

## Error handling

| Situation | What the user sees |
|---|---|
| API not running or too slow | "Cannot reach the MDMS API" (503); the header and menu still work |
| Record not found | 404 page |
| Any other API error | 500 page |
| Wrong role | Access denied (403) |

## Saving

These forms save through the API (PUT). Field errors from the API (400) show under the matching field, and a taken email (409) shows under Email:

| Form | API call |
|---|---|
| Zone admin → Settings | `PUT /api/v1/zones/{zoneId}/settings` (always the admin's own zone) |
| Enterprise → Settings & Configuration | `PUT /api/v1/enterprise-settings` |
| Profile → Profile | `PUT /api/v1/users/{id}/profile` (the header updates straight away) |
| Profile → Notifications | `GET` / `PUT /api/v1/users/{id}/notification-preferences` |

Every save also writes an "Edit" entry to the audit log.

## Not done yet (waiting for the API)

- **Changing the password**: needs the API's login endpoints. The form validates and says so.
- **Consumption charts from readings**: there is no readings endpoint yet. The customer pages use the daily rows of each bill; zone and enterprise reports use counts.
- **Forgot/reset password emails**: the screens are ready; sending needs the API endpoints that use `Mdms.Messaging`.
