using System.Globalization;
using Mdms.Contracts.Readings;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Worker.MeterCommands;

internal sealed record CommandOutcome(bool Succeeded, string Result);

internal interface IMeterCommandHandler
{
    Task<CommandOutcome> ExecuteAsync(CommandSnapshot command, CancellationToken ct);
}

internal sealed class MeterCommandHandlers(MdmsDbContext db) : IMeterCommandHandler
{
    public async Task<CommandOutcome> ExecuteAsync(CommandSnapshot command, CancellationToken ct)
    {
        var eligible = db.Meters.AsNoTracking().Where(m => m.MeterId == command.MeterId &&
            m.Status == MeterStatus.Active && (command.ZoneId == null || m.ZoneId == command.ZoneId));

        return command.CommandType switch
        {
            CommandType.Ping => await eligible.AnyAsync(ct)
                ? new(true, "Reachable (simulated).")
                : new(false, "Unreachable (simulated). The meter is missing, inactive, or outside the request zone."),
            CommandType.LatestReading => await LatestReadingAsync(eligible, ct),
            _ => new(false, "Unsupported meter command."),
        };
    }

    private static async Task<CommandOutcome> LatestReadingAsync(IQueryable<Meter> eligible, CancellationToken ct)
    {
        var meter = await eligible.Select(m => new
        {
            Reading = m.Readings.OrderByDescending(r => r.ReadAt)
                .Select(r => new LatestReadingDto(r.ReadingId, r.ReadAt, r.RegisterKwh, r.ConsumptionKwh))
                .FirstOrDefault(),
        }).SingleOrDefaultAsync(ct);

        if (meter is null) return new(false, "The meter is missing, inactive, or outside the request zone.");
        if (meter.Reading is not { } reading) return new(false, "No readings are available for this meter.");

        return new(true, string.Create(CultureInfo.InvariantCulture,
            $"Reading at {reading.ReadAt.ToUniversalTime():O}. Register {reading.RegisterKwh} kWh. Interval consumption {reading.ConsumptionKwh} kWh."));
    }
}
