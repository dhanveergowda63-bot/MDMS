using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Auth;

public sealed class RefreshRequest
{
    [Required, MaxLength(64)]
    public string RefreshToken { get; set; } = string.Empty;
}