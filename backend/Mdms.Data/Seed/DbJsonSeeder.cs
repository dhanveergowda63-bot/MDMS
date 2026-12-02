using System.Text.Json;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Data.Seed;

/// <summary>Password given to every seeded user (dev only). Hashed once by the caller.</summary>

public sealed record SeedPassword(byte[] Hash, byte[] Salt, int Iterations);

// Fail on a missing or null field instead of silently passing null on to the database.


public static class DbJsonSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    private static readonly Dictionary<string, (decimal Lat, decimal Lng)> Coordinates = new()
    {
        ["Mangalore"] = (12.914100m, 74.856000m),
        ["Udupi"] = (13.340900m, 74.742100m),
        ["Surathkal"] = (13.010800m, 74.794300m),
        ["Mulki"] = (13.090000m, 74.793000m),
        ["Padil"] = (12.880000m, 74.878000m),
        ["Bajpe"] = (12.979000m, 74.884000m),
    };

    /// <returns>False when the database already has data (nothing is changed).</returns>
    
    public static async Task<bool> SeedAsync(
        MdmsDbContext dbContext,
        string dbJsonPath,
        SeedPassword seedPassword,
        CancellationToken cancellationToken = default)
    {
        if(await dbContext.Zones.AnyAsync(cancellationToken))
        {
            return false;
        }

        await using var file = File.OpenRead(dbJsonPath);
        var json = await JsonSerializer.DeserializeAsync<DbJson>(file, JsonOptions, cancellationToken)
        ?? throw new InvalidOperationException($"{dbJsonPath} is empty.");

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var zones = json.Zones.ToDictionary(z => z.Id, z =>
        {
            var (Lat, Lng) = Coordinates.GetValueOrDefault(z.Name);
            return new Zone
            {
                Name = z.Name,
                Location = z.Location,
                Pincode = z.Pincode,
                Description = z.Description,
                Latitude = Lat,
                Longitude = Lng,
                Status = z.Status,
            };
        });

        dbContext.Zones.AddRange(zones.Values);
        await dbContext.SaveChangesAsync(cancellationToken);
        var zoneIds = zones.ToDictionary(z => z.Key, z => z.Value.ZoneId);


        var users = json.Users.ToDictionary (u => u.Id, u => new User
        {
            Name = u.Name,
            Email = u.Email,
            Phone = u.Phone,
            Role = u.Role,
            ZoneId = u.ZoneId is null ? null : zoneIds[u.ZoneId],
            Status = u.Status,
            PasswordHash = seedPassword.Hash,
            Salt = seedPassword.Salt,
            KdfIterations = seedPassword.Iterations,
            CreatedAt = IstMidnightUtc(u.JoinedOn),
            PasswordChangedAt = IstMidnightUtc(u.JoinedOn),
        });

        dbContext.Users.AddRange(users.Values);
        await dbContext.SaveChangesAsync(cancellationToken);
        var userIds = users.ToDictionary(u => u.Key, u => u.Value.UserId);

        await tx.CommitAsync(cancellationToken);
        return true;
    }


}