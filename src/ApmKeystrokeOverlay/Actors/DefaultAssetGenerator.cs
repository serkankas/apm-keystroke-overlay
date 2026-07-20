using System.IO;
using SkiaSharp;

namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// Generates the built-in free MVP asset programmatically (colored placeholder shapes) instead of
/// shipping a static PNG — see 02_plan.md task 10 / risk "gerçek sanat/asset eksikliği". Produces a
/// single 3-frame spritesheet (Calm / Annoyed / Rage) and a matching layout that drives it purely
/// from the APM aggregator's rolling value (mascot-mode, see 01_discussion.md Angry Bird example).
/// </summary>
public static class DefaultAssetGenerator
{
    private const int FrameSize = 128;

    public static void EnsureBuiltInAssetsExist()
    {
        Directory.CreateDirectory(AppPaths.BuiltInAssetsDir);

        if (!File.Exists(AppPaths.DefaultMascotSpriteSheetPath))
        {
            GenerateMascotSpriteSheet(AppPaths.DefaultMascotSpriteSheetPath);
        }

        if (!File.Exists(AppPaths.DefaultKeycapSpriteSheetPath))
        {
            GenerateKeycapSpriteSheet(AppPaths.DefaultKeycapSpriteSheetPath);
        }

        Directory.CreateDirectory(AppPaths.ScenesDir);
        if (SceneManager.ListSceneNames().Count == 0)
        {
            // Pre-Scenes builds (see 03_worklog.md) wrote a single layout.json directly under
            // AppDataRoot. Migrate it into the new "Mascot" scene instead of silently discarding
            // whatever the user had already set up (e.g. a manually added test key).
            var legacyLayoutPath = Path.Combine(AppPaths.AppDataRoot, "layout.json");
            var initialLayout = File.Exists(legacyLayoutPath) ? LayoutStore.Load(legacyLayoutPath) : BuildDefaultLayout();
            SceneManager.SaveAsScene(initialLayout, SceneManager.DefaultSceneName);
        }
    }

    /// <summary>
    /// A generic "key cap" placeholder (Up/Down, 2 frames) for testing InputEvent-triggered actors
    /// (NohBoard-style key visualizer / bongo-cat — see 01_discussion.md architecture) without
    /// needing real key-cap art yet.
    /// </summary>
    public const int KeycapFrameSize = 52;

    private static void GenerateKeycapSpriteSheet(string path)
    {
        using var bitmap = new SKBitmap(KeycapFrameSize * 2, KeycapFrameSize);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        DrawKeycap(canvas, frameIndex: 0, pressed: false);
        DrawKeycap(canvas, frameIndex: 1, pressed: true);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
    }

    private static void DrawKeycap(SKCanvas canvas, int frameIndex, bool pressed)
    {
        float originX = frameIndex * KeycapFrameSize;
        float pad = 10;
        var rect = new SKRect(originX + pad, pad, originX + KeycapFrameSize - pad, KeycapFrameSize - pad);
        if (pressed)
        {
            rect.Offset(0, 4); // sinks slightly to read as "pressed"
        }

        using var shadowPaint = new SKPaint { Color = new SKColor(0, 0, 0, 90), IsAntialias = true, Style = SKPaintStyle.Fill };
        if (!pressed)
        {
            var shadowRect = rect;
            shadowRect.Offset(0, 5);
            canvas.DrawRoundRect(shadowRect, 12, 12, shadowPaint);
        }

        var fillColor = pressed ? new SKColor(0x60, 0x7D, 0x8B) : new SKColor(0xEC, 0xEF, 0xF1);
        using var fillPaint = new SKPaint { Color = fillColor, IsAntialias = true, Style = SKPaintStyle.Fill };
        using var borderPaint = new SKPaint { Color = new SKColor(0x37, 0x47, 0x4F), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3 };

        canvas.DrawRoundRect(rect, 12, 12, fillPaint);
        canvas.DrawRoundRect(rect, 12, 12, borderPaint);
    }

