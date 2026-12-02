using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Mdms.Data;

public static class DataServiceCollectionExtensions
{
    public const string ConnectionStringName = "Mdms";

    /// <summary>Registers MdmsDbContext on PostgreSQL with snake_case names. Needs ConnectionStrings:Mdms.</summary>
    public static IServiceCollection AddMdmsData(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is not set. Use dotnet user-secrets or the ConnectionStrings__Mdms env var.");

        services.AddDbContext<MdmsDbContext>(options => Configure(options, connectionString));
        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
