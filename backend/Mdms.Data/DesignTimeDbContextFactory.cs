using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Mdms.Data;

/// <summary>
/// Used by dotnet ef. Reads ConnectionStrings__Mdms from the env or the repo-root .env; "migrations add" works without it,
/// "database update" needs it.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MdmsDbContext>
{
    public MdmsDbContext CreateDbContext(string[] args)
    {
        DotEnvFile.Load();
        string connectionString = MdmsConnectionString.Normalize(
            Environment.GetEnvironmentVariable("ConnectionStrings__Mdms")
            ?? "Host=localhost;Port=5432;Database=mdms;Username=mdms");

        var options = new DbContextOptionsBuilder<MdmsDbContext>();
        DataServiceCollectionExtensions.Configure(options, connectionString);
        return new MdmsDbContext(options.Options);
    }
}
