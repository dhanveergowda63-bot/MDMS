# MDMS — Meter Data Management System

A web app for an electricity provider to manage smart-meter data across three levels of users:

| Role | Who | What they can do |
|---|---|---|
| **End-user** | A customer | See usage, bills, meter readings and notifications |
| **Zone admin** | Runs one zone (e.g. Mangalore) | Manage the zone's meters and customers, reports, alerts, settings |
| **Enterprise** | Runs all zones | Manage zones, view meters, users, alerts and audit logs everywhere |

**Built with:** React 19 · TypeScript · Vite · React Router · Axios · Recharts · ASP.NET Core 10 · EF Core · PostgreSQL

> **Phase 1:** the app is read-only. Pages load data from the C# API; forms validate but do not save, and there is no real login yet.

---

## Quick start

**You need:** [Node.js](https://nodejs.org) 20.19+ or 22.12+, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Git.

```bash
# 1. Get the code
git clone https://github.com/dhanveergowda63-bot/MDMS.git
cd MDMS

# 2. Point the API at a database: copy .env.example to .env (git-ignored) and set ConnectionStrings__Mdms
cp .env.example .env

# 3. Start the API (keep this terminal open)
dotnet run --project backend/Mdms.Api

# 4. In a second terminal, start the React app
cd web-react
npm install
npm run dev
```

Open **http://localhost:5173** and sign in with one of the [demo accounts](#demo-accounts).

| Runs on | What | Started with |
|---|---|---|
| http://localhost:5184 | The C# API (`/scalar` for the API docs) | `dotnet run --project backend/Mdms.Api` |
| http://localhost:5173 | The React app | `npm run dev` |

### Which database the API uses

One value decides it: `ConnectionStrings__Mdms` in the repo-root `.env`. Change it and restart the API. The startup log prints `Database: <host>/<db>` so you can see which one is in use.

| Database | Value |
|---|---|
| Shared cloud DB (Prisma Postgres) | the URL from the team's password manager, pasted as is: `postgres://USER:PASSWORD@pooled.db.prisma.io:5432/postgres?sslmode=require` |
| Your local PostgreSQL | `Host=localhost;Port=5432;Database=mdms;Username=mdms;Password=...` |

- Both formats work: a `postgres://` URL or an Npgsql `Host=...;` string.
- For `*.prisma.io` the API keeps at most 3 connections and requires SSL: the free tier is shared by the whole team (200k queries a month), so stop the API when you are not using it.
- `.env` is git-ignored. Never commit it or paste the cloud URL in chats or screenshots.
- A real environment variable or `dotnet user-secrets` value also works; a real env var wins over `.env`, and `.env` wins over user-secrets.
- `dotnet ef` reads the same `.env`. Only Alex applies migrations to the shared cloud DB.

---

## Scripts

Run these from `web-react/`.

| Command | What it does |
|---|---|
| `npm run dev` | Start the app with hot reload |
| `npm run server` | Start the old JSON Server mock on port 3000 (not used by the app any more) |
| `npm run seed` | Rebuild `db.json` from the data script — see [web-react/scripts/README.md](web-react/scripts/README.md) |
| `npm run build` | Type-check and build for production into `dist/` |
| `npm run preview` | Serve the production build locally |
| `npm run lint` | Check the code with ESLint |

---

## Demo accounts

Sign in with any seeded user. You land on that role's dashboard, and every page uses the signed-in user (a zone admin only sees their own zone).

| Area | Email | Zone |
|---|---|---|
| End-user | `aatmaja.ahuja10@example.com` | Mangalore |
| Zone admin | `chatur.acharya2@example.com` (zones 2–6: users 3–7) | Mangalore |
| Enterprise | `divya.kapoor1@example.com` | all |

The password is the seed password from the team's password manager (the same for every seeded user). `VITE_AUTH_MODE=mock` (any password) only works while the API runs with `Security:RequireAuthentication=false`: the mock login has no token, so with auth on every request gets 401.

The API checks the token and scopes data by role: a zone admin sees only their zone, a customer only their own meters, bills and notifications, the enterprise dashboard and audit logs are enterprise-only. The C# MVC frontend logs in the same way and sends the token with every API call.

---|---|---|
| End-user | Aatmaja Ahuja (`U-010`), zone Mangalore | `/user/dashboard` |
| Zone admin | Chatur Acharya (`U-002`), zone Mangalore | `/zone/dashboard` |
| Enterprise | Divya Kapoor (`U-001`) | `/enterprise/dashboard` |

---

## Pages

| Area | Routes |
|---|---|
| **Auth** | `/login` · `/forgot-password` · `/reset-password/:token` |
| **End-user** | `/user/dashboard` · `/user/bills` · `/user/bills/:billId` · `/user/meter-data` · `/user/alerts` |
| **Zone admin** | `/zone/dashboard` · `/zone/meters` · `/zone/meters/:meterId` · `/zone/users` · `/zone/reports` · `/zone/alerts` · `/zone/settings` |
| **Enterprise** | `/enterprise/dashboard` · `/enterprise/zones` · `/enterprise/zones/:zoneId` · `/enterprise/meters` · `/enterprise/users` · `/enterprise/reports` · `/enterprise/alerts` · `/enterprise/audit-logs` · `/enterprise/settings` |
| **Shared** | `/profile` (Profile & Settings, all roles) |
| **Utility** | Any unknown address shows the 404 page; a crash shows the 500 page |

---

## Project structure

```
MDMS/
├── backend/                # ASP.NET Core Web API (Phase 2), shared by both frontends
├── web-csharp/             # C# server-rendered web app (Phase 2)
└── web-react/              # the React app below
```

```
web-react/
├── db.json                 # data served by JSON Server (generated — don't edit by hand)
├── scripts/
│   └── generate-db.mjs     # builds db.json  →  see scripts/README.md
└── src/
    ├── app/routes.tsx      # every route in one place (lazy-loaded pages)
    ├── services/           # http.ts (one Axios instance) and query.ts (server-side filter/sort/paging)
    ├── features/           # one folder per area, each with pages/, components/, services/, types/
    │   ├── auth/
    │   ├── end-user/
    │   ├── zone/
    │   ├── enterprise/
    │   └── profile/
    └── shared/             # used by every area
        ├── components/     # DataTable, StatCard, ChartCard, StatusBadge, form fields, Modal, Toast…
        ├── layout/         # AppLayout, Header, Sidebar, menuConfig (sidebar items per role)
        ├── hooks/          # useApi, useTableState, useForm
        ├── theme/          # light / dark theme
        └── utils/          # formatting (dates, kWh, ₹)
```

**How a page gets its data:** page → `useApi(...)` → a typed function in `features/<area>/services/` → `services/query.ts` → JSON Server. Filtering, sorting and pagination are done by the server, not in the browser.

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
| `EADDRINUSE: address already in use :::3000` | The data server is already running — use it, or close the other terminal and run `npm run server` again |
| Pages show *"Cannot reach the data server"* | Start `npm run server` in a second terminal |
| `npm` or `node` is not recognised | Install Node.js, then open a new terminal |
| Data looks old after pulling changes | Run `npm run seed`, then restart `npm run server` |

---

## Working on the code

1. `git checkout main && git pull` before you start.
2. Create a branch per task, e.g. `git checkout -b feature/zone-meter-table`.
3. Commit small and often, push, and open a pull request — a teammate reviews it before it is merged.
4. Before pushing, run `npm run lint` and `npm run build` in `web-react/`.
