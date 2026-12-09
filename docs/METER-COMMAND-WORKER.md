# Bulk meter commands — Stage 2 Worker

## Runtime behavior

`backend/Mdms.Worker` is an independent .NET 10 Worker Service. It uses the Stage 1 RabbitMQ queue, JSON contract, and shared Prisma PostgreSQL schema. A running API is needed to submit new commands, but existing deliveries can be processed with only the Worker, PostgreSQL, and RabbitMQ running.

The Worker uses one consumer channel with manual acknowledgements and prefetch 1. It reconnects after five seconds when a broker connection, channel, or subscription ends. It expects the Stage 1 UTF-8 JSON body `{"meterCommandId":42}`. Malformed payloads, invalid IDs, and IDs with no persisted command are rejected without requeue. The queue declaration adds no dead-letter configuration.

| Command | Outcome |
| --- | --- |
| Ping | An active meter in the recorded request scope is **Reachable (simulated)** and succeeds. A missing, inactive, or out-of-scope meter is **Unreachable (simulated)** and fails permanently. This policy uses the persisted meter inventory and never contacts a device. |
| LatestReading | The Worker selects the newest reading for the active, eligible meter by `read_at DESC`, using the existing meter/timestamp index. The result contains the full UTC timestamp, cumulative register kWh, and interval consumption kWh. A meter without readings or no longer eligible fails with a readable result. |
| Unsupported type | A permanent failure with a safe message. |

### Claim, retry, and recovery

- PostgreSQL conditionally claims `Pending`, `Queued`, or an expired `Processing` row. The claim compares the observed attempt count, requires fewer than three attempts, increments the counter once, and sets `started_at` using the database clock in the same statement.
- The 60-second processing lease uses PostgreSQL time. A short handler has a 10-second cancellation deadline, within a 20-second database and processing pass. A redelivery waits while the existing lease is fresh. An expired lease is reclaimable with a new attempt, or is marked `Failed` if all three attempts were consumed. A legacy Processing row without `started_at` is considered abandoned. Recovery is driven by the existing unacknowledged RabbitMQ delivery after disconnect or process exit and does not scan unrelated Prisma rows.
- A transient handler failure stores `Queued` before retrying. The Worker keeps the same delivery unacknowledged and waits three seconds before checking again. Stage 1's publisher only scans `Pending` and therefore leaves these Worker retries alone. A database failure also leaves the message unacknowledged. If the connection closes, RabbitMQ redelivers it.
- The Worker writes the result and UTC completion timestamp before ACK. Completion and retry updates compare `Processing` and the owned attempt number, so a stale attempt cannot overwrite a newer attempt or a terminal result. A terminal duplicate is ACKed without another execution or any attempt increment.
- Shutdown cancels unfinished processing, closes the subscription and returns any unacknowledged delivery to RabbitMQ. A result whose commit succeeded before a failed ACK is handled as terminal on redelivery. The commands are short, side-effect-free operations and delivery is at least once. If broker data is removed independently, a stranded Processing row needs its original delivery restored through an approved replay.

## Controlled end-to-end smoke test

Use an approved account, approved meter records, and the existing broker. Sign-in writes session and audit records, so an existing valid access token is sufficient for read-only Scalar checks. Before starting the Worker against shared data, inspect the queue and review which requests are in flight.

### Start the API and MVC

Run each command from the repository root in a separate PowerShell terminal. For an isolated approved smoke test, leave unrelated jobs, SMTP, and the Stage 1 Pending scan disabled. The API still publishes newly submitted requests immediately.

```powershell
dotnet run --project backend/Mdms.Api/Mdms.Api.csproj --launch-profile http -- --AlertEvaluation:Enabled=false --BillDueJob:Enabled=false --Email:Password= --MeterCommandPublishing:RecoveryEnabled=false --Security:RequireAuthentication=true
```

```powershell
dotnet run --project web-csharp/Mdms.Web/Mdms.Web.csproj --launch-profile http -- --ApiSettings:BaseUrl=http://localhost:5184/
```

### Submit and inspect approved commands

