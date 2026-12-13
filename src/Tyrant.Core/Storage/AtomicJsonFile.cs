using System.Text.Json;

namespace Tyrant.Core.Storage;

/// <summary>Reads and writes small JSON files safely. Writes go to a temp file then replace the target.</summary>
public static class AtomicJsonFile
{
    private static readonly object Gate = new();

    /// <summary>
    /// Returns null when the file is missing. A file that cannot be parsed is renamed with a .bad suffix,
    /// null is returned and <paramref name="notice"/> explains what happened.
    /// </summary>
    public static T? Read<T>(string path, out string? notice) where T : class
    {
        notice = null;
        lock (Gate)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var stream = File.OpenRead(path);
                return JsonSerializer.Deserialize<T>(stream, JsonDefaults.Read);
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                notice = Quarantine(path, ex.Message);
                return null;
            }
        }
    }

    public static void Write<T>(string path, T value)
    {
        lock (Gate)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, JsonDefaults.Write));
            File.Move(temp, path, overwrite: true);
        }
    }

    private static string Quarantine(string path, string reason)
    {
        var bad = path + ".bad";
        try
        {
            File.Move(path, bad, overwrite: true);
        }
        catch (IOException)
        {
            // If it cannot be moved we still carry on with empty data.
        }
        return $"{Path.GetFileName(path)} could not be read ({reason}) and was moved aside as {Path.GetFileName(bad)}.";
    }
}
