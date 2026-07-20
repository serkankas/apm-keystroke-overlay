using ApmKeystrokeOverlay.Input;

namespace ApmKeystrokeOverlay.Apm;

/// <summary>
/// Which raw event kinds count as an "action" for APM purposes, and how often APM is recomputed.
/// User-configurable (see 01_discussion.md: "APM sayım tarafı opsiyonel/yapılandırılabilir").
/// </summary>
public sealed class ApmSettings
{
    /// <summary>
    /// Mutable and settable directly by <see cref="ApmSettingsWindow"/> on the shared instance
    /// (same live-edit pattern as the Layout Editor) — <see cref="ApmAggregator"/> re-checks this
    /// set on every raw event, so toggling a checkbox takes effect immediately, no restart needed.
    /// </summary>
    public HashSet<InputEventKind> CountedKinds { get; init; } = new()
    {
        InputEventKind.KeyDown,
        InputEventKind.MouseButtonDown,
    };

    /// <summary>
    /// Rolling window used for the APM calculation, in seconds. Classic RTS-style APM uses 60s,
    /// but that makes a reactive overlay feel sluggish (state only drops ~60s after you stop —
    /// reported as "donuk/gecikmeli" during MVP testing). Shortened for a snappier feel; still
    /// user-configurable per 01_discussion.md. Mutable — <see cref="ApmAggregator"/> reads it fresh
    /// on every recalculation tick, so edits apply live.
    /// </summary>
    public double WindowSeconds { get; set; } = 12.0;

    /// <summary>How often the rolling APM value is recomputed, in Hz (1-30 per 02_plan.md).</summary>
    public double TickRateHz { get; init; } = 8.0;
}
