using Mdms.Web.Options;
using Microsoft.Extensions.Options;

namespace Mdms.Web.Services.ApiClient;

public static class ApiClientServiceCollectionExtensions
{
    /// <summary>
    /// Registers one typed HttpClient per API area. All of them use the base URL
    /// and timeout from "ApiSettings", so the address lives in one place.
    /// </summary>
    public static IServiceCollection AddMdmsApiClients(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ApiSettings>()
            .Bind(configuration.GetSection(ApiSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Every client sends the signed-in user's token.
        services.AddHttpContextAccessor();
        services.AddTransient<BearerTokenHandler>();

        Add<AuthApiClient>(services);
        Add<DashboardsApiClient>(services);
        Add<ProfileApiClient>(services);
        Add<ZonesApiClient>(services);
        Add<MetersApiClient>(services);
        Add<UsersApiClient>(services);
        Add<BillsApiClient>(services);
        Add<PaymentsApiClient>(services);
        Add<AlertsApiClient>(services);
        Add<MeterCommandsApiClient>(services);
        Add<NotificationsApiClient>(services);
        Add<AuditLogsApiClient>(services);
        Add<SettingsApiClient>(services);
        Add<ImportsApiClient>(services);
        return services;
    }

    private static void Add<TClient>(IServiceCollection services) where TClient : class =>
        services.AddHttpClient<TClient>((sp, client) =>
        {
            ApiSettings settings = sp.GetRequiredService<IOptions<ApiSettings>>().Value;
            client.BaseAddress = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds);
        }).AddHttpMessageHandler<BearerTokenHandler>();
}
