namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// One frame's crop rectangle within a spritesheet, plus how long it's shown.
/// Shared between the main overlay app and the standalone Asset Pack Editor (see
/// ApmKeystrokeOverlay.AssetPackEditor) so a designer-exported pack's frame data is byte-for-byte
/// what the renderer expects — no translation step.
/// </summary>
public sealed class SpriteFrame
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int DurationMs { get; set; } = 100;
}
