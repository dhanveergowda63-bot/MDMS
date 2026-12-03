using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Users;

/// <summary>
/// POST /api/v1/users/status: activate or deactivate one or many users. A zone admin changes customers
/// of their zone; the enterprise changes customers and zone admins (never enterprise accounts).
/// 200 with { updated }; 400 with field errors; 404 when any id is not a user the caller may change
/// (then nothing is changed). A deactivated user cannot sign in; a customer's meters stay.
/// </summary>
public sealed class ChangeCustomerStatusRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public List<int> UserIds { get; set; } = [];

    [Required]
    [RegularExpression("^(Active|Deactivated)$", ErrorMessage = "Status must be Active or Deactivated.")]
    public string Status { get; set; } = "";
}
