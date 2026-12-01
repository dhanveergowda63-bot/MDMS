# Mdms.Data

EF Core model and migrations for the MDMS PostgreSQL database. Only `Mdms.Api` uses this project; the frontends go through the API.

## Tables

| Table | Holds |
|---|---|
| `zones` | Zones; `status` Active / Deactivated |
| `users` | All users. `zone_id` is null only for enterprise; PBKDF2 `password_hash`, `salt`, `kdf_iterations`; lockout fields |
| `password_history` | Old password hashes, to block reuse |
| `password_reset_tokens` | SHA-256 of reset tokens, single use, with expiry |
| `meters` | Meters; `(owner_id, zone_id)` must match the owner's zone |
| `meter_readings` | Raw readings; every chart and total is aggregated from here |
| `alerts` | Alerts raised by meters |
| `bills` | One bill per customer per month |
| `notifications` | In-app notifications per user |
| `audit_logs` | Who did what. `zone_id` = the zone the change affects; zone admins see only their zone |
| `zone_settings` | Alert thresholds and channels, one row per zone |
| `enterprise_settings` | One row (`id = 1`) of enterprise settings as JSON |

Names are snake_case. Rows are deactivated, not deleted: every FK is `ON DELETE RESTRICT` except `password_history`.

Text columns with fixed values (status, role, severity, tariff) use the constants in `Entities/DbValues.cs`; the database rejects anything else. Store emails lower-case.

## Set up a local database

**Option A: PostgreSQL installed on Windows.** In `psql` as the `postgres` superuser:

```sql
CREATE ROLE mdms LOGIN PASSWORD '<choose a dev password>';
CREATE DATABASE mdms OWNER mdms;
```

If your local server uses `trust` authentication (no passwords), create the role without `PASSWORD` and leave `Password=` out of the connection string.

**Option B: Docker.** Fill in `POSTGRES_PASSWORD` in `/.env` (copy of `/.env.example`), then `docker compose up -d db`.

## Apply the migrations

```powershell
$env:ConnectionStrings__Mdms = "Host=localhost;Port=5432;Database=mdms;Username=mdms;Password=<your dev password>"
dotnet ef database update --project backend/Mdms.Data
```

Install the tool once with `dotnet tool install -g dotnet-ef`.

## Change the schema

1. Edit the entity and its configuration in `Configurations/`.
2. `dotnet ef migrations add <Name> --project backend/Mdms.Data`
3. Read the generated migration before committing it.

## Use it from the API

```csharp
builder.Services.AddMdmsData(builder.Configuration);   // needs ConnectionStrings:Mdms
```

Keep the connection string in `dotnet user-secrets` or the `ConnectionStrings__Mdms` env var, never in `appsettings.json`.
