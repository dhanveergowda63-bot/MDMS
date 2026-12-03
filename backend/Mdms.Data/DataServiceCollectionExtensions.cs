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
                $"ConnectionStrings:{ConnectionStringName} is not set. Put ConnectionStrings__Mdms in the repo-root .env (see .env.example) or in user-secrets.");

        connectionString = MdmsConnectionString.Normalize(connectionString);
        services.AddDbContext<MdmsDbContext>(options => Configure(options, connectionString));
        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
