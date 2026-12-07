using Mdms.Contracts.Readings;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Readings;

public sealed class SimulatorMeterQueries(MdmsDbContext db)
{
    public async Task<SimulatorMetersPage> GetAsync(SimulatorMetersQuery query, CancellationToken ct)
    {
        var meters = db.Meters.AsNoTracking()
            .Where(meter => meter.Status == MeterStatus.Active && meter.MeterId > query.AfterMeterId);
        if (query.MeterId.Length > 0 || query.MeterNumber.Length > 0)
        {
            var numbers = query.MeterNumber.Select(number => number.Trim().ToUpperInvariant()).ToArray();
            meters = meters.Where(meter => query.MeterId.Contains(meter.MeterId) || numbers.Contains(meter.MeterNumber));
        }

        // The (meter_id, read_at) index supports both latest-reading lookups in this statement.
        var page = await meters.OrderBy(meter => meter.MeterId)
            .Take(query.Limit + 1)
            .Select(meter => new SimulatorMeter(
                meter.MeterId,
                meter.MeterNumber,
                meter.TariffCategory,
                meter.Readings.OrderByDescending(reading => reading.ReadAt).Select(reading => (decimal?)reading.RegisterKwh).FirstOrDefault(),
                meter.Readings.OrderByDescending(reading => reading.ReadAt).Select(reading => (DateTimeOffset?)reading.ReadAt).FirstOrDefault()))
            .ToListAsync(ct);

        int? nextAfterMeterId = null;
        if (page.Count > query.Limit)
        {
            page.RemoveAt(query.Limit);
            nextAfterMeterId = page[^1].MeterId;
        }
        return new(page, nextAfterMeterId);
    }
}
