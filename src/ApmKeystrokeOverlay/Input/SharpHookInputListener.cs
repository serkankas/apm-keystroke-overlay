using SharpHook;

namespace ApmKeystrokeOverlay.Input;

/// <summary>
/// Generic/dumb global listener (see 01_discussion.md architecture decision).
/// Only enqueues raw, timestamped events — never interprets them. Handlers here must stay
/// microseconds-fast: SharpHook's EventLoopGlobalHook already runs them off the OS hook thread,
/// but we still avoid any blocking work to keep the whole pipeline lightweight (see 02_plan.md
/// risk: low-level hook silent removal on timeout).
/// </summary>
public sealed class SharpHookInputListener : IInputListener
{
    private readonly IGlobalHook _hook = new EventLoopGlobalHook();

    public event Action<RawInputEvent>? EventCaptured;

    public SharpHookInputListener()
    {
        _hook.KeyPressed += (_, e) => Emit(InputEventKind.KeyDown, e.Data.KeyCode.ToString());
        _hook.KeyReleased += (_, e) => Emit(InputEventKind.KeyUp, e.Data.KeyCode.ToString());
        _hook.MousePressed += (_, e) => Emit(InputEventKind.MouseButtonDown, e.Data.Button.ToString());
        _hook.MouseReleased += (_, e) => Emit(InputEventKind.MouseButtonUp, e.Data.Button.ToString());
        _hook.MouseWheel += (_, e) => Emit(InputEventKind.MouseScroll, e.Data.Rotation > 0 ? "Up" : "Down");
        // Deliberately NOT subscribing to MouseMoved — mouse location/movement is out of scope
        // for APM counting (see 01_discussion.md: mouse sensor DPI would make counts unfair).
    }

    private void Emit(InputEventKind kind, string code) =>
        EventCaptured?.Invoke(new RawInputEvent(kind, code, DateTime.UtcNow));

    public void Start() => _hook.RunAsync();

    public void Stop() => _hook.Dispose();

    public void Dispose() => Stop();
}
