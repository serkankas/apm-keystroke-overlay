using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using ApmKeystrokeOverlay.Actors;
using ApmKeystrokeOverlay.Input;
using SkiaSharp;

namespace ApmKeystrokeOverlay.Rendering;

/// <summary>
/// Draws the actors described by a <see cref="LayoutDefinition"/> onto an SkiaSharp canvas.
/// Consumes two independent inputs — the raw event stream (for InputEvent-triggered actors) and
/// the APM aggregator's rolling value (for ApmThreshold-triggered actors) — and owns its own
/// per-actor animation clock, fully decoupled from both (see 01_discussion.md architecture).
/// Must run on SKElement — never SKGLElement, see 02_plan.md feasibility table.
/// </summary>
public sealed class OverlayRenderer : IDisposable
{
    private readonly LayoutDefinition _layout;
    private readonly Dictionary<string, SKBitmap> _spriteSheetsByActorId = new();
    private readonly Dictionary<string, ActorRuntimeState> _runtimeByActorId = new();
    /// <summary>actor.Id -> currently-matching KeyBinding's StateName, or null if idle (see TriggerDefinition.KeyBindings).</summary>
    private readonly ConcurrentDictionary<string, string?> _activeGroupStateByActor = new();
    private readonly HashSet<string> _heldCodes = new();

    private volatile float _currentApm;

    public OverlayRenderer(LayoutDefinition layout, string layoutBaseDir)
    {
        _layout = layout;

        foreach (var actor in layout.Actors)
        {
            // Defensive: an actor being edited in the Layout Editor may not have a valid
            // spritesheet assigned yet. Skip it rather than crashing the whole renderer.
            var sheetPath = Path.Combine(layoutBaseDir, actor.SpriteSheetPath ?? "");
            SKBitmap? bitmap = LoadSpriteSheet(sheetPath);
            if (bitmap is null)
            {
                continue;
            }
            _spriteSheetsByActorId[actor.Id] = bitmap;

            var initialState = actor.States.Count > 0 ? actor.States[0].Name : "default";
            _runtimeByActorId[actor.Id] = new ActorRuntimeState(initialState);
        }
    }

    /// <summary>
    /// A ".apkg" path is an encrypted Asset Pack container (see AssetPackStore/AssetPackCrypto) —
    /// decrypted in memory, never written back to disk as a plain PNG. Anything else is decoded
    /// directly (built-in generated assets, a user's own static image import).
    /// </summary>
    private static SKBitmap? LoadSpriteSheet(string sheetPath)
    {
        if (!File.Exists(sheetPath))
        {
            return null;
        }
        if (string.Equals(Path.GetExtension(sheetPath), ".apkg", StringComparison.OrdinalIgnoreCase))
        {
            var pack = AssetPackStore.Load(sheetPath);
            return SKBitmap.Decode(pack.SpriteSheetPng);
        }
        return SKBitmap.Decode(sheetPath);
    }

    /// <summary>
    /// Called for every raw input event (any thread) — updates InputEvent-triggered actors.
    /// Each <see cref="KeyBinding"/> matches when ALL of its Codes are currently held (AND —
    /// supports combos/chords like Ctrl+Alt); several KeyBindings on the same trigger are OR'd,
    /// which is how one actor can have several key GROUPS mapping to different states (bongo-cat:
    /// left-paw keys vs right-paw keys vs arrow keys, see 03_worklog.md "OR ile bağlamlar").
    /// </summary>
    public void OnRawEvent(RawInputEvent evt)
    {
        bool isDownKind = evt.Kind is InputEventKind.KeyDown or InputEventKind.MouseButtonDown;
        bool isUpKind = evt.Kind is InputEventKind.KeyUp or InputEventKind.MouseButtonUp;
        if (!isDownKind && !isUpKind)
        {
            return;
        }

        if (isDownKind)
        {
            _heldCodes.Add(evt.Code);
        }
        else
        {
            _heldCodes.Remove(evt.Code);
        }

        foreach (var actor in _layout.Actors)
        {
            var trigger = actor.Trigger;
            if (trigger.Type != TriggerType.InputEvent || trigger.KeyBindings.Count == 0)
            {
                continue;
            }

            // Only bother recomputing this actor's state if the code that just changed actually
            // participates in one of its bindings.
            if (!trigger.KeyBindings.Any(b => b.Codes.Contains(evt.Code)))
            {
                continue;
            }

            if (isDownKind)
            {
                // The key that was just pressed determines the winner if its own binding is now
                // fully satisfied — "most recently pressed group wins" reads naturally when two
                // groups' keys are held at once.
                var justSatisfied = trigger.KeyBindings.FirstOrDefault(b => b.Codes.Contains(evt.Code) && b.Codes.All(_heldCodes.Contains));
                if (justSatisfied is not null)
                {
                    _activeGroupStateByActor[actor.Id] = justSatisfied.StateName;
                }
            }
            else
            {
                // A relevant key was released — fall back to any binding still fully held, else idle.
                var stillSatisfied = trigger.KeyBindings.FirstOrDefault(b => b.Codes.All(_heldCodes.Contains));
                _activeGroupStateByActor[actor.Id] = stillSatisfied?.StateName;
            }
        }
    }

