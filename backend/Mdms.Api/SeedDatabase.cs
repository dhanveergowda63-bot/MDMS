using Mdms.Data;
using Mdms.Data.Seed;
using Mdms.Security.Passwords;

internal static class SeedDatabase
{
    public static async Task RunAsync(WebApplication app)
    {
        if(!app.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("--seed is only allowed in Development.");
        }
        string password = app.Configuration["Seed:DevPassword"]
        ?? throw new InvalidOperationException("Set Seed:DevPassword in user-secrets.");
        string path = app.Configuration["Seed:DbJsonPath"]?? "../../web-react/db.json";

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var hash = hasher.Hash(password);
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        bool seeded = await DbJsonSeeder.SeedAsync(db, path, new SeedPassword(hash.Hash, hash.Salt, hash.Iterations), clock);
        app.Logger.LogInformation(seeded ? "Seed done." : "Database already has data; seed skipped.");
    }
}
