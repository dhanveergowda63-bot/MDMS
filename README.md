# MDMS — Meter Data Management System

A web app for an electricity provider to manage smart-meter data across three levels of users:

| Role | Who | What they can do |
|---|---|---|
| **End-user** | A customer | See usage, bills (PDF), meter readings and notifications |
| **Zone admin** | Runs one zone (e.g. Mangalore) | Manage the zone's meters and customers (incl. CSV import/export), reports and PDF, alerts, settings |
| **Enterprise** | Runs all zones | Manage zones, meters and users everywhere, map, reports, alerts, audit logs (CSV/PDF), settings |

**Built with:** ASP.NET Core 10 Web API · EF Core · PostgreSQL · JWT · ASP.NET Core MVC + Razor · Chart.js · MapLibre · QuestPDF · MailKit · React 19 · TypeScript · Vite

The C# API (`backend/`) owns authentication, role and zone scope, PostgreSQL persistence, billing, payments, and automatic alert evaluation. MVC (`web-csharp/`) and React (`web-react/`) use the same API. The .NET simulator (`tools/Mdms.Simulator/`) sends cumulative readings through the authenticated ingestion endpoint. Phase 3 alert lifecycle and incremental chart updates are implemented in MVC. See [Known limitations](#known-limitations) for the remaining verification and React parity gaps.

---

## Contents

