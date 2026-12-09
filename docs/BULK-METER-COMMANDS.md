# Bulk meter commands — Stage 1

## API contract

All three routes use the existing admin JWT policy. Enterprise administrators can target active meters across zones. Zone Admins can target active meters in their token's zone. A Zone Admin can read a request only when its recorded zone and all current target meter zones match their zone. If a target moves to another zone, both GET routes hide the whole request from Zone Admins. An owner change within the same zone preserves access.

| Method | Path | Success |
| --- | --- | --- |
| POST | `/api/v1/meter-commands/bulk` | `201 Created` with `BulkCommandSummaryDto` and a `Location` header for the summary |
| GET | `/api/v1/meter-commands/{id}` | `200 OK` with `BulkCommandSummaryDto` |
| GET | `/api/v1/meter-commands/{id}/commands` | `200 OK` with a plain `MeterCommandDto[]` in ascending command ID order |

`CreateBulkCommandRequest` has `commandType` (`"Ping"` or `"LatestReading"`) and `meterIds` (an array of 1–100 positive integers). The raw list counts toward the 100-ID limit, then duplicate IDs collapse to one command. The request body limit is 16 KiB. A missing, out-of-scope, Pending, or Deactivated meter rejects the entire selection with a validation response. Unauthenticated requests, including simulator-only credentials, receive `401`. Customers receive `403`. The GET routes return `404` for missing or inaccessible requests.

The summary contains `id`, `commandType`, `requestedBy` (admin display name), nullable `zoneName`, `createdAt`, `total`, `waiting`, `succeeded`, `failed`, and `status`. Pending, Queued, and Processing count as waiting. The summary status is `Running` while any commands are waiting and `Completed` otherwise. The results contain `id`, `meterId`, `meterNumber`, `status`, nullable `result`, `attempts`, and nullable `completedAt`. An existing authorized request with zero commands returns `[]`.

## Broker contract

The default queue is `mdms.meter-commands` on virtual host `/`. The publisher declares it on demand as durable, non-exclusive, and without auto-delete. It routes directly through the default exchange with the queue name as routing key and requests mandatory routing and publisher confirmation tracking.

The UTF-8 JSON body uses `JsonSerializerOptions.Web` and the shared `MeterCommandMessage` contract.

```json
{"meterCommandId":42}
```

The AMQP content type is `application/json`. Delivery mode is persistent (2). The AMQP `MessageId` is the invariant decimal string of the database ID, such as `"42"`. Every retry uses that same ID and body.

The API reads `RABBITMQ_USER` (Compose default `mdms`) and `RABBITMQ_PASSWORD` through the existing private `.env` loader. `RabbitMq__Username` and `RabbitMq__Password` override those settings. Other overrides are `RabbitMq__Host` (local default `localhost`, Compose service `rabbitmq`), `RabbitMq__Port` (5672), `RabbitMq__VirtualHost` (`/`), `RabbitMq__QueueName`, `RabbitMq__ConnectTimeoutSeconds` (5), and `RabbitMq__PublishTimeoutSeconds` (5).

The API commits the request, Pending commands, and audit entry together before contacting RabbitMQ. The initial attempt has a 15-second dispatch budget and stops at the first unconfirmed send or failed status update. Commands already confirmed and updated stay Queued. Every 30 seconds, recovery attempts up to 100 Pending commands that are at least 30 seconds old, with the same dispatch budget. Set `MeterCommandPublishing__RecoveryEnabled=false` to suspend the scan during an isolated smoke check. A failed or uncertain publish, an interrupted request, or a failed status write leaves any still-Pending command eligible for recovery.

Publication is at least once. A message can arrive before the publisher records Queued, and a lost confirmation or database write can cause redelivery. The publisher updates only rows still in Pending, so Processing, Succeeded, and Failed are preserved. The Worker should use the same queue declaration, deserialize the shared message, and load the command and meter from PostgreSQL. It should claim Pending or Queued atomically, increment processing attempts as part of the claim, and persist completion or retry state before acknowledging. Use the database command ID for deduplication, handle interrupted Processing claims, and recheck the active meter and applicable zone before execution.

## Scalar smoke test

Use an approved admin and approved meter records for the live POSTs. A fresh login updates existing session and audit data. An existing valid access token can be used for read-only checks.

1. From the repository root, start the API with alerts, billing background work, SMTP, and Pending recovery disabled for this isolated smoke test.

   ```powershell
   dotnet run --project backend/Mdms.Api/Mdms.Api.csproj --launch-profile http -- --AlertEvaluation:Enabled=false --BillDueJob:Enabled=false --Email:Password= --MeterCommandPublishing:RecoveryEnabled=false --Security:RequireAuthentication=true
   ```

2. Open [Scalar](http://localhost:5184/scalar/v1). In **Test Request**, send `POST /api/v1/auth/login` with `{"email":"<admin email>","password":"<admin password>"}` and copy the response's `token`. For each protected request, add `Authorization` with value `Bearer <token>` in the request headers.
3. Use `GET /api/v1/meters?status=Active` to find permitted meter IDs. Replace the example IDs below with approved meters. Send each body using `POST /api/v1/meter-commands/bulk` with `Content-Type: application/json`.

   Ping

   ```json
   {"commandType":"Ping","meterIds":[101,102]}
   ```

   Latest Reading

   ```json
   {"commandType":"LatestReading","meterIds":[101]}
   ```

4. Expect `201 Created` and a location such as `/api/v1/meter-commands/42`. A two-meter Ping response can look like this.

   ```json
   {
     "id": 42,
     "commandType": "Ping",
     "requestedBy": "Example Administrator",
     "zoneName": null,
     "createdAt": "2026-12-09T10:00:00+00:00",
     "total": 2,
     "waiting": 2,
     "succeeded": 0,
     "failed": 0,
     "status": "Running"
   }
   ```

5. Retrieve `GET /api/v1/meter-commands/42` and `GET /api/v1/meter-commands/42/commands` with the assigned ID. The second response is a JSON array. After confirmation, its rows should show `Queued`, zero attempts, and a null completion timestamp until a Worker is running.
6. Open [RabbitMQ Management](http://localhost:15672) with the private Compose credentials. Under **Queues and Streams**, open `mdms.meter-commands` in virtual host `/` and check **Ready**. Record the ready count before and after the smoke test to see the number of additional confirmed messages when no consumer is active. Leave the messages in the queue.
7. Use the following read-only Prisma queries with the assigned request ID.

   ```sql
   BEGIN READ ONLY;

   SELECT bulk_command_request_id, requested_by, zone_id, command_type, created_at
   FROM bulk_command_requests
   WHERE bulk_command_request_id = 42;

   SELECT meter_command_id, bulk_command_request_id, meter_id, status, result,
          attempts, created_at, started_at, completed_at
   FROM meter_commands
   WHERE bulk_command_request_id = 42
   ORDER BY meter_command_id;

   ROLLBACK;
   ```
