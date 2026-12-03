namespace Mdms.Contracts.Settings;

public sealed record PoliciesDto
{
    public int AutoLogoutMinutes { get; init; }
    public int AuditLogRetentionDays { get; init; }
}
