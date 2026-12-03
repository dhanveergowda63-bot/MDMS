using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Meters;

/// <summary>
/// POST /api/v1/meters/status: activate or deactivate one or many meters
/// (zone admin: meters of the caller's zone; enterprise: any meter).
/// 200 with { updated }; 400 with field errors; 404 when any id is not a meter the caller may change
/// (then nothing is changed).
/// </summary>
public sealed class ChangeMeterStatusRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public List<int> MeterIds { get; set; } = [];

    // "Pending" is only the state of a new meter, it cannot be set by hand.
    [Required]
    [RegularExpression("^(Active|Deactivated)$", ErrorMessage = "Status must be Active or Deactivated.")]
    public string Status { get; set; } = "";
}
