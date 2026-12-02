# MDMS C# frontend

`Mdms.Web` is an ASP.NET Core MVC/Razor frontend that runs independently from `web-react` and consumes the same ASP.NET Core API. It does not reference the EF Core data project and contains no database connection string. The React app has not been edited.

## Build plan

1. **Shared shell and route parity (started):** implement the MDMS header, role-specific sidebar, responsive layout, theme toggle, sign-in preview and URL map from React.
2. **API contracts and read client:** keep HTTP calls in `Services/MdmsApiClient`; map stable backend GET DTOs into frontend view models. The API base address is configured once as `ApiSettings:BaseUrl`.
3. **End-user pages:** dashboard, bill history/details, meter readings and alerts, then profile/security/notification tabs.
4. **Zone Admin pages:** dashboard, meters/details, customers, reports, alerts and zone settings. Keep user management separate from meter management and scope calls to the selected zone.
5. **Enterprise pages:** dashboard, zones/details, meters, users, reports, alerts, audit logs and enterprise settings.
6. **Reusable presentation:** stat cards, tables, badges, chart cards, filters, pagination, forms, dialogs and loading/empty/error states. Use Chart.js as specified in the brief.
7. **Integration:** connect each screen to the shared API GET endpoint and verify the full browser → MVC controller → typed HttpClient → API → PostgreSQL data path once the backend endpoints and seed data exist.

The Phase 1 brief keeps data actions read-only. Role switching and login are development previews; forms may validate locally, while create/update/delete, real authentication, payment and email actions remain inactive until later phases.

## Run

Start the shared API, then start the MVC frontend separately:

```powershell
dotnet run --project backend/Mdms.Api
dotnet run --project web-csharp/Mdms.Web
```

Open `http://localhost:5273`. The API URL defaults to `http://localhost:5272/` in `appsettings.json`; override it with `ApiSettings__BaseUrl` for a different API address. The React development server remains on its own port (`5173`); the frontend uses `5273`, and the shared API uses `5272`.

## Current API alignment

The frontend is configured to call the Phase 1 route plan: `/api/dashboard/{end-user|zone|enterprise}`, `/api/bills`, `/api/meters`, `/api/alerts`, `/api/customers`, `/api/zones`, `/api/audit-logs`, and `/api/settings/{zone|enterprise}`. At the current repository state, the backend exposes only its starter WeatherForecast endpoint, so the page shell shows an API unavailable state until the shared read endpoints are implemented.

No C# frontend screen reads JSON Server or connects directly to PostgreSQL. No API controllers or database files are owned by this project.
