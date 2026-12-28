using System.Text.Json;

namespace HomeTuner.Core.Storage;

/// <summary>Reads and writes small JSON files.</summary>
public static class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    /// <summary>Loads a file, or returns <paramref name="fallback"/> if it does not exist.</summary>
    /// <remarks>A damaged file is renamed to .bad so that it is not silently overwritten.</remarks>
    public static T Load<T>(string path, Func<T> fallback) where T : class
    {
        if (!File.Exists(path)) return fallback();
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback();
        }
        catch (JsonException)
        {
            File.Move(path, path + ".bad", overwrite: true);
            return fallback();
        }
    }

    /// <summary>Saves through a temporary file so a crash cannot leave half a file.</summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, overwrite: true);
    }
}
