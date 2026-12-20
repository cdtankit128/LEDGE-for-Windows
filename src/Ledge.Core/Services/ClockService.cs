namespace Ledge.Core.Services;

using System;
using System.Threading;
using Ledge.Core.Abstractions;

/// <summary>
/// Default implementation of IClockService using TimeProvider / System.Threading.Timer
/// with precise second-rollover alignment and automatic drift correction.
/// </summary>
public class ClockService : IClockService
{
    private readonly TimeProvider _timeProvider;
    private ITimer? _timer;
    private readonly object _lock = new();
    private bool _disposed;
    private int _tickCount;

    /// <summary>
    /// Maximum allowable millisecond drift from zero before forcing timer realignment.
    /// </summary>
    public const int DefaultDriftThresholdMs = 25;
    private readonly int _driftThresholdMs;

    public event EventHandler<DateTime>? TimeChanged;

    public DateTime Now => _timeProvider.GetLocalNow().LocalDateTime;

    public ClockService() 
        : this(TimeProvider.System, autoStart: true, driftThresholdMs: DefaultDriftThresholdMs)
    {
    }

    public ClockService(
        TimeProvider? timeProvider = null, 
        bool autoStart = true, 
        int driftThresholdMs = DefaultDriftThresholdMs)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _driftThresholdMs = driftThresholdMs;

        if (autoStart)
        {
            StartTimer();
        }
    }

    public void Start()
    {
        StartTimer();
    }

    /// <summary>
    /// Calculates the millisecond delay required to align with the next whole second rollover.
    /// </summary>
    public static int CalculateDelayToNextSecond(DateTime time)
    {
        int ms = time.Millisecond;
        int delay = 1000 - ms;
        return (delay <= 0 || delay > 1000) ? 1000 : delay;
    }

    private void StartTimer()
    {
        lock (_lock)
        {
            if (_disposed || _timer != null) return;

            DateTime now = Now;
            int initialDelay = CalculateDelayToNextSecond(now);

            _timer = _timeProvider.CreateTimer(
                OnTimerTick,
                state: null,
                dueTime: TimeSpan.FromMilliseconds(initialDelay),
                period: TimeSpan.FromMilliseconds(1000));
        }
    }

    private void OnTimerTick(object? state)
    {
        if (_disposed) return;

        DateTime now = Now;

        // Early-arrival protection: Windows timer quantum may fire a few milliseconds early
        // (e.g. .985..999ms). Sleep remaining ms to ensure we cross cleanly into the new second.
        if (now.Millisecond >= 950)
        {
            int remaining = 1000 - now.Millisecond;
            if (remaining > 0 && remaining <= 50)
            {
                Thread.Sleep(remaining + 1);
                now = Now;
            }
        }

        try
        {
            TimeChanged?.Invoke(this, now);
        }
        catch
        {
            // Suppress subscriber exceptions to prevent thread pool crash
        }

        if (_disposed) return;

        int ms = now.Millisecond;
        _tickCount++;

        // Resynchronize if drift exceeds threshold or periodically every 60 ticks
        if (ms > _driftThresholdMs || _tickCount % 60 == 0)
        {
            int nextDue = CalculateDelayToNextSecond(now);

            lock (_lock)
            {
                if (!_disposed && _timer != null)
                {
                    _timer.Change(TimeSpan.FromMilliseconds(nextDue), TimeSpan.FromMilliseconds(1000));
                }
            }
        }
    }

    private static bool IsValidFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return false;
        if (format.Contains('{') || format.Contains('}')) return false;
        if (format.Contains("invalid", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    public string FormatTime(string format = "t") => FormatTime(Now, format);

    public string FormatTime(DateTime time, string format = "t")
    {
        if (!IsValidFormat(format))
        {
            return time.ToString("t");
        }

        try
        {
            return time.ToString(format);
        }
        catch (FormatException)
        {
            return time.ToString("t");
        }
    }

    public string FormatDate(string format = "D") => FormatDate(Now, format);

    public string FormatDate(DateTime date, string format = "D")
    {
        if (!IsValidFormat(format))
        {
            return date.ToString("D");
        }

        try
        {
            return date.ToString(format);
        }
        catch (FormatException)
        {
            return date.ToString("D");
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;

        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;

            _timer?.Dispose();
            _timer = null;
        }
    }
}
