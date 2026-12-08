namespace Mdms.Data.Entities;

/// <summary>Only the SHA-256 of the token is stored; the raw token is given to the client at login and on refresh</summary>
public class RefreshToken
{
    public int RefreshTokenId { get; set; }
    public int UserId { get; set; }
    public byte[] TokenHash { get; set; } = null!;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid FamilyId {get;set;}
    public DateTimeOffset? RevokedAt {get;set;}
    public int? ReplacedById {get;set;}

    public User User { get; set; } = null!;
}
