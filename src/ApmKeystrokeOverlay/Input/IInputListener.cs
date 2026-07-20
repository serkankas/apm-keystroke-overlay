namespace ApmKeystrokeOverlay.Input;

public interface IInputListener : IDisposable
{
    /// <summary>Raised from a background thread — subscribers must not block.</summary>
    event Action<RawInputEvent>? EventCaptured;

    void Start();
    void Stop();
}
