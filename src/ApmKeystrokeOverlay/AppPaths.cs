using System.IO;

namespace ApmKeystrokeOverlay;

/// <summary>Central place for the on-disk locations the app reads/writes at runtime.</summary>
public static class AppPaths
{
    public static string AppDataRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ApmKeystrokeOverlay");

    public static string BuiltInAssetsDir { get; } = Path.Combine(AppDataRoot, "assets", "built-in");

    public static string ApmSettingsPath { get; } = Path.Combine(AppDataRoot, "apm-settings.json");

    /// <summary>
    /// Named layout presets ("Sahne"/Scene, OBS-style terminology since the user is an OBS user) —
    /// e.g. Mascot / Klavye / Mascot+Klavye+statik resim, switchable from the tray without reopening
    /// the editor. See 03_worklog.md "bu kullanıma Scene olarak eklemek lazım".
    /// </summary>
    public static string ScenesDir { get; } = Path.Combine(AppDataRoot, "scenes");

    public static string ActiveSceneMarkerPath { get; } = Path.Combine(AppDataRoot, "active-scene.txt");

    public static string DefaultMascotSpriteSheetPath { get; } = Path.Combine(BuiltInAssetsDir, "mascot.png");

    public static string DefaultKeycapSpriteSheetPath { get; } = Path.Combine(BuiltInAssetsDir, "keycap.png");
}
