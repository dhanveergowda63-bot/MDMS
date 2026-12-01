using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> b)
    {
        b.HasKey(z => z.ZoneId);
        b.HasIndex(z => z.Name).IsUnique();

        b.Property(z => z.Pincode).HasColumnType("char(6)");
        b.Property(z => z.Latitude).HasPrecision(9, 6);
        b.Property(z => z.Longitude).HasPrecision(9, 6);
        b.Property(z => z.Status).HasDefaultValue(ActiveStatus.Active);
        b.Property(z => z.CreatedAt).HasDefaultValueSql("now()");

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_zones_status", Sql.In("status", ActiveStatus.All));
            t.HasCheckConstraint("ck_zones_pincode", "pincode ~ '^[0-9]{6}$'");
            t.HasCheckConstraint("ck_zones_latitude", "latitude BETWEEN -90 AND 90");
            t.HasCheckConstraint("ck_zones_longitude", "longitude BETWEEN -180 AND 180");
        });
    }
}
