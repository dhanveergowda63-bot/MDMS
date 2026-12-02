namespace Mdms.Data.Entities;

/// <summary>Previous password hashes, used to block password reuse.</summary>
public class PasswordHistory
{
    public int PasswordId { get; set; }
    public int UserId { get; set; }
    public byte[] PasswordHash { get; set; } = null!;
    public byte[] Salt { get; set; } = null!;
    public int KdfIterations { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
