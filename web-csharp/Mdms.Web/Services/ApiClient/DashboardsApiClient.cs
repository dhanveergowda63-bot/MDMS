using Mdms.Contracts.Dashboards;

namespace Mdms.Web.Services.ApiClient;

public sealed class DashboardsApiClient(HttpClient http, ILogger<DashboardsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<ZoneDashboardDto> ZoneAsync(int zoneId, CancellationToken ct) =>
        GetAsync<ZoneDashboardDto>($"api/v1/dashboards/zone/{zoneId}", null, ct);

    public Task<IReadOnlyList<ZoneMeterAlertDto>> ZoneMeterAlertsAsync(int zoneId, CancellationToken ct) =>
        GetAsync<IReadOnlyList<ZoneMeterAlertDto>>($"api/v1/dashboards/zone/{zoneId}/meter-alerts", null, ct);

    public Task<EnterpriseDashboardDto> EnterpriseAsync(CancellationToken ct, bool includeConsumption = true) =>
        GetAsync<EnterpriseDashboardDto>("api/v1/dashboards/enterprise",
            includeConsumption ? null : new QueryParams().Add("includeConsumption", false), ct);
}
