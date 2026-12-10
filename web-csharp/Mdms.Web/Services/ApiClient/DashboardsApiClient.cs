using Mdms.Contracts.Consumption;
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

    // Today's cumulative consumption (India day, five-minute windows) for the live charts.
    // The API takes the scope from the token: a customer's meters, a zone admin's zone, or everything.
    public Task<TodayConsumptionDto> TodayConsumptionAsync(CancellationToken ct) =>
        GetAsync<TodayConsumptionDto>("api/v1/dashboards/consumption/today", null, ct);

    public Task<TodayConsumptionByZoneDto> TodayConsumptionByZoneAsync(CancellationToken ct) =>
        GetAsync<TodayConsumptionByZoneDto>("api/v1/dashboards/consumption/today/by-zone", null, ct);

    public Task<TodayConsumptionDto> ZoneTodayConsumptionAsync(int zoneId, CancellationToken ct) =>
        GetAsync<TodayConsumptionDto>($"api/v1/dashboards/zone/{zoneId}/consumption/today", null, ct);
}
