using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.HasKey(p => p.PaymentId);
        b.Property(p => p.Amount).HasPrecision(10, 2);
        b.Property(p => p.Method).HasMaxLength(20);
        b.Property(p => p.Status).HasMaxLength(20);
        b.Property(p => p.TransactionId).HasMaxLength(40);
        b.Property(p => p.IdempotencyKey).HasMaxLength(64);
        b.Property(p => p.FailureReason).HasMaxLength(200);
        b.Property(p => p.CreatedAt).HasDefaultValueSql("now()");

        b.HasOne(p => p.Bill).WithMany().HasForeignKey(p => p.BillId);
        b.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId);

        // No double payment: at most one successful payment per bill.
        b.HasIndex(p => p.BillId)
            .IsUnique()
            .HasFilter("status = 'Success'")
            .HasDatabaseName("ux_payments_one_success_per_bill");

        // The same Pay click sent twice is the same payment.
        b.HasIndex(p => new { p.CustomerId, p.IdempotencyKey }).IsUnique();

        // Payment history: WHERE customer_id = @me ORDER BY created_at DESC.
        b.HasIndex(p => new { p.CustomerId, p.CreatedAt }).IsDescending(false, true);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_payments_method", Sql.In("method", PaymentMethod.All));
            t.HasCheckConstraint("ck_payments_status", Sql.In("status", PaymentStatus.All));
            t.HasCheckConstraint("ck_payments_amount", "amount > 0");
        });
    }
}