    /// <summary>Called from the APM aggregator's own tick (any thread) — updates ApmThreshold-triggered actors.</summary>
    public void OnApmUpdated(double apm) => _currentApm = (float)apm;

    /// <summary>
    /// Draws one frame. Must be called from the UI thread (SKElement's PaintSurface).
    /// Actors are drawn in <see cref="LayoutDefinition.Actors"/> list order — painter's algorithm,
    /// so the FIRST actor in the list is furthest back and the LAST is drawn on top. This is how
    /// z-order (e.g. a background image behind a mascot) is controlled — see LayoutEditorWindow's
    /// "Öne Getir"/"Arkaya Gönder" buttons, which reorder the list.
    /// </summary>
    public void Render(SKCanvas canvas, TimeSpan deltaTime)
    {
        // Critical for real per-pixel alpha transparency all the way through to OBS — see
        // 02_plan.md task 1 spike / feasibility table. Never skip this clear.
        canvas.Clear(SKColors.Transparent);

        foreach (var actor in _layout.Actors)
        {
            if (!_spriteSheetsByActorId.ContainsKey(actor.Id))
            {
                continue; // no valid spritesheet loaded for this actor (see constructor)
            }

            var stateName = ResolveActiveState(actor);
            var state = actor.States.Find(s => s.Name == stateName) ?? actor.States.FirstOrDefault();
            if (state is null || state.Frames.Count == 0)
            {
                continue;
            }

            var runtime = _runtimeByActorId[actor.Id];
            var frame = runtime.Advance(state, deltaTime);

            var sourceRect = new SKRect(frame.X, frame.Y, frame.X + frame.Width, frame.Y + frame.Height);
            var destRect = new SKRect((float)actor.X, (float)actor.Y, (float)(actor.X + actor.Width), (float)(actor.Y + actor.Height));

            canvas.DrawBitmap(_spriteSheetsByActorId[actor.Id], sourceRect, destRect);
        }
    }

    private string ResolveActiveState(ActorDefinition actor)
    {
        var trigger = actor.Trigger;

        if (trigger.Type == TriggerType.InputEvent)
        {
            var stateName = _activeGroupStateByActor.TryGetValue(actor.Id, out var s) ? s : null;
            return stateName ?? trigger.IdleState ?? actor.States.FirstOrDefault()?.Name ?? "default";
        }

        // ApmThreshold: pick the highest threshold at or below the current APM.
        var apm = _currentApm;
        string? best = null;
        double bestMin = double.NegativeInfinity;
        foreach (var binding in trigger.Thresholds)
        {
            if (apm >= binding.MinApm && binding.MinApm >= bestMin)
            {
                bestMin = binding.MinApm;
                best = binding.StateName;
            }
        }
        return best ?? actor.States.FirstOrDefault()?.Name ?? "default";
    }

    public void Dispose()
    {
        foreach (var bitmap in _spriteSheetsByActorId.Values)
        {
            bitmap.Dispose();
        }
    }

    /// <summary>Per-actor animation clock: which frame of the active state is showing right now.</summary>
    private sealed class ActorRuntimeState
    {
        private string _lastStateName;
        private int _frameIndex;
        private double _elapsedInFrameMs;

        public ActorRuntimeState(string initialStateName) => _lastStateName = initialStateName;

        public SpriteFrame Advance(ActorStateDefinition state, TimeSpan deltaTime)
        {
            if (state.Name != _lastStateName)
            {
                // Switched state (e.g. Calm -> Rage): restart the animation from frame 0.
                _lastStateName = state.Name;
                _frameIndex = 0;
                _elapsedInFrameMs = 0;
            }

            _frameIndex = Math.Clamp(_frameIndex, 0, state.Frames.Count - 1);
            var frame = state.Frames[_frameIndex];

            _elapsedInFrameMs += deltaTime.TotalMilliseconds;
            if (_elapsedInFrameMs >= frame.DurationMs && state.Frames.Count > 1)
            {
                _elapsedInFrameMs = 0;
                _frameIndex = (_frameIndex + 1) % state.Frames.Count;
                frame = state.Frames[_frameIndex];
            }

            return frame;
        }
    }
}