- [Set up and run](#set-up-and-run) · [Run everything with Docker](#run-everything-with-docker)
- [Email (Ethereal or real SMTP)](#email-ethereal-or-real-smtp)
- [Demo accounts](#demo-accounts)
- [Security checks](#security-checks)
- [Tariff and billing commands](#tariff-and-billing-commands)
- [Simulator and reading ingestion](#simulator-reading-ingestion)
- [Alerts and verification](#automatic-alert-verification-d27)
- [Polling and live charts](#mvc-dashboard-polling-d42)
- [Automated checks and safe demonstration](#automated-checks-and-safe-demonstration)
- [Known limitations](#known-limitations)
- [Pages](#pages) · [Project structure](#project-structure) · [CSV import](#csv-import-zone-admin--all-or-nothing)
- [Troubleshooting](#troubleshooting) · [Working on the code](#working-on-the-code)
- Earlier isolated demo script: [docs/DEMO.md](docs/DEMO.md)

---

## Set up and run

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org) 20.19+ or 22.12+, Git, and PostgreSQL 18 (or [Docker](https://www.docker.com/) to run it). Install the EF Core tool once:

```powershell
dotnet tool install -g dotnet-ef
```

### 1. Create `.env`

Copy `.env.example` to `.env` in the repo root. `.env` is git-ignored: **never commit it** and never paste its values in chats or screenshots. The API, `dotnet ef` and Docker all read it.

| Name | What it is |
|---|---|
| `Jwt__SigningKey` | Key that signs the login tokens: at least 32 random characters (`.env.example` shows how to generate one) |
| `Cors__AllowedOrigins__0` | The React dev server's origin, so the browser may call the API |
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | The local Docker database and its user (Docker creates them) |
| `ConnectionStrings__Mdms` | **The database the API and `dotnet ef` use.** A `Host=...;Port=...;Database=...;Username=...;Password=...` string or a `postgres://` URL |
| `Simulator__ApiKey` | Shared secret for API ingestion and simulator meter discovery. Supply it privately to the API and simulator. |
| `AlertEvaluation__Enabled`, `AlertEvaluation__AbnormalReadingEnabled`, `BillDueJob__Enabled` | Background job switches. Keep all three false in the shared review or read-only demo environment. |
| `Email__Username`, `Email__Password` | SMTP login (see [Email](#email-ethereal-or-real-smtp)) |
| `Email__AppBaseUrl` *(optional)* | Default frontend for email links: React `http://localhost:5173`. A "Forgot password" link opens the app it was requested from (C# app: `Email:AppBaseUrls:csharp`, `http://localhost:5210` in Development) |
| `Security__RequireAuthentication` *(optional)* | Leave unset (= `true`). `false` is refused outside Development |

For the React app, copy `web-react/.env.example` to `web-react/.env.local` if you need to change `VITE_API_URL` (default `http://localhost:5184`) or `VITE_MAP_STYLE_URL`. These values reach the browser, so never put secrets there.

**Which database?** One value decides it: `ConnectionStrings__Mdms`. The API logs `Database: <host>/<db>` at start-up, so you can always see which one it uses. A real environment variable wins over `.env`, and `.env` wins over user-secrets.

- **Your own local database** (recommended for development and for the demo): steps 2–4 below.
- **The shared cloud database** (Prisma Postgres) uses the connection from the team's password manager. Skip the local setup, migration, and seed commands below. Only Alex applies shared migrations. Confirm the startup database log, review the [Prisma connection settings](backend/Mdms.Data/README.md#shared-database-prisma-postgres), and coordinate any write testing with the team.

### 2. Start a local database

```powershell
docker compose up -d db        # PostgreSQL 18 on 127.0.0.1:5432, using POSTGRES_* from .env
```

Or use a PostgreSQL you installed yourself (see [backend/Mdms.Data/README.md](backend/Mdms.Data/README.md)).

### 3. Run the migrations

With `ConnectionStrings__Mdms` pointing at your local database:

```powershell
dotnet ef database update --project backend/Mdms.Data
```

### 4. Seed the dev accounts and data

The seed fills an **empty** database from `web-react/db.json` (zones, users, meters, readings, bills, alerts, notifications). Every seeded user gets the same dev password, which you choose:

```powershell
cd backend/Mdms.Api
dotnet user-secrets set "Seed:DevPassword" "<a dev password>"
cd ../..
dotnet run --project backend/Mdms.Api -- --seed
```

It prints `Seed done.`, or `Database already has data; seed skipped.` (seeding never overwrites data). `--seed` only works in Development.

### 5. Start the API, the C# app and the React app

Use one terminal for each:

```powershell
dotnet run --project backend/Mdms.Api --launch-profile http        # API      http://localhost:5184  (API docs: /scalar)
dotnet run --project web-csharp/Mdms.Web --launch-profile http     # C# app   http://localhost:5210
cd web-react; npm install; npm run dev                             # React    http://localhost:5173
```

Sign in to either frontend with a [demo account](#demo-accounts). Both frontends get their data from the API. For a non-default API URL, set `ApiSettings__BaseUrl` in the MVC terminal and `VITE_API_URL` in the React terminal before startup. For example, the controlled Phase 3 run used API port `5186` and MVC port `5212`. Those ports are specific to that run.

| Runs on | What |
|---|---|
| http://localhost:5184 | The API (`/scalar` for the API docs, Development only) |
| http://localhost:5210 | The C# MVC app (settings in `web-csharp/Mdms.Web/appsettings.json`, `ApiSettings:BaseUrl`) |
| http://localhost:5173 | The React app |

---

## Run everything with Docker

One command starts the whole application in five containers: the C# web app (`web`), the API (`api`), the meter command Worker (`worker`), PostgreSQL (`db`) and RabbitMQ (`rabbitmq`). They share the `mdms` Docker network and find each other by name: the web app calls `http://api:8080`; the API saves bulk meter commands in `db` and publishes them to `rabbitmq`; the Worker consumes them, runs the simulated command and saves the result in `db`.

**1. Fill in `.env`** (copy `.env.example` if you have none). Docker needs:

| Key | What |
|---|---|
| `POSTGRES_PASSWORD` | Password of the database in the `db` container |
| `RABBITMQ_PASSWORD` | Password of RabbitMQ (user `RABBITMQ_USER`, default `mdms`) |
| `Jwt__SigningKey` | The API's token key (how to generate one is in `.env.example`) |
| `Seed__DevPassword` | The password every demo account gets when the database is first filled |

`ConnectionStrings__Mdms` is ignored here. By default the API and Worker use the `db` container: on start the API migrates it, seeds the demo data (only when it is empty) and reprices the seeded bills, so a fresh `docker compose up` works with no extra steps. Each step does nothing when there is nothing to do.

**Your own data in Docker (optional):** set `DOCKER_DB_CONNECTION` in `.env` to the shared database's `postgres://` URL, in single quotes. The API and Worker then use that database instead, and Docker **never** migrates, seeds or reprices it (the log says `External database ... skipped`): it behaves like `dotnet run` without arguments. Leave it empty for the demo database. Do not run the API with `dotnet run` at the same time: both use port 5184.

**2. Start**

```powershell
docker compose up --build
```

The first start takes a few minutes. The API container applies the migrations, fills an empty database with the demo data (only if `Seed__DevPassword` is set), recalculates the seeded bills, then starts. Wait for `Now listening on: http://[::]:8080` in the `api` output.

| Open | Address |
|---|---|
| C# web app | http://localhost:5210 (log in with a [demo account](#demo-accounts) and your `Seed__DevPassword`) |
| API reference (Scalar) | http://localhost:5184/scalar |
| RabbitMQ management | http://localhost:15672 (`RABBITMQ_USER` / `RABBITMQ_PASSWORD`) |

To keep your terminal free, use `docker compose up --build -d` and follow one service with `docker compose logs -f api`.

**3. Stop**

```powershell
docker compose down        # stops and removes the containers; the data stays
docker compose down -v     # also deletes the database and RabbitMQ data (next start seeds again)
```

**Check:** `docker compose ps` lists `db`, `rabbitmq`, `api`, `worker` and `web` as running (`db` and `rabbitmq` also as healthy).

**End-to-end check (bulk meter commands):** log in to the C# app as the Enterprise or a Zone admin, open **Meter Commands**, select a few meters, send **Ping** or **Request latest reading**, then open the request and press Refresh. The commands go Queued → Succeeded/Failed. The queue `mdms.meter-commands` on the RabbitMQ page shows the messages arriving and being consumed, and `docker compose logs worker` shows each command processed.

**Live meter readings (optional simulator):** the [smart meter simulator](#smart-meter-simulator) runs as a sixth container only when you ask for it:

```powershell
docker compose --profile simulator up --build -d
```

Or put `COMPOSE_PROFILES=simulator` in `.env`, and `docker compose up -d` starts it every time. It needs `Simulator__ApiKey` in `.env` (any long random value; Docker gives the same key to the API). Every 10 seconds it sends one everyday-usage (`normal` scenario) reading for every active meter (about 100) to the database the API uses, so dashboards and the live "Today's Cumulative Consumption" charts update; meters added or deactivated are picked up within a minute. Slower or other readings: set `Simulator__IntervalSeconds` (10–30) or `Simulator__Scenario` in `.env`. Follow it with `docker compose logs -f simulator`: each cycle prints `Accepted ...`. Stop only the simulator with `docker compose stop simulator`. Run it on one laptop at a time. Before the API has started, it may fail and restart a few times; that is expected. If you rebuild or recreate only the API, run `docker compose up -d` again so the simulator reconnects (it shares the API container's network, because it sends its key over plain HTTP only to `localhost`).

**Live "Today's Cumulative Consumption" charts (C# app).** Meter details, the customer dashboard and Meter Data page, the zone dashboard, the enterprise dashboard (total plus a zone-wise comparison) and the enterprise zone details page show how many kWh were used since midnight India time, in 5-minute windows. The numbers are the sum of each reading's `consumption_kwh` (never the lifetime register), read by the API from the database; the page asks again every 10 seconds and updates the same chart. A dashed part of a line means no readings in those windows. API: `GET /api/v1/dashboards/consumption/today` (the caller's own scope), `/api/v1/dashboards/consumption/today/by-zone` (enterprise), `/api/v1/dashboards/zone/{zoneId}/consumption/today` and `/api/v1/meters/{meterId}/consumption/today`; a customer or zone admin gets 404 for meters or zones outside their own.

**A port is already in use?** Stop the app that uses it (for example a `dotnet run` of the API or the C# app), or pick other host ports in `.env`: `WEB_PORT`, `API_PORT`, `DB_PORT`, `RABBITMQ_PORT`, `RABBITMQ_UI_PORT`.

**Only the database and RabbitMQ** (when you run the API and the frontends with `dotnet run` / `npm run dev`): `docker compose up -d db rabbitmq`.

## Tariff and billing commands

The default tariff lives in the API's `Tariff` configuration and is applied by `BillCalculator`.

| Component | Default |
|---|---:|
| First 100 kWh | ₹3.50/kWh |
| Next 100 kWh | ₹4.80/kWh |
| Above 200 kWh | ₹6.00/kWh |
| Monthly fixed charge | ₹50 |
| Tax on energy and fixed charges | 5% |
| Due date | 12th of the following month |
| Late fee | ₹25 |

The 256 kWh worked example is ₹1,276.80 before the late fee. On an approved test database, `dotnet run --project backend/Mdms.Api -- --generate-bills 2026-11` generates bills for a finished month. `--process-due-bills` runs the due processing job once, and `--reprice-seeded-bills` recalculates seeded bills. These commands and `--seed` write database records. Use `--retention-cleanup --dry-run` to preview retention counts during a shared demo.

---

## Email (Ethereal or real SMTP)

The API sends two emails: the "set your password" email for new customers and zone admins (also after a CSV import), and the password-reset link (valid 30 minutes, works once). The connection is always encrypted (STARTTLS on 587, or TLS on 465). More detail: [backend/Mdms.Messaging/README.md](backend/Mdms.Messaging/README.md).

| Setting | Development (Ethereal) | Real SMTP |
|---|---|---|
| `Email:Host` | `smtp.ethereal.email` (already in `appsettings.Development.json`) | your provider's SMTP host |
| `Email:Port` / `Email:UseSslOnConnect` | `587` / `false` | `587` / `false` (STARTTLS) or `465` / `true` (TLS) |
| `Email__Username`, `Email__Password` | from your Ethereal account, in `.env` | your SMTP login, in `.env` or user-secrets |
| `Email:FromAddress`, `Email:FromName` | `no-reply@mdms.local`, `MDMS` | an address your provider lets you send from |
| `Email__AppBaseUrl` | `http://localhost:5173` (React) | the public address of the default frontend |
| `Email:AppBaseUrls:csharp` | `http://localhost:5210` (already in `appsettings.Development.json`) | the public address of the C# app, so its "Forgot password" links open it |

**Ethereal** is a fake SMTP service: emails are caught and never reach real people. Create an account at https://ethereal.email, put its username and password in `.env`, and read the sent mail under **Messages** on the Ethereal site.

Without `Email__Password` the API still starts; only forgot/reset password answers `503`.

---

## Demo accounts

Every seeded user has the seed password you set in step 4. On the shared database, use the seed password from the team's password manager.

| Role | Email | Zone | Lands on |
|---|---|---|---|
| End-user | `aatmaja.ahuja10@example.com` | Mangalore | `/user/dashboard` |
| Zone admin | `chatur.acharya2@example.com` | Mangalore (zone 1) | `/zone/dashboard` |
| Enterprise | `divya.kapoor1@example.com` | all | `/enterprise/dashboard` |

Other zone admins: users 3–7 (zones 2–6). The seed also has deactivated users (for example `acaryatanaya.acharya51@example.com`), who cannot log in.

**How access works:** user endpoints need a valid JWT, with public exceptions for login and password reset. The API takes the user, role and zone **from the token, never from the URL or body**. A zone admin only sees their own zone, and a customer only their own meters, bills and notifications. Asking for someone else's record answers `404`, as if it did not exist. The C# app keeps the token in an encrypted HttpOnly cookie, so browser scripts never see it. Reading ingestion uses a dedicated simulator key.

---

## Security checks

`scripts/security-check.ps1` runs 35 checks against the API and prints PASS/FAIL for each:

- a missing, malformed, tampered, unsigned (`alg=none`) or expired token gets `401`;
- the wrong role gets `403`;
- a zone admin using another zone's meter, user, zone, settings or consumption gets `404`;
- a customer opening another customer's bill, meter, readings, profile or dashboard gets `404`;
- a deactivated user cannot log in (`401`).

It changes no data: every write it tries must be refused. It only accepts an API on `localhost`.

**Run it against a throwaway database, never the shared one.** In a separate PowerShell window, so the variables don't stay in your normal terminal:

```powershell
# 1. A throwaway PostgreSQL on port 5433 (separate from your normal database)
docker run -d --name mdms-sectest -e POSTGRES_USER=mdms_test -e POSTGRES_PASSWORD=<pick one> -e POSTGRES_DB=mdms_sectest -p 127.0.0.1:5433:5432 postgres:18

# 2. Point this window at it (a real env var wins over .env), migrate and seed
$env:ConnectionStrings__Mdms = "Host=localhost;Port=5433;Database=mdms_sectest;Username=mdms_test;Password=<the same>"
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:Seed__DevPassword = "<a test password>"
dotnet ef database update --project backend/Mdms.Data
dotnet run --project backend/Mdms.Api --no-launch-profile -- --seed     # check the log says: Database: localhost/mdms_sectest

# 3. Start that API on port 5299
$env:ASPNETCORE_URLS = "http://localhost:5299"
dotnet run --project backend/Mdms.Api --no-launch-profile

# 4. In another window
./scripts/security-check.ps1 -Password "<the test password>"     # ends with: 35 checks, 0 failed

# 5. Afterwards
docker rm -f mdms-sectest
```

The expired-token check signs a token with your local `Jwt__SigningKey` (read from `.env`), so the token is genuine and only its expiry is wrong.

The same checks by hand with `curl.exe`:

```powershell
curl.exe -s -o NUL -w "%{http_code}\n" http://localhost:5299/api/v1/me                                    # 401 (no token)
curl.exe -s -o NUL -w "%{http_code}\n" -H "Authorization: Bearer abc.def" http://localhost:5299/api/v1/me # 401 (malformed)
$t = (Invoke-RestMethod http://localhost:5299/api/v1/auth/login -Method Post -ContentType application/json `
      -Body '{"email":"aatmaja.ahuja10@example.com","password":"<test password>"}').token
curl.exe -s -o NUL -w "%{http_code}\n" -H "Authorization: Bearer $t" http://localhost:5299/api/v1/audit-logs   # 403 (customer)
curl.exe -s -o NUL -w "%{http_code}\n" -H "Authorization: Bearer $t" http://localhost:5299/api/v1/bills/24     # 404 (another customer's bill)
```

---

## Simulator reading ingestion

Set `Simulator__ApiKey` for the API through a deployment secret, .NET user secrets (`Simulator:ApiKey`), or the git-ignored root `.env`. Use a randomly generated key with at least 32 bytes of entropy. Give the same key to the simulator through its private configuration and send it in `X-Simulator-Api-Key`. Use HTTPS outside localhost and keep the key out of frontend settings and request logs. Missing server configuration, a missing or invalid header, and JWT-only requests receive `401`.

Send `POST /api/v1/readings/ingest` with `Content-Type: application/json`.

```json
{
  "readings": [
    { "meterId": 101, "readAt": "2026-12-07T09:00:00Z", "registerKwh": 1250.010 }
  ]
}
```

- Submit 1–500 readings per batch with a body up to 128 KiB. An invalid envelope, malformed JSON or wrong JSON field types receive `400`. An oversized body receives `413`. A processed batch returns `200` with an outcome for each item, including individual rejections for missing or invalid reading values.
- Use a positive integer backend meter ID. Valid readings for unknown, pending or deactivated meters are `Skipped`. Use an ISO 8601 timestamp with `Z` or a numeric offset and microsecond precision. The API stores UTC and allows up to five minutes of clock skew into the future.
- Use a JSON number between `0` and `999999999.999` kWh with up to three significant fractional decimal places. The API stores `SmartMeter` readings and calculates interval consumption from the preceding accepted register. The first reading establishes a baseline with zero consumption for billing. Decreasing registers and differences above `9999999.999` kWh are `Rejected`.
- Within a meter, candidates are evaluated chronologically, with request order breaking ties. An existing timestamp and matching register are `Skipped` as a duplicate. A different register at the same timestamp is `Rejected` as a conflict. Older timestamps without a matching stored timestamp are `Rejected`. Valid readings commit in one transaction. Each response entry includes the zero-based request `index` and the UTC `readAt` when it could be parsed.

```json
{
  "received": 1,
  "accepted": 1,
  "skipped": 0,
  "rejected": 0,
  "results": [
    { "index": 0, "meterId": 101, "readAt": "2026-12-07T09:00:00+00:00", "status": "Accepted", "reason": null }
  ]
}
```

### Manual verification

Use an explicitly approved **active test meter with no readings** in a disposable local database or isolated test environment with the existing schema. Verify the API startup log shows that database before sending any valid requests. Make `Simulator__ApiKey` available to both the API and the testing shell through private configuration.

```powershell
$uri = 'https://localhost:7248/api/v1/readings/ingest'
$meterId = [int](Read-Host 'Approved test meter ID')
$now = [DateTime]::UtcNow
$body = @{
    readings = @(
        @{ meterId = $meterId; readAt = $now.ToString('yyyy-MM-ddTHH:mm:ssZ'); registerKwh = 1251.343 },
        @{ meterId = $meterId; readAt = $now.AddMinutes(-1).ToString('yyyy-MM-ddTHH:mm:ssZ'); registerKwh = 1250.010 }
    )
} | ConvertTo-Json -Depth 4
$headers = @{ 'X-Simulator-Api-Key' = $env:Simulator__ApiKey }

try {
    Invoke-RestMethod -Uri $uri -Method Post -ContentType 'application/json' -Body $body
    throw 'Expected HTTP 401 without a simulator key.'
} catch {
    if ([int]$_.Exception.Response.StatusCode -ne 401) { throw }
}
Invoke-RestMethod -Uri $uri -Method Post -ContentType 'application/json' -Headers $headers -Body $body # 2 accepted
Invoke-RestMethod -Uri $uri -Method Post -ContentType 'application/json' -Headers $headers -Body $body # 2 duplicates skipped
```

Read the two stored rows in the isolated database to verify consumption of `0.000` and `1.333` kWh in timestamp order. Change a register at the same timestamp to verify a conflict. To verify concurrency, submit the same fresh reading simultaneously twice and check for one acceptance, one duplicate, and one stored row. For two distinct concurrent timestamps, either both commit in chronological order with the correct consumption or the older input is rejected after the newer one commits.

Future reading writers should use the same meter-row locking protocol. Once a batch commits, ingestion can signal the high-consumption worker with the accepted meter IDs and reading dates.

---

## Smart meter simulator

`tools/Mdms.Simulator` is a .NET 10 console application for generating cumulative readings. It uses the simulator key to discover active meters and their latest persisted registers through `GET /api/v1/readings/simulator/meters`. It submits batches through the ingestion endpoint above. Discovery can use repeated `meterId` and `meterNumber` filters (up to 25 combined) or walk pages using `afterMeterId`, `limit` (1–200), and the returned `nextAfterMeterId`. The API returns the meter ID, meter number, tariff, latest UTC timestamp, and latest register.

### Run against an approved test environment

Start the MDMS API on an isolated database with approved active test meters. Confirm the database in the API startup log. Use the API's final URL with HTTPS outside localhost. The client rejects redirects and requires a trusted certificate for HTTPS.

The simulator reads process environment variables. The API can read the git-ignored root `.env` through its existing loader. Supply the same `Simulator__ApiKey` to the simulator through private configuration, such as this PowerShell prompt.

```powershell
$env:Simulator__ApiKey = [Net.NetworkCredential]::new('', (Read-Host 'Simulator API key' -AsSecureString)).Password
$testApi = 'https://localhost:7248'
$testMeterId = [int](Read-Host 'Approved active test meter ID')

dotnet run --project tools/Mdms.Simulator -- --api-url $testApi --meter-ids $testMeterId --interval-seconds 10 --cycles 2 --dry-run
dotnet run --project tools/Mdms.Simulator -- --api-url $testApi --meter-ids $testMeterId --interval-seconds 10 --cycles 2 --live
```

Dry-run is the default. It bootstraps and advances an in-memory preview while issuing only GET requests. Use the live command only for the approved meter and isolated database. The console prints the target API, mode, selection count, generated readings, authoritative batch outcomes, and final totals. Press Ctrl+C to cancel waits and in-flight HTTP and print the summary.

### Options

Command-line values take precedence over environment values. Meter lists are comma-separated. Explicit selection supports IDs, numbers, or both. All-meter mode uses paginated active-meter discovery and refreshes its inventory every minute. A dry-run can preview a truncated inventory. An all-meter live run stops before submitting against an inventory larger than the configured meter cap.

| CLI option | Environment variable | Default or range |
|---|---|---|
| `--api-url` | `Simulator__ApiBaseUrl` | `http://localhost:5184` |
| | `Simulator__ApiKey` | Required in both modes |
| `--interval-seconds` | `Simulator__IntervalSeconds` | 20, range 10–30 |
| `--meter-ids` | `Simulator__MeterIds` | Comma-separated positive IDs |
| `--meter-numbers` | `Simulator__MeterNumbers` | Comma-separated meter numbers |
| `--all-meters` | `Simulator__AllMeters` | `false` |
| `--max-meters` | `Simulator__MaxMeters` | 25, range 1–5000 |
| `--spike-probability` | `Simulator__SpikeProbability` | 0.02, range 0–1 |
| `--gap-probability` | `Simulator__GapProbability` | 0.01, range 0–1 |
| `--gap-seconds` | `Simulator__GapDurationSeconds` | 60, range 10–3600 |
| `--low-probability` | `Simulator__LowConsumptionProbability` | 0.03, range 0–1 |
| `--scenario` | `Simulator__Scenario` | `random`, `normal`, `spike`, `low`, or `gap` |
| `--seed` | `Simulator__RandomSeed` | Optional integer |
| `--cycles` | `Simulator__MaxCycles` | Optional positive integer |
| `--timeout-seconds` | `Simulator__RequestTimeoutSeconds` | 15 per HTTP attempt, range 1–120 |
| `--dry-run` or `--live` | | Dry-run |

### Load and communication scenarios

- The first reading of a new meter establishes a zero-consumption baseline. Existing meters start at their persisted register and accrue energy from the start of the simulation. A future latest timestamp pauses generation until the UTC clock passes it.
- The load profile uses India time. It models low overnight use, a morning peak, moderate daytime use, and an evening peak with small random variation and different baseline loads for the existing tariffs. The simulator integrates `power in kW × elapsed seconds ÷ 3600` internally and rounds only the transmitted register to three decimals.
- Add `--scenario spike --seed 42` to force one 3–5× load spike in the first energy interval per selected meter. A new meter's baseline precedes this. Use `--scenario low --seed 42` to run at 5% of normal load. `--scenario normal` disables random spikes, low-load intervals, and gaps.
- Use `--scenario gap --gap-seconds 20 --interval-seconds 10 --cycles 5` to demonstrate one temporary communication gap. The register continues to accumulate energy during the gap. The next transmitted reading includes that energy in the cumulative register.
- Normal transmission samples each selected meter every configured interval. Slow cycles wait a full interval before the next cycle. Spikes and low load affect energy while gaps suppress transmission. There is no high-frequency mode.

### Retries and limits

The simulator submits at most 500 readings in a request and verifies each response by batch index, meter ID, and timestamp. Matching duplicates confirm a previous write. For other skips or rejections, the simulator reloads the affected meters in bounded requests. It resumes an eligible meter from a newer persisted reading and pauses a meter whose eligibility or register cannot be recovered.

Transient network failures, throttling, and invalid response bodies get up to three attempts with backoff. Retries send the same serialized batch. Long `Retry-After` values, authorization failures, or an unconfirmed batch stop the run. Restart to reconcile from persisted registers. Run one simulator per meter. All-meter refresh keeps the working register for matching meters, picks up new or reactivated meters, and removes meters no longer returned as Active. A skipped inactive or deleted meter is removed from the current live inventory. Explicit selections are discovered at startup. Each cycle reports generated, submitted, accepted, skipped, and rejected counts.

For continuous operation, omit `--cycles` and stop with Ctrl+C in the simulator terminal. Preview the inventory with `--all-meters --max-meters 200 --interval-seconds 30 --scenario normal --cycles 1 --dry-run`. Both bounded and continuous live runs require explicit `--live` and approval for the simulated population and write window. The backend queues accepted meter days after commit when evaluation is enabled. An MVC **Last synced** value confirms a poll completed. Verify transmission separately by comparing the active inventory with each meter's latest persisted `SmartMeter` timestamp.

---

## High daily consumption alerts

The evaluator opens a `Critical` high-consumption alert when an active meter's stored daily `ConsumptionKwh` sum exceeds the threshold from its current zone settings. A total equal to the threshold does not trigger an alert. The query groups requested meter days and uses the existing meter/timestamp index with UTC bounds for `[IST midnight, next IST midnight)`. Invalid or missing high thresholds are skipped and logged. During a communication gap that crosses midnight, ingestion assigns the full interval delta to the resumed reading's timestamp, so it may appear in the following day's total.

After reading persistence commits, the API offers only accepted meter days to a coalesced queue with capacity for 1,024 distinct keys. One background worker evaluates batches through fresh database scopes. A full queue drops excess signals, and evaluator errors are logged separately from the ingestion response. Recovery begins when the worker is ready and revisits one bounded page of active meters per interval, using a rolling range of IST dates that includes today. After the last page, the cursor returns to the start. A missed signal is recoverable while the meter's day remains in that window and the scan reaches it. Long downtime, repeated failures, and days that age out before their page is visited can leave missed evaluations. Immediate signals can include accepted dates outside the recovery window.

Qualifying meters are locked in meter-ID order during alert insertion. The writer rechecks eligibility and the occurrence key after acquiring the locks. The partial unique index makes both `Open` and `Acknowledged` alerts block duplicates. Each new alert, durable occurrence and trace audit row commit together. An insert blocked by an unresolved alert leaves its occurrence eligible for a later retry. The writer returns only committed alert IDs.

`automatic_alert_occurrences` uses `(meter_id, alert_type, occurrence_key)` as its primary key. Daily rules use the evaluated IST date and inactivity uses the relevant reading or activation episode. Occurrences survive alert resolution, alert deletion and audit retention. They are removed with their meter when that meter can be deleted. Keep them outside A5 cleanup. Any future occurrence retention must cover the supported replay periods and the entire lifetime of a still-current inactivity episode. The migration copies existing structured success audit rows while they are retained. Occurrences with no surviving structured evidence cannot be reconstructed from alert text or creation time.

| Environment variable | Default | Purpose |
|---|---|---|
| `AlertEvaluation__Enabled` | `false` | Enables the evaluator and recovery worker after an API restart |
| `AlertEvaluation__RecoveryIntervalSeconds` | `60` | Seconds between recovery pages, range 10–3,600 |
| `AlertEvaluation__RecoveryLookbackDays` | `2` | IST days in the rolling recovery window, including today, range 1–7 |
| `AlertEvaluation__BatchSize` | `100` | Maximum meter/day keys per evaluation, range 1–500 |

The reading-based rules wait for `20261208044804_MakeAlertOccurrencesDurable`. Apply the Phase 3 schema before deploying this API since the meter model maps `activated_at`. Only Alex applies migrations to the shared database. Keep evaluation off during migration and before team approval. Review existing unresolved duplicates before the initial unique index and run the occurrence migration before A5 can remove its backfill evidence.

### Verify in an isolated environment

1. Use an approved isolated database that already has the D2.2 migration and an active test meter. Confirm the database in the API startup log and read the meter's zone threshold and latest register.
2. Set `$env:AlertEvaluation__Enabled = 'true'` in the isolated API's shell and start the API. Through the simulator-authenticated ingestion endpoint, submit strictly increasing UTC timestamps on one IST day and cumulative registers that bring the day's total below, equal to, and then above the configured threshold. Establish a baseline first if the meter has no readings. Use the persisted register and the day's existing total when choosing the test increments.
3. Use the authorized alerts GET to verify that only the above-threshold total creates a `Critical`, `Open` alert. Submit another accepted reading on that day and verify that the unresolved alert count for that meter and type stays at one.
4. To check recovery, commit a qualifying reading for a separate approved meter with evaluation disabled, then restart the isolated API with evaluation enabled. Verify that the recovery scan creates the alert when it reaches that meter. Run resolved-day replay and concurrent insert checks with isolated PostgreSQL fixtures.

---

## Scheduled low-consumption and inactivity alerts

The existing alert worker runs one bounded page of active meters per interval. It uses a single UTC clock value per sweep and fresh database scopes for each rule batch. Pages advance by meter ID and return to the start after the last page. Failed evaluations can retry on a later pass. Low consumption revisits the latest completed IST days that have passed the grace period, using `AlertEvaluation__RecoveryLookbackDays` for the number of days. Outages or slow sweeps can leave missed days outside that window. Inactivity checks the current episode each time the scan reaches the meter.

### Low consumption

An active meter qualifies for an `Info`, `Open` alert when its stored `ConsumptionKwh` sum is strictly below its zone's low-consumption threshold. The sum uses the half-open interval from IST midnight to the next IST midnight, converted to UTC. The current day and a day in the completion grace period are ineligible. A meter with a known activation after the start of the day is also ineligible.

The proposed coverage policy requires at least two readings inside the day, a predecessor before the start, and a successor at or after the end that is already available at evaluation time. Each interval spanning midnight must fit the boundary tolerance. Each adjacent interval inside the day must fit the maximum gap. Missing days, standalone baselines, legacy once-daily readings, and gaps that exceed these limits are skipped. The successor provides coverage evidence. Its energy contribution belongs to the following day under the existing reading timestamp convention.

| Environment variable | Default | Purpose |
|---|---|---|
| `AlertEvaluation__LowConsumptionGraceMinutes` | `10` | Wait following IST midnight, range 0–1,440 minutes |
| `AlertEvaluation__LowConsumptionBoundaryGapSeconds` | `60` | Maximum interval spanning either midnight, range 1–3,600 seconds |
| `AlertEvaluation__LowConsumptionMaxGapSeconds` | `120` | Maximum adjacent in-day interval, range 1–21,600 seconds |

The boundary limit must be at or below the in-day limit. Review these defaults with the team before enabling the rule in a shared environment. The limits describe acceptable evidence for the daily total, since the system has no configured reporting cadence per meter.

### Inactivity and activation tracking

An active meter qualifies for a `Warning`, `Open` alert when the elapsed time reaches its zone's inactivity threshold in hours. The reference is the later of the latest persisted reading and activation, or whichever is available. A new active meter receives the full threshold from activation.

The application records a UTC activation instant on active creation, import, seed, activation and reactivation. Repeating Active or editing an active meter preserves the timestamp. The scheduled rules wait for `20261208044947_MoveMeterActivationToApplication`. This migration retires the trigger installed by `20261207144839_AddMeterActivationTracking` and backfills only legacy active meters that have no activation timestamp and no readings. Its timestamp represents the start of monitoring at migration time. Those never-read meters receive a full grace period. Legacy meters that have readings keep their reading-based inactivity clock, so stale meters can still qualify immediately. Existing activation timestamps and pending and deactivated meters are left intact. Drain old API instances or pause meter writes while retiring the trigger.

Low-consumption occurrence keys identify a meter and its IST day. Inactivity keys identify a meter and its latest reading ID or activation instant, depending on the reference used. A new reading or activation can establish a different episode. Both rules use the same durable occurrence table and leave existing alert statuses intact.

### Verify scheduled rules in isolation

Keep `AlertEvaluation__Enabled=false` by default. Use an approved isolated database where both forward migrations and their prerequisites have already been applied. Confirm the target database before enabling the worker in that environment.

Use approved test fixtures with the actual zone thresholds. For low consumption, cover both IST midnights at the configured cadence and compare a completed zero-use day, a day equal to threshold, and a day with a midnight gap. For inactivity, compare an active meter just below its configured threshold with one exactly at it, a reactivated meter with older readings, and a never-read legacy meter whose monitoring timestamp was backfilled. Inspect alerts using the authorized GET API. Isolated PostgreSQL fixtures are still needed for application activation updates, concurrent uniqueness, replay after audit cleanup, and a later episode. The initial live Inactivity result and pending Low Consumption case are recorded under [D2.7 verification](#automatic-alert-verification-d27).

---

## Abnormal reading frequency alerts

A persisted reading counts as an abnormal-frequency event when its timestamp is later than the previous distinct timestamp for the same meter and the gap is strictly below the configured minimum minus the timing tolerance. With a 10-second minimum and a 1-second tolerance, an interval of exactly 9 seconds is normal. A first reading without a predecessor contributes no event. Duplicate submissions, rejected readings, and request retries contribute no extra events. Batching, register changes, and long communication gaps do not create abnormal-frequency events by themselves.

The worker counts events for active meters on each IST calendar day using the UTC range from IST midnight inclusive to the next midnight exclusive. The last reading before midnight supplies the first in-day reading's predecessor. The later reading owns the event. A `Warning`, `Open` alert is eligible only when the count strictly exceeds the meter's current zone setting `AbnormalReadingsPerDay`. Missing or invalid settings are skipped.

| Environment variable | Default | Purpose |
|---|---|---|
| `AlertEvaluation__Enabled` | `false` | Global switch for the existing worker |
| `AlertEvaluation__AbnormalReadingEnabled` | `false` | Enables the proposed frequency rule when the global switch is also enabled |
| `AlertEvaluation__MinimumReadingIntervalSeconds` | `10` | Positive minimum nominal reporting interval |
| `AlertEvaluation__ReadingIntervalToleranceSeconds` | `1` | Non-negative tolerance strictly below the nominal minimum |

The rule reuses the post-commit queue and bounded recovery scan. It uses the same migration gate, unresolved-alert index, and durable daily occurrence protection as high consumption. A later qualifying date can create a new alert once the prior alert is resolved.

The team must approve the definition and cadence before enabling the rule in a shared environment. There is no per-meter cadence configuration. The rule uses the current zone and threshold even for recovered dates, and recovery only revisits dates inside the configured lookback. The regular simulator keeps its 10–30 second cadence.

### Verify abnormal frequency in isolation

1. Use an approved isolated PostgreSQL database that already has D2.2 and dedicated active test meters. Confirm the API's startup log shows that database. Enable both switches for the isolated API and use the default timing values. Read each meter's actual zone threshold and use `GET /api/v1/readings/simulator/meters?meterId=<id>` to obtain its latest timestamp and register.
2. Use the simulator-authenticated `POST /api/v1/readings/ingest` request format from the manual ingestion example. Use one IST day with no existing events, append UTC timestamps newer than the last stored reading, and use a valid non-decreasing cumulative register with at most three fractional digits. For a fresh meter, submit a baseline. For an existing meter, start at least 9 seconds after its latest timestamp. Use timestamps that have already passed. Submit one batch with successive gaps of 30, 20, 10, 9.5, and exactly 9 seconds. Verify all are accepted and no abnormal alert appears. Re-send the identical body and submit one same-timestamp conflict. Verify the retry is skipped as a duplicate, the conflict is rejected, and neither adds a row.
3. Append 5-second gaps to take the day's event count to one below, exactly at, and one above the actual zone threshold. With a threshold of one, the below-threshold case is the existing zero count. Wait for evaluation after each batch. Use the authorized alerts GET to check that only the final step opens one `Warning` alert and that its message identifies the IST date, event count, zone threshold, and effective minimum interval. On a separate fresh meter, use readings at `18:29:56Z` and `18:30:00Z` on the same UTC date. Follow them with as many short gaps as the zone threshold. Verify the 4-second gap makes the new IST day exceed the threshold by one. Use an `8.999999`-second gap among the follow-up readings to check stored microsecond precision.
4. With isolated test fixtures, exercise different zone thresholds, a missing setting, and pending and deactivated meters. Verify concurrent evaluation and both unresolved statuses produce at most one alert. After resolution, revisit the same day and a later qualifying day and check the occurrence audit rows. Test recovery by committing a qualifying set while the rule is disabled, then restart the isolated API with both switches enabled while the date is still in the recovery window.

---

## Automatic alert notifications (D2.6)

The alert worker uses Shefali's scoped `NotificationService` for in-app notifications, MailKit email and simulated SMS. The existing `NotifyAsync(userId, type, title, message, ct)` entry point remains available. Automatic alerts pass the zone's allowed channels and a recipient-specific destination. Email and SMS attempts use the existing `messages` table and can stand on their own when the inbox channel is disabled.

- The worker dispatches the IDs returned after `AutomaticAlertWriter` commits the alerts, durable occurrences and audit entries. Conflicting inserts, failed transactions and replayed occurrences supply no new IDs. A qualifying alert first created during recovery follows the same delivery path.
- The meter's active customer owner is eligible for all four rules. For Critical alerts, active Zone Admins in the meter's zone are also eligible. Ownership, role, account status and zone switches are rechecked before each delivery. Zones without settings or with every channel disabled have no deliveries.
- The zone's `NotifyInApp` controls the inbox. Email and SMS require both their zone switch and the recipient's preference resolved through `UserCommands.GetPreferencesAsync`. Enterprise email and SMS defaults apply when the user has no saved preferences. In-app has no per-user preference.
- Notifications include a rule-specific title, severity and the stored alert description. In-app links are computed from the signed-in user's role and work in React and MVC. Email links use the configured frontend base plus `/user/meter-data` for customers or `/zone/alerts` for Zone Admins. SMS is simulated in the message log.
- Delivery uses a separate database scope per recipient. SMTP has a 15-second attempt limit. A failure or an unconfirmed email is logged without retrying the send, and other recipients can proceed. The existing `Sent` flag records results for message attempts that were saved. A failed delivery cannot roll back a reading or alert.
- Delivery is best effort. A crash after alert commit can lose a notification, and SMTP can accept an email before its attempt is saved. The alert recovery scan suppresses existing occurrences and does not retry their notifications. Restart-safe delivery requires a durable handoff with an identity per `(alert ID, recipient user ID, channel)` and an agreed policy for uncertain provider outcomes. Coordinate that contract with Shefali and any schema change with Alex.

### Verify in isolation

1. Use an approved isolated PostgreSQL database with the reviewed migrations already installed and a fake SMTP transport or provider sandbox. Use test-only recipients. Enable evaluation only in that isolated API. Both repository switches remain off by default.
2. Trigger each rule for active test meters. Include an unrelated customer, an unrelated admin, an inactive owner, and a zone without an admin. Verify the exact recipients, rule titles and links. Disable each zone channel and user preference in turn. For email-only or simulated-SMS-only delivery, verify the message attempt has no linked inbox row.
3. Check that an insert conflict, resolved occurrence replay and failed alert transaction generate no delivery. Inject an SMTP failure and verify the committed readings and alerts remain visible, the attempt is recorded when persistence succeeds, and the worker processes subsequent recipients. Stop the worker during a send to check cancellation. Use isolated concurrency fixtures for the alert transaction checks.

---

## Automatic alert verification (D2.7)

The database-free suite runs with `dotnet test backend/Mdms.Tests/Mdms.Tests.csproj`. It exercises the production threshold and candidate logic for all four rules, IST day assignment, inactivity references and activation grace, and the Low Consumption predicate at its exact threshold, midnight coverage, in-day gap limits, and 10-minute grace cutoff. SQL-shape tests check that the Low Consumption query filters active meters and activation by day start, sums the half-open IST day, and uses the closing successor for coverage only. They also check that the Abnormal Reading query counts only positive gaps strictly below the configured effective interval. These checks cover query construction. PostgreSQL execution, locks, transactions, and persistence require database-backed verification.

The existing [HTTP examples](#simulator-reading-ingestion) and [SQL preflight](backend/Mdms.Data/README.md#preflight-for-addautomaticalertpersistence) provide integration procedures. The controlled shared Prisma run used authenticated HTTP ingestion, SQL readbacks of persisted records, and manual checks in the C# MVC app. D2.7 did not rerun the database-backed procedures.

| Shared Prisma on 8 December 2026 IST | Observed result |
|---|---|
| High Consumption, alert `#41` | Meter 127 reached 35.001 kWh against 35.00 kWh. The API created one Critical alert, its occurrence and audit entry, and in-app notifications for the active customer owner and Mangalore Zone Admin. Acknowledgement and resolution were verified in MVC. Later ingestion kept the total over threshold and produced no second High Consumption alert. The occurrence survived resolution. |
| Abnormal Reading, alert `#42` | Six accepted readings on meter 127 yielded five qualifying intervals against a threshold of four. The API created one Open Warning alert, its occurrence and audit entry, and an in-app notification for the customer owner. The MVC reading feed and filtered alert list showed the result. |
| Inactive Meter, alert `#43` | The approved startup sweep evaluated meters 1, 2, and 4. Only meter 4 qualified, at 331.47 hours against 72 hours. The API created one Open Warning alert, occurrence `4:reading:9142`, a creation audit entry, and an in-app notification for the customer owner. MVC showed the updated Mangalore count and filtered alert. |

The Warning alerts produced no Zone Admin notification, and unresolved Critical counts stayed unchanged when those alerts were created. SMTP was disabled. Email attempts were recorded as unsent, so external email delivery remains untested. SMS remains simulated.

**Live PostgreSQL Low Consumption alert generation is pending suitable completed-day data.** The read-only scan found no active meter with sufficient coverage on either completed IST day. A live test needs an approved fixture with readings across both midnights and throughout a completed day, plus the configured grace period. The default gap limits require at least 721 in-day samples and two outside samples. The team deferred synthetic ingestion on shared Prisma for this case.

Before a shared run, confirm the database target, approved meter and records, and the coordinated pause on other writers and workers. Use read-only checks to confirm the startup page and affected rules. Batch size controls paging, and the worker has no meter allowlist or Low Consumption-only switch. Keep external SMTP and the bill-due worker disabled during an alert run. Stop the test worker promptly and verify that both automatic evaluation switches are disabled.

---

## Alert acknowledgement (D3.1)

`POST /api/v1/alerts/{id}/acknowledge` accepts a bearer token for an Enterprise Admin or Zone Admin. Enterprise Admins can acknowledge alerts across zones. A Zone Admin can acknowledge alerts for meters in their assigned zone. An out-of-zone alert returns the same `404` as a missing alert. A customer gets `403`. A simulator key alone gets `401`.

Send an optional JSON note. Leading and trailing whitespace is removed. The trimmed note can have up to 500 characters. An empty body, `{}`, or a blank note acknowledges without a note.

```json
{
  "note": "Investigating the reported issue."
}
```

The endpoint changes `Open` to `Acknowledged` and returns `200` with the alert ID, status and lifecycle metadata. A repeated request returns the saved acknowledgement and leaves its actor, timestamp and note intact. A resolved alert returns `409`. The conditional update and its audit entry commit together. An acknowledged alert remains unresolved and still contributes to unresolved critical counts.

For validation in Swagger-compatible tools, open the development API's OpenAPI document at `/openapi/v1.json` or use its Scalar UI at `/scalar`. Use an approved isolated PostgreSQL database that already has `20261207141112_AddAutomaticAlertPersistence` and `20261208044804_MakeAlertOccurrencesDurable`. Sign in through `POST /api/v1/auth/login`, then set `Authorization: Bearer <access-token>` on a request to acknowledge a disposable Open alert. Repeat with a different note and verify the original metadata and a single `Acknowledge alert` audit entry. Check two simultaneous requests, an out-of-zone alert, a resolved alert, and a 501-character note. Keep automatic evaluation off for these checks.

---

## Alert resolution (D3.2)

`POST /api/v1/alerts/{id}/resolve` uses the same bearer authorization and zone scoping as acknowledgement. Enterprise Admins can resolve alerts across zones. Zone Admins can resolve alerts in their assigned zone. Missing and out-of-zone alerts both return `404`. Customers get `403` and simulator-only requests get `401`.

Resolution requires a JSON `note` with 1–500 characters after trimming surrounding whitespace. In the development API's Scalar UI at `/scalar`, or a client using `/openapi/v1.json`, authorize with an administrator's bearer token and send:

```json
{
  "note": "Investigated the issue and restored normal operation."
}
```

Both Open and Acknowledged alerts can transition to Resolved. The endpoint returns `200` with the same lifecycle fields as acknowledgement. `ResolvedAt` and `StatusChangedAt` are set to the same UTC instant. A repeated request requires a valid note and returns the original resolution. The update and a single `Resolve alert` audit entry, including the actual previous state, commit together. Earlier acknowledgement audit entries remain available.

Resolved alerts leave unresolved dashboard counts, including the critical count, and release the unresolved meter/type key. The durable occurrence record still prevents replay of the same historical occurrence. A distinct qualifying occurrence can open a new alert.

Use an approved isolated PostgreSQL database with the acknowledgement migrations above already installed. Keep automatic evaluation off by default. Test resolution of an Open and an Acknowledged alert, repeat with a different note, and check that two simultaneous requests create one resolution audit row. In a separate fixture, race acknowledgement with resolution and verify the final state stays Resolved. Check out-of-zone access, note validation, unresolved counts, and preservation of the automatic occurrence record.

---

## MVC alert management (D3.3)

Enterprise Admins use `/enterprise/alerts`. Zone Admins use `/zone/alerts` for their assigned zone. Both lists filter on the API by status, severity, alert type, and meter or type search. Enterprise Admins can also filter by zone. Sorting, pagination, and the selected filters stay in the URL. Reset filters returns to the default list.

Use **Acknowledge** on an Open alert or **Resolve** on an Open or Acknowledged alert. The confirmation form shows the alert type, severity and meter. Acknowledgement accepts an optional note of up to 500 characters after trimming. Resolution requires a note of 1–500 characters after trimming. MVC validates the form and antiforgery token before forwarding the request with the signed-in user's API token. It reloads the filtered list after the API confirms the change or reports a stale alert. If a change removes the last item on a page, the list returns to the last available page.

The alert list shows the meter, message, status and severity. Administrators can expand **Status details** to see saved lifecycle information when present. Customers see the status of their own meter alerts at `/user/alerts`, alongside their existing notifications. The meter link opens the existing meter details or meter data page. Customers cannot submit lifecycle actions or see the staff-only note and administrator fields.

For manual verification, point the MVC app's `ApiSettings__BaseUrl` at an API using an approved isolated PostgreSQL database with the Phase 3 migrations and their earlier prerequisites already installed. The Phase 3 migrations, in dependency order, are:

1. `20261207141112_AddAutomaticAlertPersistence`
2. `20261207144839_AddMeterActivationTracking`
3. `20261208044804_MakeAlertOccurrencesDurable`
4. `20261208044947_MoveMeterActivationToApplication`

Start MVC with `dotnet run --project web-csharp/Mdms.Web/Mdms.Web.csproj` and open `http://localhost:5210/login`. Keep automatic evaluation disabled.

1. Sign in as each administrator in turn. Open the role's alert list, combine status, severity and type filters, and page through results. For Enterprise, select a zone. Verify the meter link and Reset filters.
2. Open an Open alert's **Acknowledge** dialog and confirm without a note. Check the new status and that Resolve remains available. Try Resolve with a blank note or one longer than 500 characters, then submit a valid note and expand Status details. Check that the filters remain selected and a resolved alert drops out of an Open or Acknowledged list.
3. Open the same alert in two sessions and resolve it in one. Confirm the other session refreshes to the current state. With the browser network throttled, confirm repeated clicks during the update send one request.
4. Sign in as a customer and verify that an alert's status is visible and its meter link opens the correct meter. Follow an existing alert notification link. Check that actions and staff notes are absent. Repeat at a narrow viewport and verify the table, filters and dialog are usable.

The API and MVC changes are additive. The shared Prisma run verified the MVC alert list, acknowledgement, and resolution for alert `#41`. React continues to use its existing pages.

---

## Dashboard and map alert counts (D3.4)

An unresolved critical alert is **Critical** and **Open** or **Acknowledged**. Acknowledgement keeps the count the same. Resolution removes the alert from the count. Dashboards read the persisted status on load or browser refresh. The existing map refresh buttons reload the map snapshot.

On `/enterprise/dashboard`, the total and per-zone counts link to Enterprise Alerts with Critical severity and Unresolved status selected. The existing zone map shows each mapped zone's count and the same filtered link. Only active zones with valid coordinates appear on the map. All zones appear in the dashboard table, including those with zero alerts.

On `/zone/dashboard`, the total counts alerts and the affected-meter figure counts distinct meters. The existing meter map shows Open and Acknowledged counts in the popup. Each meter's alert link filters by its exact ID. The unmapped-meter list shows the same alert counts and links for meters without valid installation coordinates.

For manual verification, use an approved isolated API and database with the four Phase 3 migrations listed under D3.3 already installed. Keep automatic evaluation disabled.

1. Use zones with and without alerts. Give one meter multiple Critical alerts in the two unresolved statuses, plus some Resolved, Warning, and Info alerts. Include a meter without coordinates and one with zero unresolved critical alerts.
2. As Enterprise Admin and as Zone Admin, compare the cards, table or unmapped list, and map popups with the filtered alert pages. Check that the Zone Admin sees only their assigned zone and that consumption and meter details still load.
3. Acknowledge and then resolve a disposable Critical alert through the alert page. Refresh each dashboard or map after each action and check that the count drops only after resolution. The affected-meter count drops when that meter's last unresolved critical alert is resolved.

Run the MVC map popup fixtures with `node --test web-csharp/scripts/dashboard-map.test.mjs` from the repository root. Shared PostgreSQL verification depends on the team migration rollout.

---

## Incremental latest meter readings (D4.1)

`GET /api/v1/meters/{meterId}/readings/latest` accepts an optional `cursor` and a `limit` from 1 to 500. The default is 100. Use a user's bearer token. Enterprise Admins can read any meter, Zone Admins can read meters in their assigned zone, and customers can read their own meters. An unknown or out-of-scope meter returns `404`. A simulator key alone cannot read this endpoint.

```http
GET /api/v1/meters/126/readings/latest?limit=100
GET /api/v1/meters/126/readings/latest?limit=100&cursor=2026-12-08T05%3A30%3A00.123456%2B00%3A00
```

The initial request returns the newest bounded batch, in chronological order. It starts the stream at that batch's newest timestamp. Earlier history is available through the existing date-range API. When a cursor is supplied, the API returns the oldest eligible readings strictly after it, still in chronological order. If `hasMore` is true, process the batch and immediately request the next page using `nextCursor`.

```json
{
  "meterId": 126,
  "readings": [
    {
      "readingId": 12345,
      "readAt": "2026-12-08T05:30:00.123457+00:00",
      "registerKwh": 45.125,
      "consumptionKwh": 0.025
    }
  ],
  "nextCursor": "2026-12-08T05:30:00.123457+00:00",
  "hasMore": false,
  "serverTime": "2026-12-08T05:30:05+00:00"
}
```

The cursor is scoped to one meter. It accepts an ISO 8601 timestamp with an explicit offset (`Z` or `±HH:MM`) and up to six fractional digits. The API normalizes it to UTC. Keep the returned cursor as a string so JavaScript date conversion does not discard the stored microseconds. Advance it only after processing the batch. An empty incremental response carries forward the same instant. A meter with no readings returns an empty initial batch and a null cursor. Invalid cursors and limits return `400`.

The query reads at most `limit + 1` indexed rows from the existing unique `(meter_id, read_at)` index. D1 inserts in timestamp order for each meter. A backdated row inserted outside D1 can fall behind an existing cursor. `registerKwh` is cumulative and `consumptionKwh` is the persisted interval usage. The existing meter-hourly endpoint emits one row per reading, so multiple rows can share the same IST hour. MVC sums interval consumption into hour buckets.

Run the isolated HTTP and SQL-interception fixture with `dotnet run --file backend/scripts/latest-readings-smoke.cs`. It uses fixture data and does not connect to PostgreSQL. For live verification, use an approved isolated database with the existing migrations applied and automatic evaluation disabled. Request an initial batch for a disposable meter, then ingest several chronologically increasing readings through D1, including two within one second. Request with the previous cursor and a limit of 1. Follow each returned cursor through the backlog, repeat the final cursor for an empty response, and check access with the assigned Zone Admin, the owner, and an unrelated account.

---

## MVC dashboard polling (D4.2)

MVC uses the server-rendered snapshot on page load. While the page is visible, the browser starts the next refresh 10 seconds after the previous cycle finishes. A cycle has a 15-second timeout. Hiding or leaving the page cancels the current request. Returning to a visible page resumes polling.

| Same-origin MVC endpoint | Data refreshed |
| --- | --- |
| `GET /enterprise/dashboard/refresh` | Zone and meter totals, active counts, unresolved and critical counts, per-zone critical counts, and recent critical alerts |
| `GET /zone/dashboard/refresh` | Meter totals, unresolved and critical counts, affected meters, average usage summary, and alert rollups for mapped and unmapped meters |
| `GET /meters/{meterId}/readings/latest?limit=100&cursor=…` | Latest register and read time for the meter shown on the customer dashboard, Meter Data page, or admin meter details |

Each admin dashboard uses one browser request and one grouped API request per cycle. A selected meter uses up to three sequential incremental requests of 100 readings per cycle. The browser preserves `nextCursor` as returned and advances it after each applied page. Each nonempty batch emits an `mdms:readings` event on the page's main element. Map alert refreshes keep the existing marker geometry, camera, and open popup when possible. The map's manual refresh remains available for coordinate and inventory updates.

The indicator shows the last successful cycle in India time. Empty reading responses count as successful. Failures leave existing data visible and show **Reconnecting**. If a later backlog request fails, the next cycle continues from the last applied page. Expired or denied access pauses polling and offers a reload through the existing sign-in flow. Background requests do not extend the inactivity timer.

For browser verification, use an approved isolated API and database with the four Phase 3 migrations already applied. Keep automatic evaluation disabled.

1. Open each dashboard. Check for one refresh request after 10 seconds and check that the last-synced time advances. Resolve and acknowledge disposable alerts in another tab. Verify that the new counts reach the cards, the open map popup, and the unmapped list without moving the camera.
2. Open a meter details page and ingest test readings through D1. Verify that the register and read time change, the cursor retains microseconds, and the chart keeps its loaded data. Try a meter owned by another account and confirm access is denied.
3. Throttle the network, go offline, switch tabs, and leave the page with a request pending. Check for overlap prevention, preserved values on failure, cancellation, and recovery on return. Sign out in another tab and confirm polling pauses.

Run the MVC JavaScript fixtures with `node --test web-csharp/scripts/dashboard-map.test.mjs web-csharp/scripts/dashboard-polling.test.mjs`.

---

## Live MVC consumption charts (D4.3)

The Customer Meter Data and admin Meter Details charts use the existing incremental poll. The page captures the meter's latest timestamp first, queries its chart with an inclusive `through` cutoff, and starts polling strictly after that same instant. A reading accepted between those two requests arrives via polling. A meter with no readings starts before the stream so a backlog can be drained from its first page. The existing hourly and daily routes keep their response shapes.

The chart adds persisted interval consumption in exact milli-kWh buckets. It keeps 24 IST hour slots for Day, seven IST dates for Week, calendar-month week slots for Month, and twelve calendar months for Year. The snapshot uses SQL daily totals or the opt-in `aggregate=true` hourly view. Existing hourly callers receive the per-reading response by default. Meter scope, the IST window, and the inclusive cutoff apply in the same SQL statement as the readings. The latest reading controls rollover when no date is pinned. To pin a historical reporting date, use `date=YYYY-MM-DD` with the meter chart's existing `range` parameter. A meter or range change loads a new snapshot. The previous page's polling request is cancelled.

Readings are applied in timestamp order, with a microsecond high-water mark and at most 100 recent identities for deduplication. Cursor strings stay unchanged. The existing Chart.js instance is updated without animation, and the accessible data table follows the same values. Failed batches retain their previous chart and cursor, and an empty response leaves the chart in place while advancing the sync indicator.

Enterprise refresh uses the grouped 30-day per-zone averages. Zone refresh uses the selected Week or Month view from the grouped zone history. Both use the existing single dashboard request. Meter polling keeps the three-page limit. The Customer Dashboard's monthly chart represents billed usage and stays on its page-load billing data. Live meter consumption is available on Meter Data.

For verification, use an approved isolated API and PostgreSQL database with the Phase 3 migrations listed in D3.3 applied and automatic alert evaluation disabled. Confirm the database in the API startup log. Open Meter Data or Meter Details for a dedicated active meter with the Day tab selected. Run the simulator against that isolated API, for example `dotnet run --project tools/Mdms.Simulator -- --api-url http://localhost:5184 --meter-ids <test-meter-id> --interval-seconds 10 --cycles 3 --live`. Check that repeated readings in one hour increase the same bar. Try switching meters, pinning a historical date, and temporarily disconnecting the browser. Compare Enterprise and Zone chart values with their grouped dashboard responses.

Run the chart and polling fixtures with `node --test web-csharp/scripts/live-charts.test.mjs web-csharp/scripts/dashboard-polling.test.mjs`.

---

## Automated checks and safe demonstration

Run the checks from the repository root unless a working directory is shown. The xUnit suites and JavaScript fixtures run without a database. The EF model check compares the current model with its snapshot and does not apply migrations.

```powershell
dotnet test backend/Mdms.Tests/Mdms.Tests.csproj
dotnet build backend/Mdms.Api/Mdms.Api.csproj
dotnet build web-csharp/Mdms.Web/Mdms.Web.csproj
dotnet build tools/Mdms.Simulator/Mdms.Simulator.csproj
node --test web-csharp/scripts/chart-ticks.test.mjs web-csharp/scripts/dashboard-map.test.mjs web-csharp/scripts/dashboard-polling.test.mjs web-csharp/scripts/live-charts.test.mjs
dotnet run --file backend/scripts/latest-readings-smoke.cs --no-launch-profile
dotnet ef migrations has-pending-model-changes --project backend/Mdms.Data --startup-project backend/Mdms.Data
```

The latest-readings smoke fixture starts a loopback API and intercepts database commands. It checks HTTP authorization, cursor precision, cancellation, and snapshot cutoffs without connecting to PostgreSQL. From `web-react/`, run `npm run build`, `npm run lint`, `npm run i18n:check`, and `node --test scripts/meter-map.test.mjs`.

For the shared Prisma demonstration, keep all three worker switches false and SMTP disabled. Verify the database target and sign in to MVC with an approved demo account. Show the persisted reading history, matching dashboard counts and map details, alert records `#41`, `#42`, and `#43`, the occurrence-backed replay result, and the audit and inbox entries. Use the simulator's dry-run mode to show the selected meter and proposed readings. Run live ingestion, lifecycle mutations, billing, or payment only in an approved test environment or a coordinated window with approval for the specific records. Rehearse the billing and payment portion on the integrated branch. This branch documents a local frontend demo against the approved API.

## Known limitations

- Live PostgreSQL Low Consumption alert generation remains unverified. Neither completed reporting day in the live assessment had sufficient reading coverage.
- Database-free tests exercise rule logic and SQL construction. PostgreSQL locking, transaction handling, and persistence require database-backed tests.
- Automatic evaluation uses bounded pages and has no strict meter allowlist. Shared database write tests need team coordination, approved records, and a preflight for every rule that can run.
- Automatic notification delivery is best effort with no restart-safe retry. External SMTP delivery was untested in the controlled runs. SMS delivery is simulated.
- React has partial parity with the MVC alert lifecycle and incremental live charts.
- The controlled synthetic readings and alert records remain in shared Prisma. The seed contains mostly daily readings, so its hourly chart has sparse data. The map requires network access to load OpenFreeMap tiles.
- Authentication uses hashed passwords, short-lived JWT access tokens and rotating refresh tokens. Enterprise settings determine inactivity expiry. Specific failed-login messages can disclose whether an account exists.

---

## Pages

| Area | C# app (http://localhost:5210) | React (http://localhost:5173) |
|---|---|---|
| **Auth** | `/login` · `/forgot-password` · `/reset-password/{token}` | `/login` · `/forgot-password` · `/reset-password/:token` |
| **End-user** | `/user/dashboard` · `/user/bills` · `/user/bills/{id}` (+ `/pdf`) · `/user/meter-data` · `/user/alerts` | `/user/dashboard` · `/user/bills` · `/user/bills/:billId` · `/user/meter-data` · `/user/alerts` |
| **Zone admin** | `/zone/dashboard` · `/zone/meters` (new, edit, export, import) · `/zone/users` · `/zone/reports` (+ `/pdf`) · `/zone/alerts` · `/zone/settings` · `/zone/import` | `/zone/dashboard` · `/zone/meters` · `/zone/meters/:meterId` · `/zone/users` · `/zone/reports` · `/zone/alerts` · `/zone/settings` |
| **Enterprise** | `/enterprise/dashboard` (map) · `/enterprise/zones` · `/enterprise/meters` · `/enterprise/users` · `/enterprise/reports` · `/enterprise/alerts` · `/enterprise/audit-logs` (+ CSV/PDF) · `/enterprise/settings` | the same routes |
| **Shared** | `/profile` · `/notifications` | `/profile` |

More about the C# app: [web-csharp/README.md](web-csharp/README.md).

---

## Project structure

```
MDMS/
├── backend/
│   ├── Mdms.Api/           # ASP.NET Core Web API: one folder per feature (controller + queries/commands)
│   ├── Mdms.Contracts/     # request/response shapes shared by the API and the C# app
│   ├── Mdms.Data/          # EF Core: entities, migrations, seed (see its README)
│   ├── Mdms.Security/      # JWT, password hashing, roles/policies, rate limits
│   └── Mdms.Messaging/     # email (MailKit) and password reset
├── web-csharp/Mdms.Web/    # C# MVC + Razor frontend (typed API clients, never the database)
├── web-react/              # React frontend
├── scripts/                # security-check.ps1
└── docs/DEMO.md            # 10-minute demo script
```

```
web-react/
├── db.json                 # seed data for the database (generated — don't edit by hand)
├── scripts/generate-db.mjs # builds db.json  →  see scripts/README.md
└── src/
    ├── app/routes.tsx      # every route in one place (lazy-loaded pages)
    ├── services/           # http.ts (one Axios instance with the token) and query.ts (filter/sort/paging)
    ├── features/           # auth, end-user, zone, enterprise, profile: pages/, components/, services/, types/
    └── shared/             # components, layout, hooks, theme, utils
```

**How a page gets its data:** React page → `useApi(...)` → a typed function in `features/<area>/services/` → the API. C# page → controller → typed API client → the API. Filtering, sorting and paging are always done by the API.

---

## CSV import (zone admin) — all or nothing

A zone admin can import customers and meters from a CSV file, into **their own zone only**: the API takes the zone from the sign-in token, never from the file. The C# app has a page for it (`/zone/import`); React keeps using its own import and is not affected.

| Endpoint | What it does |
|---|---|
| `POST /api/v1/imports/customers/preview` · `POST /api/v1/imports/meters/preview` | Checks the file and returns every row with its errors. **Saves nothing.** |
| `POST /api/v1/imports/customers` · `POST /api/v1/imports/meters` | Checks the file again, then saves **every row in one transaction, or none** |

- Send the file as `multipart/form-data` in a field named `file` (UTF-8 CSV, at most 1 MB and 500 rows).
- Customers: `name,email,phone`. Meters: `meterNumber,ownerEmail,address,tariffCategory,installedDate` plus optional `latitude,longitude` (both or neither).
- The checks:
  - required columns, and the same formats as the Add forms;
  - duplicate emails or meter numbers, inside the file and against the database;
  - for meters, the owner must be an active customer of the caller's zone (the meter-zone relationship);
  - an install date in the future is refused.
- **All or nothing:** one bad row and the commit answers `422` with the same body as the preview, and nothing is saved. If someone saves the same email or meter number while the import runs, the database refuses it, the whole transaction is rolled back and the API answers `409`.
- Each saved row gets its own audit entry, plus one "Import customers (N)" / "Import meters (N)" entry. Imported customers get the "set your password" email, the same as a customer added by hand.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| Not sure which database the API uses | Look for `Database: <host>/<db>` in the API's start-up log |
| Every page says *"Cannot reach the MDMS API"* (C# app) or shows a network error (React) | Start the API; check `ApiSettings:BaseUrl` / `VITE_API_URL` |
| Login answers 401 for every user | Wrong seed password, or the database was seeded with a different `Seed:DevPassword` |
| `dotnet build` fails with *"file is locked by Mdms.Api / Mdms.Web"* | That app is still running: stop it (Ctrl+C), then build |
| Charts are blank after an update | Rebuild and restart the C# app, then hard-refresh the browser (Ctrl+F5) |
| Forgot password answers 503 | `Email__Password` is not set |
| The map stays grey | No internet, or the tile server is slow; the rest of the dashboard still works |
| `npm` or `node` is not recognised | Install Node.js, then open a new terminal |

---

## Working on the code

1. `git checkout main && git pull` before you start.
2. Create a branch per task, e.g. `git checkout -b feature/zone-meter-table`.
3. API changes must be **additive** (new endpoints or new optional fields), so the React app never breaks.
4. Before pushing:
   - `dotnet build backend/Mdms.Api` and `dotnet build web-csharp/Mdms.Web`
   - in `web-react/`: `npx tsc -b` and `npx eslint src`
5. Push and open a pull request. A teammate reviews it before it is merged.


## Payments, notifications and localisation (Shefali)

**Live React app:** <your Vercel link>

- **Pay a bill** (Customer → Bills → Pay): choose UPI, card or net banking. The payment goes through a mock gateway (about 80% succeed). The amount always comes from the server: bill amount plus the late fee if the bill is overdue.
- **Safe payments:** a paid bill cannot be paid again, the same request sent twice (double click, refresh) is charged once, a failed payment leaves the bill unpaid, and another customer's bill returns "not found".
- **Receipts and history:** after paying, download a PDF receipt. Customer → Payment history lists every attempt (success and failed).
- **Notifications:** bill generated, payment due soon, overdue, payment received/failed and alerts are saved in-app. Email (MailKit) and SMS (simulated) are sent only if the user turned that channel on in their profile.
- **Language and formats:** choose English, हिन्दी or ಕನ್ನಡ in the header. Dates and amounts follow the Enterprise time zone and currency (Enterprise → Settings). Downloaded PDFs and CSVs stay in English.
- **Tests:** `dotnet test backend/Mdms.Tests` — 11 tests in `Payments/` cover the payment rules and the notification preferences.
