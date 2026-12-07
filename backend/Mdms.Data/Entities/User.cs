namespace Mdms.Data.Entities;

public class User
{
    public int UserId { get; set; }
    public string Name { get; set; } = null!;

    /// <summary>Stored lower-case (enforced by a CHECK); normalise before saving or querying.</summary>
    public string Email { get; set; } = null!;

    public string? Phone { get; set; }
    public string Role { get; set; } = null!;

    /// <summary>Null only for enterprise users.</summary>
    public int? ZoneId { get; set; }

    public string Status { get; set; } = ActiveStatus.Active;

    // PBKDF2 output; see Mdms.Security.Passwords.
    public byte[] PasswordHash { get; set; } = null!;
    public byte[] Salt { get; set; } = null!;
    public int KdfIterations { get; set; }

    public int FailedLogins { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset PasswordChangedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }

    /// <summary>Profile and notification preferences as JSON (jsonb).</summary>
    public string Settings { get; set; } = "{}";

    public Zone? Zone { get; set; }
    public ICollection<Meter> Meters { get; set; } = [];
    public ICollection<Bill> Bills { get; set; } = [];
    public ICollection<Notification> Notifications { get; set; } = [];
    public ICollection<PasswordHistory> PasswordHistory { get; set; } = [];
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = [];
    public ICollection<RefreshToken> RefreshTokens {get; set;} = [];
}
