using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class BillConfiguration : IEntityTypeConfiguration<Bill>
{
    public void Configure(EntityTypeBuilder<Bill> b)
    {
        b.HasKey(x => x.BillId);
        b.Property(x => x.UnitsKwh).HasPrecision(10, 2);
        b.Property(x => x.Amount).HasPrecision(10, 2);
        b.HasOne(x => x.Customer).WithMany(u => u.Bills).HasForeignKey(x => x.CustomerId);
        b.HasIndex(x => new { x.CustomerId, x.BillingMonth }).IsUnique();

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_bills_status", Sql.In("status", BillStatus.All));
            t.HasCheckConstraint("ck_bills_month_start", "extract(day from billing_month) = 1");
            t.HasCheckConstraint("ck_bills_amounts", "units_kwh >= 0 AND amount >= 0");
            t.HasCheckConstraint("ck_bills_due", "due_date >= generated_on");
            t.HasCheckConstraint("ck_bills_paid", "(status = 'Paid') = (paid_on IS NOT NULL)");
        });
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.HasKey(n => n.NotificationId);
        b.Property(n => n.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne(n => n.User).WithMany(u => u.Notifications).HasForeignKey(n => n.UserId);
        b.HasIndex(n => new { n.UserId, n.CreatedAt }).IsDescending(false, true);
    }
}
