using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Mdms.Data.Configurations;

internal sealed class PasswordHistoryConfiguration : IEntityTypeConfiguration<PasswordHistory>
{
    public void Configure(EntityTypeBuilder<PasswordHistory> b)
    {
        b.HasKey(p => p.PasswordId);
        b.Property(p => p.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne(p => p.User).WithMany(u => u.PasswordHistory).HasForeignKey(p => p.UserId);
        b.HasIndex(p => new { p.UserId, p.CreatedAt }).IsDescending(false, true);
    }
}

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> b)
    {
        b.HasKey(t => t.TokenId);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.Property(t => t.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne(t => t.User).WithMany(u => u.PasswordResetTokens).HasForeignKey(t => t.UserId);

        b.ToTable(t =>
        {
            // SHA-256 output.
            t.HasCheckConstraint("ck_password_reset_tokens_hash", "octet_length(token_hash) = 32");
            t.HasCheckConstraint("ck_password_reset_tokens_expiry", "expires_at > created_at");
        });
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.HasKey(t => t.RefreshTokenId);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.Property(t => t.CreatedAt).HasDefaultValueSql("now()");
        b.HasIndex(t => t.FamilyId);

        b.ToTable(t =>
        {
            // SHA-256 output.
            t.HasCheckConstraint("ck_refresh_tokens_hash", "octet_length(token_hash) = 32");
            t.HasCheckConstraint("ck_refresh_tokens_expiry", "expires_at > created_at");
        });
    }
}
