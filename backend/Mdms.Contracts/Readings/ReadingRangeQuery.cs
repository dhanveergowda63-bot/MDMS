using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Readings;

public sealed class ReadingRangeQuery
{
    [Required]
    public DateOnly? From {get;set;}
    [Required]
    public DateOnly? To {get;set;}
}