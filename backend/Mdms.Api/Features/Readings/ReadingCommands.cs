using System.Data;
using Mdms.Api.Features.Alerts;
using Mdms.Contracts.Readings;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Mdms.Api.Features.Readings;

public sealed class ReadingCommands(MdmsDbContext db, TimeProvider clock, HighConsumptionWorkQueue highConsumption)
{
    private const decimal MaxRegisterKwh = 999_999_999.999m;
    private const decimal MaxConsumptionKwh = 9_999_999.999m;
    private const int MaxWriteAttempts = 3;
    private const string TimestampIndexName = "ix_meter_readings_meter_id_read_at";

    public async Task<IngestReadingsResult> IngestAsync(IngestReadingsRequest request, CancellationToken ct)
    {
        var results = new IngestReadingResult[request.Readings.Length];
        var candidates = new List<Candidate>(results.Length);
        var latestAllowed = clock.GetUtcNow().AddMinutes(5);

        for (int index = 0; index < request.Readings.Length; index++)
        {
            var reading = request.Readings[index];
            if (Validate(reading, latestAllowed) is { } reason)
            {
                results[index] = new(index, reading?.MeterId, reading?.ReadAt, IngestReadingStatus.Rejected, reason);
                continue;
            }

            candidates.Add(new(index, reading!.MeterId!.Value, reading.ReadAt!.Value,
                decimal.Round(reading.RegisterKwh!.Value, 3)));
        }

        if (candidates.Count > 0)
        {
            IReadOnlyList<MeterReading> committed;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    committed = await PersistAsync(candidates, results, ct);
                    break;
                }
                catch (DbUpdateException ex) when (attempt < MaxWriteAttempts && ex.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: TimestampIndexName,
                })
                {
                    // A writer outside this lock protocol inserted the timestamp. Read the committed state again.
                }
            }

            // The transaction has committed and disposed. Signaling never waits for evaluation.
            highConsumption.Publish(committed);
        }

        int accepted = results.Count(result => result.Status == IngestReadingStatus.Accepted);
        int skipped = results.Count(result => result.Status == IngestReadingStatus.Skipped);
        return new(results.Length, accepted, skipped, results.Length - accepted - skipped, results);
    }

    private static string? Validate(IngestReading? reading, DateTimeOffset latestAllowed)
    {
        if (reading is null) return "A reading object is required.";
        if (reading.MeterId is null or <= 0) return "MeterId must be positive.";
        if (reading.ReadAt is not { } readAt || readAt == DateTimeOffset.MinValue)
            return "ReadAt must be a valid ISO 8601 timestamp with an explicit offset and microsecond precision.";
        if (readAt > latestAllowed) return "ReadAt is more than five minutes in the future.";
        if (reading.RegisterKwh is not (>= 0m and <= MaxRegisterKwh) ||
            decimal.Round(reading.RegisterKwh.Value, 3) != reading.RegisterKwh.Value)
        {
            return "RegisterKwh must be between 0 and 999999999.999 with at most three decimal places.";
        }

        return null;
    }

    private async Task<IReadOnlyList<MeterReading>> PersistAsync(
        IReadOnlyList<Candidate> candidates, IngestReadingResult[] results, CancellationToken ct)
    {
        var meterIds = candidates.Select(reading => reading.MeterId).Distinct().ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Lock meters in a common order, including meters that have no readings yet. Subsequent
        // statements see readings committed by the previous lock holder under READ COMMITTED.
        // SqlQuery result types also use the configured snake_case column names.
        var meters = await db.Database.SqlQuery<LockedMeter>($"""
            SELECT meter_id, status
            FROM meters
            WHERE meter_id = ANY ({meterIds})
            ORDER BY meter_id
            FOR NO KEY UPDATE
            """).ToDictionaryAsync(meter => meter.MeterId, meter => meter.Status, ct);

        var activeIds = meters.Where(meter => meter.Value == MeterStatus.Active).Select(meter => meter.Key).ToArray();
        var activeKeys = candidates
            .Where(reading => meters.GetValueOrDefault(reading.MeterId) == MeterStatus.Active)
            .Select(reading => (reading.MeterId, reading.ReadAt))
            .Distinct()
            .ToArray();

        Dictionary<(int, DateTimeOffset), decimal> registers = [];
        Dictionary<int, ReadingPosition> latest = [];
        if (activeKeys.Length > 0)
        {
            // Match the exact submitted pairs, including retries for older timestamps.
            var submittedIds = activeKeys.Select(key => key.MeterId).ToArray();
            var submittedTimes = activeKeys.Select(key => key.ReadAt).ToArray();
            registers = await db.Database.SqlQuery<ReadingPosition>($"""
                SELECT r.meter_id, r.read_at, r.register_kwh
                FROM unnest({submittedIds}, {submittedTimes}) AS submitted(meter_id, read_at)
                JOIN meter_readings AS r USING (meter_id, read_at)
                """).ToDictionaryAsync(reading => (reading.MeterId, reading.ReadAt), reading => reading.RegisterKwh, ct);

            // One backward index lookup per active meter, without loading each meter's history.
            latest = await db.Database.SqlQuery<ReadingPosition>($"""
                SELECT r.meter_id, r.read_at, r.register_kwh
                FROM unnest({activeIds}) AS active(meter_id)
                CROSS JOIN LATERAL (
                    SELECT meter_id, read_at, register_kwh
                    FROM meter_readings
                    WHERE meter_id = active.meter_id
                    ORDER BY read_at DESC
                    LIMIT 1
                ) AS r
                """).ToDictionaryAsync(reading => reading.MeterId, ct);
        }

        var inserts = new List<MeterReading>();
        foreach (var reading in candidates.OrderBy(reading => reading.MeterId).ThenBy(reading => reading.ReadAt))
        {
            results[reading.Index] = Evaluate(reading, meters.GetValueOrDefault(reading.MeterId), registers, latest, inserts);
        }

        try
        {
            if (inserts.Count > 0)
            {
                db.MeterReadings.AddRange(inserts);
                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            foreach (var reading in inserts)
                db.Entry(reading).State = EntityState.Detached;
            throw;
        }

        return inserts;
    }

    private static IngestReadingResult Evaluate(
        Candidate reading, string? meterStatus, Dictionary<(int, DateTimeOffset), decimal> registers,
        Dictionary<int, ReadingPosition> latest, List<MeterReading> inserts)
    {
        if (meterStatus is null) return reading.Result(IngestReadingStatus.Skipped, "Meter was not found.");
        if (meterStatus != MeterStatus.Active) return reading.Result(IngestReadingStatus.Skipped, "Meter is inactive.");

        var key = (reading.MeterId, reading.ReadAt);
        if (registers.TryGetValue(key, out decimal existingRegister))
        {
            return existingRegister == reading.RegisterKwh
                ? reading.Result(IngestReadingStatus.Skipped, "Duplicate reading.")
                : reading.Result(IngestReadingStatus.Rejected, "Timestamp already has a different register value.");
        }

        var previous = latest.GetValueOrDefault(reading.MeterId);
        if (previous is not null && reading.ReadAt < previous.ReadAt)
            return reading.Result(IngestReadingStatus.Rejected, "Reading is older than the latest accepted reading.");

        decimal consumption = previous is null ? 0m : reading.RegisterKwh - previous.RegisterKwh;
        if (consumption < 0m) return reading.Result(IngestReadingStatus.Rejected, "Register value decreased.");
        if (consumption > MaxConsumptionKwh) return reading.Result(IngestReadingStatus.Rejected, "Consumption exceeds 9999999.999 kWh.");

        inserts.Add(new MeterReading
        {
            MeterId = reading.MeterId,
            ReadAt = reading.ReadAt,
            RegisterKwh = reading.RegisterKwh,
            ConsumptionKwh = consumption,
            Source = ReadingSource.SmartMeter,
        });
        registers.Add(key, reading.RegisterKwh);
        latest[reading.MeterId] = new(reading.MeterId, reading.ReadAt, reading.RegisterKwh);
        return reading.Result(IngestReadingStatus.Accepted);
    }

    private sealed record LockedMeter(int MeterId, string Status);
    private sealed record ReadingPosition(int MeterId, DateTimeOffset ReadAt, decimal RegisterKwh);

    private sealed record Candidate(int Index, int MeterId, DateTimeOffset ReadAt, decimal RegisterKwh)
    {
        public IngestReadingResult Result(IngestReadingStatus status, string? reason = null) =>
            new(Index, MeterId, ReadAt, status, reason);
    }
}