1. Open [Scalar](http://localhost:5184/scalar/v1). If signing in is approved, send `POST /api/v1/auth/login` with `{"email":"<admin email>","password":"<admin password>"}` and copy `token`. Set `Authorization: Bearer <token>` for the protected requests. Use `GET /api/v1/meters?status=Active` to find approved IDs. For LatestReading, choose a meter with a stored reading.
2. With the Worker stopped, send the following examples to `POST /api/v1/meter-commands/bulk` with `Content-Type: application/json`. Replace the example IDs with approved IDs.

   | Case | Body | Expected HTTP |
   | --- | --- | --- |
   | Ping with one repeated ID | `{"commandType":"Ping","meterIds":[101,102,101]}` | `201 Created`, total 2 |
   | Latest Reading | `{"commandType":"LatestReading","meterIds":[101]}` | `201 Created`, total 1 |
   | Unsupported command | `{"commandType":"Restart","meterIds":[101]}` | `400 Bad Request` |
   | Empty selection | `{"commandType":"Ping","meterIds":[]}` | `400 Bad Request` |

3. For each valid POST, keep the returned `id` and `Location`. With the Worker stopped, the summary should be `Running` with `waiting` equal to `total`. `GET /api/v1/meter-commands/{id}/commands` should show one row per distinct meter, status `Queued` after confirmed publication, zero attempts, and a null `completedAt`. Invalid POSTs should create no rows or messages.
4. Open [RabbitMQ Management](http://localhost:15672), sign in with the private Compose credentials, and locate **Queues and Streams → mdms.meter-commands** on virtual host `/`. Record **Ready**, **Unacked**, and **Consumers** before and after submitting. Check the read-only Prisma queries below against the approved IDs. Keep the Worker stopped if pending shared deliveries or existing consumers have unreviewed impact.
5. Start the Worker in a separate PowerShell terminal.

   ```powershell
   dotnet run --project backend/Mdms.Worker/Mdms.Worker.csproj -c Release
   ```

6. Refresh the summary and results routes. The queue should show a consumer and drain. Commands can pass through `Processing` between polls. A successful two-meter Ping ends with `status: "Completed"`, `total: 2`, `succeeded: 2`, `failed: 0`, and `waiting: 0`. Each result row has `status: "Succeeded"`, `result: "Reachable (simulated)."`, normally `attempts: 1`, and a UTC `completedAt`. A successful reading has the actual timestamp and values in `result`. A missing reading yields `Failed` and `No readings are available for this meter.` Both outcomes decrease `waiting`.
7. Open the [MVC app](http://localhost:5210) as the same administrator and use **Meter Commands**. Follow the status page at `/enterprise/meter-commands/{id}` or `/zone/meter-commands/{id}` and confirm the status, result text, attempt count, and finish time match the API.
8. The automated test `Redelivery_after_failed_ack_picks_up_the_committed_terminal_result` verifies duplicate handling with a test channel. If a live replay is separately approved, use the same persisted ID and broker message identity. Verify the Worker logs a skipped terminal command and ACK, and that its attempts, result, and completion time remain the same.

### Read-only Prisma checks

Run the following in a transaction and substitute the returned request ID for `42`.

```sql
BEGIN READ ONLY;

SELECT status, count(*) FROM meter_commands
WHERE status IN ('Pending', 'Queued', 'Processing')
GROUP BY status ORDER BY status;

SELECT bulk_command_request_id, requested_by, zone_id, command_type, created_at
FROM bulk_command_requests WHERE bulk_command_request_id = 42;

SELECT meter_command_id, meter_id, status, attempts, created_at,
       started_at, completed_at, result
FROM meter_commands WHERE bulk_command_request_id = 42
ORDER BY meter_command_id;

SELECT count(*) AS commands, count(DISTINCT meter_id) AS distinct_meters,
       count(*) FILTER (WHERE status IN ('Pending', 'Queued', 'Processing')) AS waiting
FROM meter_commands WHERE bulk_command_request_id = 42;

ROLLBACK;
```

## Docker handoff

Build and publish `backend/Mdms.Worker/Mdms.Worker.csproj` with its `Mdms.Data`, `Mdms.Contracts`, and `Mdms.Messaging` project references. The published process starts with `dotnet Mdms.Worker.dll` and needs .NET 10 with the `Microsoft.AspNetCore.App` shared framework. It exposes no HTTP port.

Pass `ConnectionStrings__Mdms` for shared Prisma, `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, and `RabbitMq__Host=rabbitmq`. The local host default is `localhost`. The Worker also honors the Stage 1 `RabbitMq__Username`, `RabbitMq__Password`, `RabbitMq__Port`, `RabbitMq__VirtualHost`, `RabbitMq__QueueName`, `RabbitMq__ConnectTimeoutSeconds`, and `RabbitMq__PublishTimeoutSeconds` overrides. Use the same queue and vhost as the API. Give RabbitMQ time to become healthy and the Worker time to stop on SIGTERM so the channel can close and return incomplete deliveries.
