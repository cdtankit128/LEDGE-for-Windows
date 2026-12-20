namespace Ledge.Core.Services;

using System;
using System.Threading;
using Ledge.Core.Models;

public interface IContextualNotificationService : IDisposable
{
    ContextualNotification? CurrentNotification { get; }
    bool HasActiveNotification { get; }
    event Action<ContextualNotification?>? NotificationChanged;
    void ShowNotification(ContextualNotification notification);
    void Dismiss();
}

public sealed class ContextualNotificationService : IContextualNotificationService
{
    private readonly object _lock = new();
    private Timer? _dismissTimer;
    private ContextualNotification? _currentNotification;
    private bool _isDisposed;

    public ContextualNotification? CurrentNotification
    {
        get
        {
            lock (_lock)
            {
                return _currentNotification;
            }
        }
        private set
        {
            lock (_lock)
            {
                _currentNotification = value;
            }
            NotificationChanged?.Invoke(value);
        }
    }

    public bool HasActiveNotification => CurrentNotification != null;

    public event Action<ContextualNotification?>? NotificationChanged;

    public void ShowNotification(ContextualNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        lock (_lock)
        {
            if (_isDisposed) return;

            _dismissTimer?.Dispose();
            _dismissTimer = null;

            _currentNotification = notification;

            var duration = notification.EffectiveDuration;
            _dismissTimer = new Timer(OnTimerTick, null, duration, Timeout.InfiniteTimeSpan);
        }

        NotificationChanged?.Invoke(notification);
    }

    public void Dismiss()
    {
        lock (_lock)
        {
            if (_isDisposed || _currentNotification == null) return;

            _dismissTimer?.Dispose();
            _dismissTimer = null;
            _currentNotification = null;
        }

        NotificationChanged?.Invoke(null);
    }

    private void OnTimerTick(object? state)
    {
        Dismiss();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed) return;
            _isDisposed = true;

            _dismissTimer?.Dispose();
            _dismissTimer = null;
            _currentNotification = null;
        }
    }
}
