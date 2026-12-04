using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Zones;

/// <summary>
/// POST /api/v1/zones/status (enterprise): activate or deactivate one or many zones.
/// 200 with { updated }; 400 with field errors; 404 when any id is not a zone (then nothing is changed).
/// Only the zone row changes: its meters and users keep their own status.
/// </summary>
public sealed class ChangeZoneStatusRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public List<int> ZoneIds { get; set; } = [];

    [Required]
    [RegularExpression("^(Active|Deactivated)$", ErrorMessage = "Status must be Active or Deactivated.")]
    public string Status { get; set; } = "";
}
