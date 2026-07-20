using System.Windows.Media.Imaging;

namespace ApmKeystrokeOverlay.AssetPackEditor;

/// <summary>
/// Editor-only working model (source image path, not yet packed into a sheet). Converted into the
/// real, shareable <see cref="Actors.SpriteFrame"/> (X/Y/W/H within the final packed sheet) only at
/// export time — see PackBuilder.
/// </summary>
public sealed class EditableFrame
{
    public required string SourcePath { get; init; }
    public required BitmapImage Preview { get; init; }
    public int SourceWidth { get; init; }
    public int SourceHeight { get; init; }
    public int DurationMs { get; set; } = 100;
}

public sealed class EditableState
{
    public string Name { get; set; } = "State";
    public List<EditableFrame> Frames { get; } = new();
}
