namespace Mdms.Data.Entities;

public class AutomaticAlertOccurrence
{
    public int MeterId { get; set; }
    public string AlertType { get; set; } = null!;
    public string OccurrenceKey { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}
