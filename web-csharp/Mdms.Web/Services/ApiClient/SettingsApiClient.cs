using Mdms.Contracts.Settings;

namespace Mdms.Web.Services.ApiClient;

/// <summary>/api/v1/zones/{id}/settings and /api/v1/enterprise-settings (read and save).</summary>
public sealed class SettingsApiClient(HttpClient http, ILogger<SettingsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<ZoneSettingsDto> ZoneAsync(int zoneId, CancellationToken ct = default) =>
        GetAsync<ZoneSettingsDto>($"api/v1/zones/{zoneId}/settings", null, ct);

    public Task<EnterpriseSettingsDto> EnterpriseAsync(CancellationToken ct = default) =>
        GetAsync<EnterpriseSettingsDto>("api/v1/enterprise-settings", null, ct);

    public Task<ZoneSettingsDto> SaveZoneAsync(int zoneId, UpdateZoneSettingsRequest request, CancellationToken ct = default) =>
        PutAsync<ZoneSettingsDto>($"api/v1/zones/{zoneId}/settings", request, ct);

    public Task<EnterpriseSettingsDto> SaveEnterpriseAsync(UpdateEnterpriseSettingsRequest request, CancellationToken ct = default) =>
        PutAsync<EnterpriseSettingsDto>("api/v1/enterprise-settings", request, ct);
}
