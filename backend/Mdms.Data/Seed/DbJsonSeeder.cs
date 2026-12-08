using System.Globalization;
using System.Text.Json;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Mdms.Data.Seed;

/// <summary>Password given to every seeded user (dev only). Hashed once by the caller.</summary>

public sealed record SeedPassword(byte[] Hash, byte[] Salt, int Iterations);

public static class DbJsonSeeder
{
    private sealed record ReadingRow(int MeterId, DateTimeOffset ReadAt, decimal RegisterKwh, decimal ConsumptionKwh);

    // Fail on a missing or null field instead of silently passing null on to the database.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    private static readonly Dictionary<string, (decimal Lat, decimal Lng)> Coordinates = new()
    {
        ["Mangalore"] = (12.914100m, 74.856000m),
        ["Udupi"] = (13.340900m, 74.742100m),
        ["Surathkal"] = (13.010800m, 74.794300m),
        ["Mulki"] = (13.090000m, 74.793000m),
        ["Padil"] = (12.880000m, 74.878000m),
        ["Bajpe"] = (12.979000m, 74.884000m),
    };

    /// <returns>False when the database already has data (nothing is changed).</returns>
    
    public static async Task<bool> SeedAsync(
        MdmsDbContext dbContext,
        string dbJsonPath,
        SeedPassword seedPassword,
        TimeProvider clock,
        CancellationToken cancellationToken = default)
    {
        if(await dbContext.Zones.AnyAsync(cancellationToken))
        {
            return false;
        }

        await using var file = File.OpenRead(dbJsonPath);
        var json = await JsonSerializer.DeserializeAsync<DbJson>(file, JsonOptions, cancellationToken)
        ?? throw new InvalidOperationException($"{dbJsonPath} is empty.");

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var zones = json.Zones.ToDictionary(z => z.Id, z =>
        {
            var (Lat, Lng) = Coordinates.GetValueOrDefault(z.Name);
            return new Zone
            {
                Name = z.Name,
                Location = z.Location,
                Pincode = z.Pincode,
                Description = z.Description,
                Latitude = Lat,
                Longitude = Lng,
                Status = z.Status,
            };
        });

        dbContext.Zones.AddRange(zones.Values);
        await dbContext.SaveChangesAsync(cancellationToken);
        var zoneIds = zones.ToDictionary(z => z.Key, z => z.Value.ZoneId);


        var users = json.Users.ToDictionary (u => u.Id, u => new User
        {
            Name = u.Name,
            Email = u.Email,
            Phone = u.Phone,
            Role = u.Role,
            ZoneId = u.ZoneId is null ? null : zoneIds[u.ZoneId],
            Status = u.Status,
            PasswordHash = seedPassword.Hash,
            Salt = seedPassword.Salt,
            KdfIterations = seedPassword.Iterations,
            CreatedAt = IstMidnightUtc(u.JoinedOn),
            PasswordChangedAt = IstMidnightUtc(u.JoinedOn),
        });

        dbContext.Users.AddRange(users.Values);
        await dbContext.SaveChangesAsync(cancellationToken);
        var userIds = users.ToDictionary(u => u.Key, u => u.Value.UserId);

        // Settings
        dbContext.ZoneSettings.AddRange(json.ZoneSettings.Select(s => new ZoneSettings
        {
            ZoneId = zoneIds[s.ZoneId],
            HighConsumptionKwh = s.Thresholds.HighConsumptionKwh,
            LowConsumptionKwh = s.Thresholds.LowConsumptionKwh,
            AbnormalReadingsPerDay = s.Thresholds.AbnormalReadingsPerDay,
            InactiveMeterHours = s.Thresholds.InactiveMeterHours,
            NotifyEmail = s.Channels.Email,
            NotifySms = s.Channels.Sms,
            NotifyInApp = s.Channels.InApp,
        }));
        dbContext.EnterpriseSettings.Add(new EnterpriseSettings { Settings = json.EnterpriseSettings.GetRawText() });

        // Bills
        var bills = json.Bills.ToDictionary(b => b.Id, b => new Bill
        {
            CustomerId = userIds[b.CustomerId],
            BillingMonth = DateOnly.ParseExact(b.Month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture),
            UnitsKwh = b.UnitsKwh,
            Amount = b.Amount,
            GeneratedOn = b.GeneratedOn,
            DueDate = b.DueDate,
            Status = b.Status,
            PaidOn = b.PaidOn,
        });
        dbContext.Bills.AddRange(bills.Values);

        var activatedAt = clock.GetUtcNow();
        var meters = json.Meters.ToDictionary(m => m.Id, m => new Meter
        {
            MeterNumber = m.Id,
            OwnerId = userIds[m.OwnerId],
            ZoneId = zoneIds[m.ZoneId],
            Address = m.Address,
            Status = m.Status,
            ActivatedAt = m.Status == MeterStatus.Active ? activatedAt : null,
            TariffCategory = m.TariffCategory,
            InstalledOn = m.InstalledDate,
        });
        dbContext.Meters.AddRange(meters.Values);

        // Meter ids are needed by alerts; bill and meter ids by readings and bill days (part 3).
        await dbContext.SaveChangesAsync(cancellationToken);
        var meterIds = meters.ToDictionary(m => m.Key, m => m.Value.MeterId);
        var billIds = bills.ToDictionary(b => b.Key, b => b.Value.BillId);

        // Alerts. db.json has no resolve time; the CHECK needs one for Resolved alerts.
        dbContext.Alerts.AddRange(json.Alerts.Select(a => new Alert
        {
            MeterId = meterIds[a.MeterId],
            Type = a.Type,
            Severity = a.Severity,
            Status = a.Status,
            Message = a.Message,
            CreatedAt = a.CreatedAt.ToUniversalTime(),
            ResolvedAt = a.Status == AlertStatus.Resolved ? a.CreatedAt.ToUniversalTime().AddHours(2) : null,
        }));

        // Notifications. db.json only has a read flag, so read ones get a read time an hour later.
        dbContext.Notifications.AddRange(json.Notifications.Select(n => new Notification
        {
            UserId = userIds[n.UserId],
            Type = n.Type,
            Title = n.Title,
            Message = n.Message,
            CreatedAt = n.CreatedAt.ToUniversalTime(),
            ReadAt = n.Read ? n.CreatedAt.ToUniversalTime().AddHours(1) : null,
        }));

        dbContext.AuditLogs.AddRange(json.AuditLogs.Select(l =>
        {
            // "User U-049" -> ("User", "U-049"); "Report" -> ("Report", null)
            var parts = l.Resource.Split(' ', 2);
            return new AuditLog
            {
                UserId = userIds[l.UserId],
                ZoneId = users[l.UserId].ZoneId,
                LoggedAt = l.Timestamp.ToUniversalTime(),
                ActionType = l.Action,
                ResourceType = parts[0],
                ResourceId = parts.Length > 1 ? parts[1] : null,
                Status = l.Status,
            };
        }));
        await dbContext.SaveChangesAsync(cancellationToken);

        List<ReadingRow> readings = new();
        var hourlyDays = json.HourlyReadings
            .Select(h => (h.MeterId, h.Date))
            .ToHashSet();
        foreach (var r in json.MeterReadings)
        {
            if (hourlyDays.Contains((r.MeterId, r.Date)))
            {
                continue;
            }

            readings.Add(new ReadingRow(
                meterIds[r.MeterId],
                IstMidnightUtc(r.Date),
                r.ReadingKwh,
                r.ConsumptionKwh));
        }
        var firstDaily = json.MeterReadings
            .GroupBy(r => r.MeterId)
            .ToDictionary(g => g.Key, g => g.Min(r => r.Date));

        foreach(var r in json.BillDays)
        {
            if (firstDaily.TryGetValue(r.MeterId, out var first) && r.Date >= first)
            {
                continue;
            }

            readings.Add(new ReadingRow(
                meterIds[r.MeterId],
                IstMidnightUtc(r.Date),
                r.ReadingKwh,
                r.ConsumptionKwh));
        }
        
        var dailyRegister = json.MeterReadings.ToDictionary(r => (r.MeterId, r.Date), r => r.ReadingKwh);

        foreach (var day in json.HourlyReadings.GroupBy(h => (h.MeterId, h.Date)))
        {
            var previousDay = (day.Key.MeterId, day.Key.Date.AddDays(-1));
            if (!dailyRegister.TryGetValue(previousDay, out decimal register))
            {
                throw new InvalidOperationException(
                    $"No daily reading for {day.Key.MeterId} on {previousDay.Item2} to start the hourly register from.");
            }

            foreach (var h in day.OrderBy(h => h.Hour))
            {
                register += h.ConsumptionKwh;
                int hour = int.Parse(h.Hour[..2], CultureInfo.InvariantCulture);
                readings.Add(new ReadingRow(
                    meterIds[h.MeterId], IstMidnightUtc(h.Date).AddHours(hour), register, h.ConsumptionKwh));
            }
        }

        // Bulk insert: one COPY per table instead of thousands of INSERTs (Prisma counts statements).
        var conn = (NpgsqlConnection)dbContext.Database.GetDbConnection();

        await using (var writer = await conn.BeginBinaryImportAsync(
            "COPY meter_readings (meter_id, read_at, register_kwh, consumption_kwh) FROM STDIN (FORMAT BINARY)",
            cancellationToken))
        {
            foreach (var r in readings)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(r.MeterId, NpgsqlDbType.Integer, cancellationToken);
                await writer.WriteAsync(r.ReadAt, NpgsqlDbType.TimestampTz, cancellationToken);
                await writer.WriteAsync(r.RegisterKwh, NpgsqlDbType.Numeric, cancellationToken);
                await writer.WriteAsync(r.ConsumptionKwh, NpgsqlDbType.Numeric, cancellationToken);
            }
            await writer.CompleteAsync(cancellationToken);
        }

        await using(var writer = await conn.BeginBinaryImportAsync(
            "COPY bill_days (bill_id, meter_id, day, reading_kwh, consumption_kwh, cost) FROM STDIN (FORMAT BINARY)",
            cancellationToken))
        {
            foreach (var d in json.BillDays)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(billIds[d.BillId], NpgsqlDbType.Integer, cancellationToken);
                await writer.WriteAsync(meterIds[d.MeterId], NpgsqlDbType.Integer, cancellationToken);
                await writer.WriteAsync(d.Date, NpgsqlDbType.Date, cancellationToken);
                await writer.WriteAsync(d.ReadingKwh, NpgsqlDbType.Numeric, cancellationToken);
                await writer.WriteAsync(d.ConsumptionKwh, NpgsqlDbType.Numeric, cancellationToken);
                await writer.WriteAsync(d.Cost, NpgsqlDbType.Numeric, cancellationToken);
            }
            await writer.CompleteAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return true;
    }


}
