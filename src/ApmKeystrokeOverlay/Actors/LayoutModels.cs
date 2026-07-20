namespace ApmKeystrokeOverlay.Actors;

/// <summary>
/// A full layout: a set of positioned "actors", each with one or more spritesheet-backed states
/// and a trigger that decides which state is active. NohBoard-style key visualizers, bongo-cat,
/// and mascot-mode are all just different layouts of the same actor+trigger+state model
/// (see 01_discussion.md architecture decision) — there is no separate code path per "mode".
/// </summary>
public sealed class LayoutDefinition
{
    public string Name { get; set; } = "Untitled Layout";
    public List<ActorDefinition> Actors { get; set; } = new();
}

public sealed class ActorDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 128;
    public double Height { get; set; } = 128;

    /// <summary>Path to the spritesheet PNG, relative to the layout file's directory.</summary>
    public string SpriteSheetPath { get; set; } = "";

    public List<ActorStateDefinition> States { get; set; } = new();
    public TriggerDefinition Trigger { get; set; } = new();
}

// ActorStateDefinition and SpriteFrame now live in ApmKeystrokeOverlay.AssetKit (same
// ApmKeystrokeOverlay.Actors namespace) — shared with the standalone Asset Pack Editor so a
// designer's exported pack's states/frames need no translation. See AssetKit's SpriteFrame.cs /
// ActorStateDefinition.cs.

public enum TriggerType
{
    /// <summary>State switches based on the APM aggregator's rolling value (e.g. mascot-mode).</summary>
    ApmThreshold,

    /// <summary>State switches instantly on a specific bound key/button press/release (NohBoard, bongo cat).</summary>
    InputEvent,
}

public sealed class TriggerDefinition
{
    public TriggerType Type { get; set; } = TriggerType.ApmThreshold;

    // --- InputEvent trigger fields ---
    // Each KeyBinding maps a set of codes (its Codes list, AND'ed together — usually just one, or
    // several for a combo/chord) to a state. Several KeyBindings can point at different states —
    // that's how a bongo-cat-style actor with several key GROUPS (e.g. left paw = AWSD1234, right
    // paw = 5678QERT) is expressed: one binding per key, all sharing that paw's StateName. See
    // 03_worklog.md "OR ile bağlamlar" — OR is just multiple KeyBindings, AND is Codes within one.
    public List<KeyBinding> KeyBindings { get; set; } = new();

    /// <summary>Shown when no KeyBinding currently matches (nothing relevant held down).</summary>
    public string? IdleState { get; set; }

    // --- ApmThreshold trigger fields ---
    public List<ApmThresholdBinding> Thresholds { get; set; } = new();
}

/// <summary>One key/combo group within an InputEvent trigger — see TriggerDefinition.KeyBindings.</summary>
public sealed class KeyBinding
{
    /// <summary>All of these codes must be held for this binding to match (a single entry = a plain key; several = a combo/chord).</summary>
    public List<string> Codes { get; set; } = new();
    public string StateName { get; set; } = "";
}

/// <summary>Above MinApm, StateName becomes active. Evaluated highest-threshold-first.</summary>
public sealed class ApmThresholdBinding
{
    public double MinApm { get; set; }
    public string StateName { get; set; } = "default";
}
