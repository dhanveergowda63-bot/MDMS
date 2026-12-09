using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class BulkCommandRequestConfiguration : IEntityTypeConfiguration<BulkCommandRequest>
{
    public void Configure(EntityTypeBuilder<BulkCommandRequest> b)
    {
        b.HasKey(r => r.BulkCommandRequestId);
        b.Property(r => r.CommandType).HasMaxLength(20);
        b.Property(r => r.CreatedAt).HasDefaultValueSql("now()");

        b.HasOne(r => r.RequestedByUser).WithMany().HasForeignKey(r => r.RequestedBy);
        b.HasOne(r => r.Zone).WithMany().HasForeignKey(r => r.ZoneId);
        b.HasMany(r => r.Commands).WithOne(c => c.Request).HasForeignKey(c => c.BulkCommandRequestId);

        // Request list: newest first.
        b.HasIndex(r => r.CreatedAt).IsDescending();

        b.ToTable(t => t.HasCheckConstraint("ck_bulk_command_requests_type", Sql.In("command_type", CommandType.All)));
    }
}