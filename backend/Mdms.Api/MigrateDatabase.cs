using Mdms.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// dotnet Mdms.Api.dll --migrate: applies the EF Core migrations, then exits.
/// Used by the Docker container on start-up (its own database), so `dotnet ef` is not needed there.
/// Never run it against the shared database: only Alex applies shared migrations.
/// </summary>
internal static class MigrateDatabase
{
    public const string Flag = "--migrate";

    public static async Task RunAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
        await db.Database.MigrateAsync();
        app.Logger.LogInformation("Migrations applied.");
    }
}
