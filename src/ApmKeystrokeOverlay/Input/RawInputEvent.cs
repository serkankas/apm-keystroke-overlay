namespace ApmKeystrokeOverlay.Input;

public enum InputEventKind
{
    KeyDown,
    KeyUp,
    MouseButtonDown,
    MouseButtonUp,
    MouseScroll,
}

/// <summary>
/// A single raw, uninterpreted input event. The listener that produces these never decides
/// what they "mean" (no APM logic, no actor logic) — see 01_discussion.md architecture decision:
/// Listener / Aggregator / Renderer separation.
/// </summary>
public readonly record struct RawInputEvent(
    InputEventKind Kind,
    string Code,
    DateTime TimestampUtc
);
