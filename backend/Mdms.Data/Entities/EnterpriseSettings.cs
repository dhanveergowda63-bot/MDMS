namespace Mdms.Data.Entities;

/// <summary>Single row (Id is always 1) holding enterprise-wide settings as JSON.</summary>
public class EnterpriseSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string Settings { get; set; } = "{}";
}
