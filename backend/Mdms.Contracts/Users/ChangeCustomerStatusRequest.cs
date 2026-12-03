using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Users;

/// <summary>
/// POST /api/v1/users/status (zone admin): activate or deactivate one or many customers of the caller's zone.
/// 200 with { updated }; 400 with field errors; 404 when any id is not a customer of the caller's zone
/// (then nothing is changed). A deactivated customer cannot sign in; their meters stay.
/// </summary>
public sealed class ChangeCustomerStatusRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public List<int> UserIds { get; set; } = [];

    [Required]
    [RegularExpression("^(Active|Deactivated)$", ErrorMessage = "Status must be Active or Deactivated.")]
    public string Status { get; set; } = "";
}
