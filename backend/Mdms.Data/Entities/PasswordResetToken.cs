namespace Mdms.Data.Entities;

/// <summary>Only the SHA-256 of the token is stored; the raw token goes out by email.</summary>
public class PasswordResetToken
{
    public int TokenId { get; set; }
    public int UserId { get; set; }
    public byte[] TokenHash { get; set; } = null!;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
