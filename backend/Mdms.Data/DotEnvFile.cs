namespace Mdms.Data;

/// <summary>
/// Loads KEY=VALUE lines from the repo-root .env (git-ignored) into environment variables, so the API,
/// dotnet ef and docker-compose all read the same file. Variables that are already set win.
/// </summary>
public static class DotEnvFile
{
    public static void Load(string? startDirectory = null)
    {
        string? path = Find(startDirectory ?? Directory.GetCurrentDirectory());
        if (path is null) return;

        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;

            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
                value = value[1..^1];

            // Empty values (as in .env.example) must not hide user-secrets.
            if (value.Length == 0 || Environment.GetEnvironmentVariable(key) is not null) continue;
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    // Walks up from the start directory (backend/Mdms.Api, bin/..., etc.) to the first .env.
    private static string? Find(string directory)
    {
        for (var dir = new DirectoryInfo(directory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, ".env");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }
}
