# MDMS data server

The back end for Phase 1 is **[JSON Server](https://github.com/typicode/json-server)** (v1). It serves `db.json` as a REST API on **http://localhost:3000**. `db.json` is built by **`generate-db.mjs`** in this folder, so every teammate gets the same, realistic data.

> **Don't edit `db.json` by hand.** Change `generate-db.mjs` and run `npm run seed` — otherwise your edits are lost the next time someone regenerates.

---

## Run it

From the project root:

```bash
npm run server     # start the API on http://localhost:3000 (keep the terminal open)
npm run seed       # rebuild db.json from generate-db.mjs (only after changing the script)
```

After `npm run seed`, restart `npm run server` if it doesn't pick up the change.

---

## What's in the data

| Collection | Records | Holds |
|---|---|---|
| `zones` | 6 | Mangalore, Udupi, Surathkal, Mulki, Padil, Bajpe — each with one admin |
| `users` | 97 | 1 enterprise admin, 6 zone admins, 90 customers (15 per zone) |
| `meters` | 116 | Owner, zone, status, tariff, last reading, install date |
| `meterReadings` | 8,820 | Daily readings for the last 90 days of every active meter |
| `bills` | 1,080 | 12 monthly bills per customer — Paid, Pending or Overdue |
| `billDays` | 365 | Daily rows of every bill of the demo customer `U-010` |
| `hourlyReadings` | 24 | Hourly usage for one day of meter `M-1004` |
| `notifications` | 28 | Customer notifications (bills, payments, usage, maintenance) |
| `alerts` | 40 | Zone alerts with severity and status |
| `auditLogs` | 60 | Who did what, to which resource, with what result |
| `zoneConsumption` / `zoneDailyConsumption` | 264 / 540 | Chart series per zone |
| `zoneSettings` | 6 | Alert thresholds and channels per zone |
| `enterpriseSettings` | 1 object | Data retention, policies, localisation, notification defaults |

The data is generated with a fixed seed and dated around **24 Nov 2026**, so it is identical on every machine.

---

## Rules the data follows

- A meter belongs to **exactly one customer and one zone**; its zone is always its owner's zone.
- A customer can own **more than one meter**.
- Customers joined, and meters were installed, **before their first bill**.
- A bill's daily rows add up to the bill, and match `meterReadings` on the same days.

The script **throws an error** if a meter breaks the zone rule or if any collection has duplicate ids.

---

## Asking the API for data

JSON Server v1 filters, sorts and pages on the server:

| Want | Request |
|---|---|
| One record | `GET /bills/BL-0036` |
| Page 1, 10 per page | `GET /meters?_page=1&_per_page=10` |
| Sort (newest first) | `GET /bills?_sort=-month` |
| Simple filter | `GET /meters?zoneId=ZN-001` |
| Combined filter | `GET /bills?_where={"customerId":{"eq":"U-010"},"status":{"in":["Pending","Overdue"]}}` |
| Date range | `GET /meterReadings?_where={"meterId":{"eq":"M-1004"},"date":{"gte":"2026-11-01","lte":"2026-11-24"}}` |

In the app you never write these by hand: `src/services/query.ts` builds them from a typed query (`page`, `perPage`, `sort`, `where`, `search`).
