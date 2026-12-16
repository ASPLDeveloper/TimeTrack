internal static class EnvironmentFileLoader
{
    public static void Load()
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (!string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), ".env"),
            Path.Combine(AppContext.BaseDirectory, ".env")
        };

        var envFile = candidates
            .Concat(FindParentDirectories(Directory.GetCurrentDirectory()).Select(directory => Path.Combine(directory, ".env")))
            .Concat(FindParentDirectories(AppContext.BaseDirectory).Select(directory => Path.Combine(directory, ".env")))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(File.Exists);

        if (envFile is null)
        {
            return;
        }

        foreach (var line in File.ReadAllLines(envFile))
        {
            var entry = line.Trim();
            if (entry.Length == 0 || entry.StartsWith('#'))
            {
                continue;
            }

            if (entry.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                entry = entry[7..].TrimStart();
            }

            var separator = entry.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = entry[..separator].Trim();
            var value = TrimMatchingQuotes(entry[(separator + 1)..].Trim());

            if (!string.IsNullOrEmpty(key) && Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    private static IEnumerable<string> FindParentDirectories(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null)
        {
            yield return directory.FullName;
            directory = directory.Parent;
        }
    }

    private static string TrimMatchingQuotes(string value)
    {
        if (value.Length >= 2)
        {
            var quote = value[0];
            if ((quote == '\'' || quote == '"') && value[^1] == quote)
            {
                return value[1..^1];
            }
        }

        return value;
    }
}
