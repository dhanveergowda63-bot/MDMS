using Mdms.Contracts.Settings;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/zones/{id}/settings and /api/v1/enterprise-settings</summary>
public sealed class SettingsApiClient(HttpClient http, ILogger<SettingsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<ZoneSettingsDto> ZoneAsync(int zoneId, CancellationToken ct = default) =>
        GetAsync<ZoneSettingsDto>($"api/v1/zones/{zoneId}/settings", null, ct);

    public Task<EnterpriseSettingsDto> EnterpriseAsync(CancellationToken ct = default) =>
        GetAsync<EnterpriseSettingsDto>("api/v1/enterprise-settings", null, ct);
}
