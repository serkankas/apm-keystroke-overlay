using System.IO;

namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// Named layout presets ("Sahne"/Scene) stored as separate JSON files under
/// <see cref="AppPaths.ScenesDir"/>, with one marked "active" (what the overlay currently renders).
/// Lets a user keep e.g. "Mascot", "Klavye", and "Mascot+Klavye+Logo" as separate, switchable setups
/// instead of hand-editing one shared layout every time — see 03_worklog.md scene request.
/// </summary>
public static class SceneManager
{
    public const string DefaultSceneName = "Mascot";

    public static string ScenePath(string sceneName) => Path.Combine(AppPaths.ScenesDir, $"{sceneName}.json");

    public static IReadOnlyList<string> ListSceneNames()
    {
        Directory.CreateDirectory(AppPaths.ScenesDir);
        return Directory.GetFiles(AppPaths.ScenesDir, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n is not null)
            .Select(n => n!)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string GetActiveSceneName()
    {
        if (File.Exists(AppPaths.ActiveSceneMarkerPath))
        {
            var name = File.ReadAllText(AppPaths.ActiveSceneMarkerPath).Trim();
            if (name.Length > 0 && File.Exists(ScenePath(name)))
            {
                return name;
            }
        }
        return DefaultSceneName;
    }

    public static void SetActiveSceneName(string sceneName)
    {
        Directory.CreateDirectory(AppPaths.AppDataRoot);
        File.WriteAllText(AppPaths.ActiveSceneMarkerPath, sceneName);
    }

    public static LayoutDefinition LoadActiveScene() => LayoutStore.Load(ScenePath(GetActiveSceneName()));

    public static LayoutDefinition LoadScene(string sceneName) => LayoutStore.Load(ScenePath(sceneName));

    /// <summary>Saves <paramref name="layout"/> under <paramref name="sceneName"/> and makes it the active scene.</summary>
    public static void SaveAsScene(LayoutDefinition layout, string sceneName)
    {
        layout.Name = sceneName;
        LayoutStore.Save(layout, ScenePath(sceneName));
        SetActiveSceneName(sceneName);
    }

    /// <summary>Deletes a scene file. If it was the active scene, another remaining one becomes active.</summary>
    public static void DeleteScene(string sceneName)
    {
        var path = ScenePath(sceneName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        if (GetActiveSceneName() == sceneName)
        {
            var remaining = ListSceneNames();
            SetActiveSceneName(remaining.Count > 0 ? remaining[0] : DefaultSceneName);
        }
    }
}
