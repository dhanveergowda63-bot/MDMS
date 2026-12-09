using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class MeterCommandConfiguration : IEntityTypeConfiguration<MeterCommand>
{
    public void Configure(EntityTypeBuilder<MeterCommand> b)
    {
        b.HasKey(c => c.MeterCommandId);
        b.Property(c => c.Status).HasMaxLength(20);
        b.Property(c => c.Result).HasMaxLength(500);
        b.Property(c => c.CreatedAt).HasDefaultValueSql("now()");

        b.HasOne(c => c.Meter).WithMany().HasForeignKey(c => c.MeterId);

        // A meter is in a request only once; this index also serves "commands of request X".
        b.HasIndex(c => new { c.BulkCommandRequestId, c.MeterId }).IsUnique();

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_meter_commands_status", Sql.In("status", CommandStatus.All));
            t.HasCheckConstraint("ck_meter_commands_attempts", "attempts >= 0");
        });
    }
}