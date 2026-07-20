using System.IO;
using System.Text.Json;

namespace ApmKeystrokeOverlay.Apm;

public static class ApmSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static ApmSettings LoadOrDefault(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = new ApmSettings();
            Save(defaults, path);
            return defaults;
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ApmSettings>(json, JsonOptions) ?? new ApmSettings();
    }

    public static void Save(ApmSettings settings, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }
}
