using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class ZoneSettingsConfiguration : IEntityTypeConfiguration<ZoneSettings>
{
    public void Configure(EntityTypeBuilder<ZoneSettings> b)
    {
        b.HasKey(s => s.ZoneId);
        b.Property(s => s.ZoneId).ValueGeneratedNever();
        b.Property(s => s.HighConsumptionKwh).HasPrecision(8, 2);
        b.Property(s => s.LowConsumptionKwh).HasPrecision(8, 2);
        b.HasOne(s => s.Zone).WithOne(z => z.Settings).HasForeignKey<ZoneSettings>(s => s.ZoneId);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_zone_settings_thresholds", "low_consumption_kwh >= 0 AND low_consumption_kwh < high_consumption_kwh");
            t.HasCheckConstraint("ck_zone_settings_counts", "abnormal_readings_per_day > 0 AND inactive_meter_hours > 0");
        });
    }
}

internal sealed class EnterpriseSettingsConfiguration : IEntityTypeConfiguration<EnterpriseSettings>
{
    public void Configure(EntityTypeBuilder<EnterpriseSettings> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Settings).HasColumnType("jsonb");
        b.ToTable(t => t.HasCheckConstraint("ck_enterprise_settings_single_row", "id = 1"));
    }
}