    /// <summary>
    /// Builds an InputEvent-triggered "test key" actor using the generated keycap placeholder —
    /// lets the Layout Editor add a working key-visualizer actor in one click instead of manual
    /// spritesheet/state/trigger setup. See LayoutEditorWindow "Test Tuşu Ekle".
    /// </summary>
    public static ActorDefinition BuildTestKeyActor(string keyCode, double x, double y) => new()
    {
        // Readable Id instead of the default random GUID — with dozens of keys in the Actors list,
        // "Key_A"/"Key_Space" is identifiable, a GUID is not (bkz. 03_worklog.md: "kim ne bilecek
        // neyi silip neyi bırakacağını").
        Id = $"Key_{(keyCode.StartsWith("Vc") ? keyCode[2..] : keyCode)}",
        X = x,
        Y = y,
        Width = KeycapFrameSize,
        Height = KeycapFrameSize,
        SpriteSheetPath = "assets/built-in/keycap.png",
        States = new List<ActorStateDefinition>
        {
            new() { Name = "Up", Frames = new() { new SpriteFrame { X = 0, Y = 0, Width = KeycapFrameSize, Height = KeycapFrameSize, DurationMs = 100 } } },
            new() { Name = "Down", Frames = new() { new SpriteFrame { X = KeycapFrameSize, Y = 0, Width = KeycapFrameSize, Height = KeycapFrameSize, DurationMs = 100 } } },
        },
        Trigger = new TriggerDefinition
        {
            Type = TriggerType.InputEvent,
            KeyBindings = new() { new KeyBinding { Codes = new() { keyCode }, StateName = "Down" } },
            IdleState = "Up",
        },
    };

    /// <summary>
    /// Rough QWERTY layout (SharpHook "Vc"-prefixed key codes — see
    /// https://sharphook.tolik.io/articles/keycodes.html). Not pixel-accurate to a real keyboard;
    /// good enough as a one-click starting point that the user can then drag individual keys to
    /// adjust — see 03_worklog.md "hepsini tek tek eklemek uğraştırıcı" feedback.
    /// </summary>
    private static readonly (string Code, int Col, int Row)[] KeyboardLayoutKeys =
    {
        ("Vc1",1,0),("Vc2",2,0),("Vc3",3,0),("Vc4",4,0),("Vc5",5,0),("Vc6",6,0),("Vc7",7,0),("Vc8",8,0),("Vc9",9,0),("Vc0",10,0),("VcBackspace",11,0),
        ("VcTab",0,1),("VcQ",1,1),("VcW",2,1),("VcE",3,1),("VcR",4,1),("VcT",5,1),("VcY",6,1),("VcU",7,1),("VcI",8,1),("VcO",9,1),("VcP",10,1),
        ("VcA",1,2),("VcS",2,2),("VcD",3,2),("VcF",4,2),("VcG",5,2),("VcH",6,2),("VcJ",7,2),("VcK",8,2),("VcL",9,2),("VcEnter",10,2),
        ("VcLeftShift",0,3),("VcZ",1,3),("VcX",2,3),("VcC",3,3),("VcV",4,3),("VcB",5,3),("VcN",6,3),("VcM",7,3),
        ("VcLeftControl",0,4),("VcLeftAlt",1,4),("VcSpace",3,4),("VcRightAlt",8,4),
    };

    /// <summary>Generates one InputEvent actor per key in <see cref="KeyboardLayoutKeys"/>, grid-positioned from (originX, originY).</summary>
    public static List<ActorDefinition> BuildFullKeyboardActors(double originX, double originY)
    {
        const double colWidth = KeycapFrameSize + 8;
        const double rowHeight = KeycapFrameSize + 8;

        var actors = new List<ActorDefinition>();
        foreach (var (code, col, row) in KeyboardLayoutKeys)
        {
            var actor = BuildTestKeyActor(code, originX + col * colWidth, originY + row * rowHeight);
            if (code is "VcBackspace" or "VcEnter" or "VcLeftShift" or "VcSpace")
            {
                actor.Width = KeycapFrameSize * (code == "VcSpace" ? 4 : 1.6); // wide keys read better oversized
            }
            actors.Add(actor);
        }
        return actors;
    }

    private static void GenerateMascotSpriteSheet(string path)
    {
        using var bitmap = new SKBitmap(FrameSize * 3, FrameSize);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        DrawFace(canvas, frameIndex: 0, bodyColor: new SKColor(0x4C, 0xAF, 0x50), mood: Mood.Calm);
        DrawFace(canvas, frameIndex: 1, bodyColor: new SKColor(0xFF, 0xC1, 0x07), mood: Mood.Annoyed);
        DrawFace(canvas, frameIndex: 2, bodyColor: new SKColor(0xF4, 0x43, 0x36), mood: Mood.Rage);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
    }

