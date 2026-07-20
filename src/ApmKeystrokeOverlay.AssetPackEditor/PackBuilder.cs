using ApmKeystrokeOverlay.Actors;
using SkiaSharp;

namespace ApmKeystrokeOverlay.AssetPackEditor;

/// <summary>
/// Packs one row per state (frames left-to-right within the row) into a single spritesheet PNG,
/// matching exactly what OverlayRenderer expects — see 02_plan.md feasibility table ("Custom asset
/// = tek bir spritesheet"). A small gap between frames avoids sampling bleed at crop-rect edges.
/// </summary>
public static class PackBuilder
{
    private const int Gap = 2;

    public static (SKBitmap Sheet, AssetPackManifest Manifest) Build(string packName, IReadOnlyList<EditableState> states)
    {
        var rowHeights = new int[states.Count];
        var rowWidths = new int[states.Count];

        for (int i = 0; i < states.Count; i++)
        {
            var state = states[i];
            rowWidths[i] = state.Frames.Sum(f => f.SourceWidth) + Gap * Math.Max(0, state.Frames.Count - 1);
            rowHeights[i] = state.Frames.Count > 0 ? state.Frames.Max(f => f.SourceHeight) : 0;
        }

        int sheetWidth = Math.Max(1, rowWidths.DefaultIfEmpty(0).Max());
        int sheetHeight = rowHeights.Sum() + Gap * Math.Max(0, states.Count - 1);
        sheetHeight = Math.Max(1, sheetHeight);

        var sheet = new SKBitmap(sheetWidth, sheetHeight);
        using var canvas = new SKCanvas(sheet);
        canvas.Clear(SKColors.Transparent);

        var manifest = new AssetPackManifest { Name = packName };

        int cursorY = 0;
        for (int i = 0; i < states.Count; i++)
        {
            var editableState = states[i];
            var stateDef = new ActorStateDefinition { Name = editableState.Name };

            int cursorX = 0;
            foreach (var frame in editableState.Frames)
            {
                using var bitmap = SKBitmap.Decode(frame.SourcePath);
                if (bitmap is not null)
                {
                    canvas.DrawBitmap(bitmap, cursorX, cursorY);
                }

                stateDef.Frames.Add(new SpriteFrame
                {
                    X = cursorX,
                    Y = cursorY,
                    Width = frame.SourceWidth,
                    Height = frame.SourceHeight,
                    DurationMs = frame.DurationMs,
                });

                cursorX += frame.SourceWidth + Gap;
            }

            manifest.States.Add(stateDef);
            cursorY += rowHeights[i] + Gap;
        }

        return (sheet, manifest);
    }
}
