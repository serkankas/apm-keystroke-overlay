using System.IO;
using System.Text.Json;

namespace ApmKeystrokeOverlay.Actors;

public static class LayoutStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public static LayoutDefinition Load(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<LayoutDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException($"Layout file '{path}' deserialized to null.");
    }

    public static void Save(LayoutDefinition layout, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(layout, JsonOptions);
        File.WriteAllText(path, json);
    }
}
