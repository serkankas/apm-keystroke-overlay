using System.Collections.Concurrent;
using ApmKeystrokeOverlay.Input;

namespace ApmKeystrokeOverlay.Apm;

/// <summary>
/// Consumes the raw event stream from the listener and computes a rolling APM value on its own
/// timer, independent of both the input rate and the render rate (see 01_discussion.md architecture).
/// </summary>
public sealed class ApmAggregator : IDisposable
{
    private readonly ApmSettings _settings;
    private readonly ConcurrentQueue<DateTime> _countedEventTimestamps = new();
    private readonly Timer _timer;

    public double CurrentApm { get; private set; }

    public event Action<double>? ApmUpdated;

    public ApmAggregator(IInputListener listener, ApmSettings settings)
    {
        _settings = settings;
        listener.EventCaptured += OnEventCaptured;

        var interval = TimeSpan.FromSeconds(1.0 / _settings.TickRateHz);
        _timer = new Timer(_ => Recalculate(), null, interval, interval);
    }

    private void OnEventCaptured(RawInputEvent evt)
    {
        if (_settings.CountedKinds.Contains(evt.Kind))
        {
            _countedEventTimestamps.Enqueue(evt.TimestampUtc);
        }
    }

    private void Recalculate()
    {
        var cutoff = DateTime.UtcNow - TimeSpan.FromSeconds(_settings.WindowSeconds);

        // Trim stale timestamps from the front of the queue.
        while (_countedEventTimestamps.TryPeek(out var oldest) && oldest < cutoff)
        {
            _countedEventTimestamps.TryDequeue(out _);
        }

        int actionsInWindow = _countedEventTimestamps.Count;
        CurrentApm = actionsInWindow / (_settings.WindowSeconds / 60.0);
        ApmUpdated?.Invoke(CurrentApm);
    }

    public void Dispose() => _timer.Dispose();
}
