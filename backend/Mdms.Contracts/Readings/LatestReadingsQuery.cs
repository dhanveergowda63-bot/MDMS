using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Readings;

public sealed class LatestReadingsQuery
{
    // Leave an explicitly blank cursor for validation rather than treating it as an initial request.
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    [MaxLength(32)]
    public string? Cursor { get; set; }

    [Range(1, 500)]
    public int Limit { get; set; } = 100;
}
