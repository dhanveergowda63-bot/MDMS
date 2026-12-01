using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.HasKey(a => a.LogId);
        b.Property(a => a.LoggedAt).HasDefaultValueSql("now()");
        b.Property(a => a.DetailsJson).HasColumnType("jsonb");
        b.Property(a => a.IpAddress).HasColumnType("inet");

        b.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId);
        b.HasOne(a => a.Zone).WithMany().HasForeignKey(a => a.ZoneId);

        // Zone admin view: WHERE zone_id = @zone ORDER BY logged_at DESC.
        b.HasIndex(a => new { a.ZoneId, a.LoggedAt }).IsDescending(false, true);
        // Enterprise view: all rows, newest first.
        b.HasIndex(a => a.LoggedAt).IsDescending();

        b.ToTable(t => t.HasCheckConstraint("ck_audit_logs_status", Sql.In("status", AuditStatus.All)));
    }
}