    private enum Mood { Calm, Annoyed, Rage }

    private static void DrawFace(SKCanvas canvas, int frameIndex, SKColor bodyColor, Mood mood)
    {
        float originX = frameIndex * FrameSize;
        float cx = originX + FrameSize / 2f;
        float cy = FrameSize / 2f;
        float radius = FrameSize / 2f - 8;

        using var bodyPaint = new SKPaint { Color = bodyColor, IsAntialias = true, Style = SKPaintStyle.Fill };
        using var linePaint = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 4 };
        using var eyePaint = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Fill };

        if (mood == Mood.Rage)
        {
            using var flamePaint = new SKPaint { Color = new SKColor(0xFF, 0x98, 0x00), IsAntialias = true, Style = SKPaintStyle.Fill };
            using var flamePath = new SKPath();
            flamePath.MoveTo(cx - 18, cy - radius);
            flamePath.LineTo(cx, cy - radius - 26);
            flamePath.LineTo(cx + 18, cy - radius);
            flamePath.Close();
            canvas.DrawPath(flamePath, flamePaint);
        }

        canvas.DrawCircle(cx, cy, radius, bodyPaint);
        canvas.DrawCircle(cx, cy, radius, linePaint);

        float eyeOffsetX = radius * 0.4f;
        float eyeY = cy - radius * 0.15f;
        float eyeRadius = mood == Mood.Rage ? 7 : 5;
        canvas.DrawCircle(cx - eyeOffsetX, eyeY, eyeRadius, eyePaint);
        canvas.DrawCircle(cx + eyeOffsetX, eyeY, eyeRadius, eyePaint);

        var mouthRect = new SKRect(cx - radius * 0.4f, cy + radius * 0.05f, cx + radius * 0.4f, cy + radius * 0.45f);
        switch (mood)
        {
            case Mood.Calm:
                canvas.DrawArc(mouthRect, 10, 160, false, linePaint);
                break;
            case Mood.Annoyed:
                canvas.DrawLine(mouthRect.Left, mouthRect.MidY, mouthRect.Right, mouthRect.MidY, linePaint);
                break;
            case Mood.Rage:
                using (var mouthPaint = new SKPaint { Color = new SKColor(0x40, 0x00, 0x00), IsAntialias = true, Style = SKPaintStyle.Fill })
                {
                    canvas.DrawOval(mouthRect, mouthPaint);
                }
                canvas.DrawOval(mouthRect, linePaint);
                break;
        }
    }

    /// <summary>
    /// Builds an ApmThreshold-triggered "mascot" actor using the generated placeholder faces —
    /// lets the Layout Editor add a working mascot-mode actor in one click. See LayoutEditorWindow
    /// "Maskot Ekle". The built-in mascot.png is just a starting point; a designer's custom asset
    /// pack (bkz. 03_worklog.md Asset Pack Editor planı) replaces SpriteSheetPath/States later.
    /// </summary>
    public static ActorDefinition BuildMascotActor(double x, double y) => new()
    {
        Id = "mascot",
        X = x,
        Y = y,
        Width = FrameSize,
        Height = FrameSize,
        SpriteSheetPath = "assets/built-in/mascot.png",
        States = new List<ActorStateDefinition>
        {
            new() { Name = "Calm", Frames = new() { new SpriteFrame { X = 0 * FrameSize, Y = 0, Width = FrameSize, Height = FrameSize, DurationMs = 200 } } },
            new() { Name = "Annoyed", Frames = new() { new SpriteFrame { X = 1 * FrameSize, Y = 0, Width = FrameSize, Height = FrameSize, DurationMs = 200 } } },
            new() { Name = "Rage", Frames = new() { new SpriteFrame { X = 2 * FrameSize, Y = 0, Width = FrameSize, Height = FrameSize, DurationMs = 200 } } },
        },
        Trigger = new TriggerDefinition
        {
            Type = TriggerType.ApmThreshold,
            Thresholds = new List<ApmThresholdBinding>
            {
                new() { MinApm = 0, StateName = "Calm" },
                new() { MinApm = 60, StateName = "Annoyed" },
                new() { MinApm = 150, StateName = "Rage" },
            },
        },
    };

    private static LayoutDefinition BuildDefaultLayout() => new()
    {
        Name = "Default (Angry Mascot)",
        Actors = new List<ActorDefinition> { BuildMascotActor(40, 40) },
    };
}
