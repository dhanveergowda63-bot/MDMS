using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.HasKey(u => u.UserId);

        // Emails are stored lower-case (CHECK below), so a plain unique index is case-insensitive.
        b.HasIndex(u => u.Email).IsUnique();

        // At most one zone admin per zone.
        b.HasIndex(u => u.ZoneId)
            .IsUnique()
            .HasFilter("role = 'zone_admin'")
            .HasDatabaseName("ux_users_one_admin_per_zone");

        // Zone user lists; the filtered index above only covers admins.
        b.HasIndex(u => new { u.ZoneId, u.Role });

        b.Property(u => u.Status).HasDefaultValue(ActiveStatus.Active);
        b.Property(u => u.FailedLogins).HasDefaultValue(0);
        b.Property(u => u.PasswordChangedAt).HasDefaultValueSql("now()");
        b.Property(u => u.CreatedAt).HasDefaultValueSql("now()");
        b.Property(u => u.Settings).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");

        b.HasOne(u => u.Zone).WithMany(z => z.Users).HasForeignKey(u => u.ZoneId);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_users_role", Sql.In("role", RoleValues.All));
            t.HasCheckConstraint("ck_users_status", Sql.In("status", ActiveStatus.All));
            t.HasCheckConstraint("ck_users_zone_by_role", "(role = 'enterprise') = (zone_id IS NULL)");
            t.HasCheckConstraint("ck_users_email_lower", "email = lower(email)");
            t.HasCheckConstraint("ck_users_failed_logins", "failed_logins >= 0");
            t.HasCheckConstraint("ck_users_kdf", "kdf_iterations > 0 AND octet_length(salt) >= 16 AND octet_length(password_hash) = 32");
        });
    }
}
