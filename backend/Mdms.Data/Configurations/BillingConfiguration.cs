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
        b.Property(x => x.EnergyCharge).HasPrecision(10, 2);
        b.Property(x => x.FixedCharge).HasPrecision(10, 2);
        b.Property(x => x.TaxAmount).HasPrecision(10, 2);
        b.Property(x => x.LateFee).HasPrecision(10, 2).HasDefaultValue(0m);
        b.HasOne(x => x.Customer).WithMany(u => u.Bills).HasForeignKey(x => x.CustomerId);
        b.HasIndex(x => new { x.CustomerId, x.BillingMonth }).IsUnique();

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_bills_status", Sql.In("status", BillStatus.All));
            t.HasCheckConstraint("ck_bills_month_start", "extract(day from billing_month) = 1");
            t.HasCheckConstraint("ck_bills_amounts", "units_kwh >= 0 AND amount >= 0");
            t.HasCheckConstraint("ck_bills_due", "due_date >= generated_on");
            t.HasCheckConstraint("ck_bills_paid", "(status = 'Paid') = (paid_on IS NOT NULL)");
            t.HasCheckConstraint("ck_bills_late_fee", "late_fee >= 0");
            t.HasCheckConstraint("ck_bills_breakdown",
                "(energy_charge IS NULL AND fixed_charge IS NULL AND tax_amount IS NULL)"
                + " OR (energy_charge >= 0 AND fixed_charge >= 0 AND tax_amount >= 0)");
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

internal sealed class BillDayConfiguration : IEntityTypeConfiguration<BillDay>
{
    public void Configure(EntityTypeBuilder<BillDay> b)
    {
        b.HasKey(x => x.BillDayId);
        b.Property(x => x.ReadingKwh).HasPrecision(12, 3);
        b.Property(x => x.ConsumptionKwh).HasPrecision(10, 3);
        b.Property(x => x.Cost).HasPrecision(10, 2);
        b.HasOne(x => x.Bill).WithMany(bill => bill.Days).HasForeignKey(x => x.BillId);
        b.HasOne(x => x.Meter).WithMany().HasForeignKey(x => x.MeterId);
        b.HasIndex(x => new { x.BillId, x.MeterId, x.Day }).IsUnique();
        

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_bill_days_values", "reading_kwh >= 0 AND consumption_kwh >= 0 AND cost >= 0");
        });
    }
}