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
| `meter_readings` | Raw readings; every chart and total is aggregated from here. `source` is SmartMeter / Manual / Estimated, `notes` is optional |
| `alerts` | Alerts raised by meters |
| `bills` | One bill per customer per month |
| `bill_days` | Daily lines of a bill, per meter: date, register at the end of the day, consumption, cost (Bill Details page). The cost is stored, not computed, so it stays fixed when tariffs change |
| `notifications` | In-app notifications per user |
| `audit_logs` | Who did what. `zone_id` = the zone the change affects; zone admins see only their zone |
| `zone_settings` | Alert thresholds and channels, one row per zone |
| `enterprise_settings` | One row (`id = 1`) of enterprise settings as JSON |

Names are snake_case. Rows are deactivated, not deleted: every FK is `ON DELETE RESTRICT` except `password_history` and `bill_days`, which are deleted with their user or bill.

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

## Shared database (Prisma Postgres)

The team shares one hosted database (Prisma Postgres, free plan, PostgreSQL 17) for common data and the demo. Develop against your local database; use the shared one only when you need the team's data.

**Limits of the free plan**

- **200,000 SQL statements per month for the whole team.** Every statement counts, including `BEGIN`/`COMMIT`. When the limit is reached, queries are blocked until the 1st of the next month.
- 10 pooled connections and about 5 direct connections in total.
- No backups.

**Rules**

- Each person gets their own connection string from Alex in a direct message. Never put it in git, appsettings, screenshots or group chats. If one leaks, tell Alex: it is deleted and a new one issued.
- **Only Alex applies migrations to the shared database.** No `Database.Migrate()` in the API, no `dotnet ef database update` against it.
- TLS is required. Use `SSL Mode=VerifyFull`, which also checks the server certificate. `Require` only encrypts and does not stop a man in the middle.

**Connection strings** (Npgsql format; Npgsql does not accept `postgres://` URLs)

API, through the Prisma pooler (`pooled.` host), in user-secrets of the API project:

```powershell
dotnet user-secrets set "ConnectionStrings:Mdms" "Host=pooled.db.prisma.io;Port=5432;Database=postgres;Username=<user>;Password=<password>;SSL Mode=VerifyFull;Maximum Pool Size=3;No Reset On Close=true"
```

`Maximum Pool Size=3` keeps the team inside the 10 pooled connections; `No Reset On Close=true` is the Npgsql setting for PgBouncer-style poolers.

Migrations, `psql` and `pg_dump` use the direct host `db.prisma.io` without the pool settings:

```
Host=db.prisma.io;Port=5432;Database=postgres;Username=<user>;Password=<password>;SSL Mode=VerifyFull
```

**Keep the password out of commands (optional).** Both `psql` and Npgsql read `%APPDATA%\postgresql\pgpass.conf`. One line per server, `host:port:database:user:password` (escape `:` and `\` in the password with `\`):

```
db.prisma.io:5432:postgres:<user>:<password>
pooled.db.prisma.io:5432:postgres:<user>:<password>
```

Then leave `Password=` out of the connection string.

**psql on Windows.** The EDB build of `psql` cannot see the Windows certificate store, so `sslrootcert=system` fails with `certificate verify failed`. Give it a CA bundle explicitly, for example the one that comes with Git, or `isrgrootx1.pem` from letsencrypt.org:

```powershell
& "C:\Program Files\PostgreSQL\18\bin\psql.exe" "host=db.prisma.io port=5432 dbname=postgres user=<user> sslmode=verify-full sslrootcert='C:/Program Files/Git/ucrt64/etc/ssl/certs/ca-bundle.crt'"
```

.NET uses the Windows store, so Npgsql needs nothing extra.

**Applying migrations to the shared database (Alex).** In a separate terminal, so the variable does not stay in your working one:

```powershell
$env:ConnectionStrings__Mdms = "Host=db.prisma.io;Port=5432;Database=postgres;Username=<user>;SSL Mode=VerifyFull"
dotnet ef migrations list      # check: shows which migrations are (Pending) on the shared database
dotnet ef database update
```

Close the terminal afterwards. Without the variable, `dotnet ef` uses the local database.

## Change the schema

1. Edit the entity and its configuration in `Configurations/`.
2. `dotnet ef migrations add <Name> --project backend/Mdms.Data`
3. Read the generated migration before committing it.

## Use it from the API

```csharp
builder.Services.AddMdmsData(builder.Configuration);   // needs ConnectionStrings:Mdms
```

Keep the connection string in `dotnet user-secrets` or the `ConnectionStrings__Mdms` env var, never in `appsettings.json`.
