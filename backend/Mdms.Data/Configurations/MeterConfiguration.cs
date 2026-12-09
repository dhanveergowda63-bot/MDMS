using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class MeterConfiguration : IEntityTypeConfiguration<Meter>
{
    public void Configure(EntityTypeBuilder<Meter> b)
    {
        b.HasKey(m => m.MeterId);
        b.HasIndex(m => m.MeterNumber).IsUnique();
        b.Property(m => m.Status).HasDefaultValue(MeterStatus.Pending);

        // The (owner_id, zone_id) -> users(user_id, zone_id) FK that keeps a meter in its owner's zone
        // is added with raw SQL in the initial migration: EF cannot use nullable users.zone_id as a key.
        b.HasOne(m => m.Owner).WithMany(u => u.Meters).HasForeignKey(m => m.OwnerId);
        b.HasOne(m => m.Zone).WithMany(z => z.Meters).HasForeignKey(m => m.ZoneId);
        b.HasIndex(m => new { m.ZoneId, m.Status });
        b.Property(m => m.Latitude).HasPrecision(9, 6);
        b.Property(m => m.Longitude).HasPrecision(9, 6);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_meters_status", Sql.In("status", MeterStatus.All));
            t.HasCheckConstraint("ck_meters_tariff", Sql.In("tariff_category", TariffCategory.All));
            t.HasCheckConstraint("ck_meters_latitude", "latitude BETWEEN -90 AND 90");
            t.HasCheckConstraint("ck_meters_longitude", "longitude BETWEEN -180 AND 180");
            t.HasCheckConstraint("ck_meters_coordinates", "(latitude IS NULL) = (longitude IS NULL)");
        });
    }
}

internal sealed class MeterReadingConfiguration : IEntityTypeConfiguration<MeterReading>
{
    public void Configure(EntityTypeBuilder<MeterReading> b)
    {
        b.HasKey(r => r.ReadingId);
        b.Property(r => r.RegisterKwh).HasPrecision(12, 3);
        b.Property(r => r.ConsumptionKwh).HasPrecision(10, 3);
        b.HasOne(r => r.Meter).WithMany(m => m.Readings).HasForeignKey(r => r.MeterId);
        b.Property(r => r.Source).HasMaxLength(20).HasDefaultValue(ReadingSource.SmartMeter);
        b.Property(r => r.Notes).HasMaxLength(500);

        // Also serves "readings of a meter in a time range".
        b.HasIndex(r => new { r.MeterId, r.ReadAt }).IsUnique();
        b.HasIndex(r => r.ReadAt);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_meter_readings_values", "register_kwh >= 0 AND consumption_kwh >= 0");
            t.HasCheckConstraint("ck_meter_readings_source", Sql.In("source", ReadingSource.All));
        });
    }
}

internal sealed class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> b)
    {
        b.HasKey(a => a.AlertId);
        b.Property(a => a.Status).HasDefaultValue(AlertStatus.Open);
        b.Property(a => a.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne(a => a.Meter).WithMany(m => m.Alerts).HasForeignKey(a => a.MeterId);
        b.Property(a => a.StatusChangeNote).HasMaxLength(500);
        b.Property(a => a.ObservedValue).HasPrecision(12, 3);
        b.Property(a => a.Threshold).HasPrecision(12, 3);
        // Keep the unfiltered meter index available for queries across all alerts.
        b.HasIndex(a => a.MeterId);
        b.HasIndex(a => new { a.Status, a.CreatedAt });
        b.HasIndex(a => new { a.MeterId, a.Type })
            .HasDatabaseName("ux_alerts_meter_type_unresolved")
            .IsUnique()
            .HasFilter($"status <> '{AlertStatus.Resolved}' AND {Sql.In("type", AlertType.Automatic)}");

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_alerts_severity", Sql.In("severity", AlertSeverity.All));
            t.HasCheckConstraint("ck_alerts_status", Sql.In("status", AlertStatus.All));
            t.HasCheckConstraint("ck_alerts_resolved", "(status = 'Resolved') = (resolved_at IS NOT NULL)");
        });
    }
}

internal sealed class AutomaticAlertOccurrenceConfiguration : IEntityTypeConfiguration<AutomaticAlertOccurrence>
{
    public void Configure(EntityTypeBuilder<AutomaticAlertOccurrence> b)
    {
        b.HasKey(o => new { o.MeterId, o.AlertType, o.OccurrenceKey });
        b.Property(o => o.AlertType).HasMaxLength(32);
        b.Property(o => o.OccurrenceKey).HasMaxLength(80);
        b.ToTable(t => t.HasCheckConstraint("ck_automatic_alert_occurrences_type", Sql.In("alert_type", AlertType.Automatic)));
    }
}
