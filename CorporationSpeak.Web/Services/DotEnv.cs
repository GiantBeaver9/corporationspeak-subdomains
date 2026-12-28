namespace CorporateSpeak.Services;

/// <summary>
/// Minimal ".env" loader. Parses KEY=VALUE lines and feeds them into the
/// configuration so secrets can live in a file that is never committed.
/// Nested config keys use the standard "Section__Key" (double underscore) convention,
/// e.g. Llm__GeminiApiKey=... maps to configuration "Llm:GeminiApiKey".
/// </summary>
public static class DotEnv
{
    public static void Load(string path, IConfigurationBuilder configuration)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            // Allow an optional "export " prefix.
            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line[7..].TrimStart();
            }

            var idx = line.IndexOf('=');
            if (idx <= 0)
            {
                continue;
            }

            var key = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim();

            // Strip surrounding quotes if present.
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            // Normalise double-underscore to the configuration section separator.
            key = key.Replace("__", ":");
            values[key] = value;
        }

        if (values.Count > 0)
        {
            configuration.AddInMemoryCollection(values);
        }
    }
}
