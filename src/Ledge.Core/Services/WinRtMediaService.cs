namespace Ledge.Core.Services;

using System;
using System.Threading;
using System.Threading.Tasks;
using Ledge.Core.Abstractions;

/// <summary>
/// Service managing Windows System Media Transport Controls (SMTC) integration.
/// Supports both real WinRT SMTC and testable adapter doubles.
/// </summary>
public sealed class WinRtMediaService : IMediaService
{
    private readonly object _stateLock = new();
    private readonly Task? _initTask;

    private ISmtcSessionManagerAdapter? _sessionManager;
    private ISmtcSessionAdapter? _currentSession;
    private MediaTrackInfo _currentTrack = MediaTrackInfo.Empty;
    private bool _isAvailable;
    private bool _isDisposed;
    private long _updateSequenceNumber;

    public event EventHandler<MediaTrackInfo>? TrackInfoChanged;

    public MediaTrackInfo CurrentTrack
    {
        get
        {
            lock (_stateLock)
            {
                return _currentTrack;
            }
        }
    }

    public bool IsAvailable
    {
        get
        {
            lock (_stateLock)
            {
                if (_isDisposed) return false;
                return _sessionManager?.IsAvailable ?? _isAvailable;
            }
        }
    }

    public WinRtMediaService() : this(null) { }

    public WinRtMediaService(ISmtcSessionManagerAdapter? sessionManager)
    {
        if (sessionManager != null)
        {
            _sessionManager = sessionManager;
            _isAvailable = sessionManager.IsAvailable;
            AttachSessionManager();
            _ = UpdateCurrentSessionAsync();
        }
        else
        {
            _initTask = Task.Run(async () =>
            {
                try
                {
                    var adapter = await WinRtSessionManagerAdapter.CreateAsync();
                    lock (_stateLock)
                    {
                        if (_isDisposed)
                        {
                            adapter.Dispose();
                            return;
                        }

                        _sessionManager = adapter;
                        _isAvailable = true;
                        AttachSessionManager();
                    }

                    await UpdateCurrentSessionAsync();
                }
                catch
                {
                    lock (_stateLock)
                    {
                        _isAvailable = false;
                    }
                }
            });
        }
    }

    private async Task EnsureInitializedAsync()
    {
        if (_initTask != null)
        {
            try
            {
                await _initTask;
            }
            catch
            {
                // Shield initialization errors
            }
        }
    }

    private void AttachSessionManager()
    {
        if (_sessionManager != null)
        {
            _sessionManager.CurrentSessionChanged += OnCurrentSessionChanged;
        }
    }

    private async void OnCurrentSessionChanged(object? sender, EventArgs e)
    {
        try
        {
            await UpdateCurrentSessionAsync();
        }
        catch
        {
            // Shield unhandled exception in async void event handler
        }
    }

    public async Task RefreshAsync()
    {
        await EnsureInitializedAsync();
        await UpdateCurrentSessionAsync();
    }

    private async Task UpdateCurrentSessionAsync()
    {
        ISmtcSessionAdapter? newSession = null;
        ISmtcSessionAdapter? oldSession = null;

        lock (_stateLock)
        {
            if (_isDisposed || _sessionManager == null)
            {
                SetCurrentTrackInternal(MediaTrackInfo.Empty);
                return;
            }

            try
            {
                newSession = _sessionManager.GetCurrentSession();
            }
            catch
            {
                newSession = null;
            }

            if (!ReferenceEquals(_currentSession, newSession))
            {
                oldSession = _currentSession;
                _currentSession = newSession;

                if (oldSession != null)
                {
                    oldSession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                    oldSession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                    oldSession.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
                    oldSession.Dispose();
                }

                if (_currentSession != null)
                {
                    _currentSession.MediaPropertiesChanged += OnMediaPropertiesChanged;
                    _currentSession.PlaybackInfoChanged += OnPlaybackInfoChanged;
                    _currentSession.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
                }
            }
        }

        if (newSession == null)
        {
            SetCurrentTrackInternal(MediaTrackInfo.Empty);
            return;
        }

        await FetchAndUpdateTrackInfoAsync(newSession);
    }

    private async void OnMediaPropertiesChanged(object? sender, EventArgs e)
    {
        try
        {
            ISmtcSessionAdapter? session;
            lock (_stateLock)
            {
                session = _currentSession;
            }

            if (session != null)
            {
                await FetchAndUpdateTrackInfoAsync(session);
            }
        }
        catch
        {
            // Shield unhandled exception in async void event handler
        }
    }

    private async void OnPlaybackInfoChanged(object? sender, EventArgs e)
    {
        try
        {
            ISmtcSessionAdapter? session;
            lock (_stateLock)
            {
                session = _currentSession;
            }

            if (session != null)
            {
                await FetchAndUpdateTrackInfoAsync(session);
            }
        }
        catch
        {
            // Shield unhandled exception in async void event handler
        }
    }

    private async void OnTimelinePropertiesChanged(object? sender, EventArgs e)
    {
        try
        {
            ISmtcSessionAdapter? session;
            lock (_stateLock)
            {
                session = _currentSession;
            }

            if (session != null)
            {
                await FetchAndUpdateTrackInfoAsync(session);
            }
        }
        catch
        {
            // Shield unhandled exception in async void event handler
        }
    }

    private async Task FetchAndUpdateTrackInfoAsync(ISmtcSessionAdapter session)
    {
        long sequence = Interlocked.Increment(ref _updateSequenceNumber);

        SmtcMediaPropertiesSnapshot? mediaProps = null;
        SmtcPlaybackInfoSnapshot? playbackInfo = null;
        SmtcTimelinePropertiesSnapshot? timeline = null;

        try
        {
            var propsTask = session.GetMediaPropertiesAsync();
            playbackInfo = session.GetPlaybackInfo();
            try { timeline = session.GetTimelineProperties(); } catch { }
            mediaProps = await propsTask;
        }
        catch
        {
            // Session may have become invalid during async call
            return;
        }

        // Discard stale update if a newer update sequence has started
        if (sequence != Volatile.Read(ref _updateSequenceNumber))
        {
            return;
        }

        var newTrack = new MediaTrackInfo
        {
            Title = mediaProps?.Title ?? string.Empty,
            Artist = mediaProps?.Artist ?? string.Empty,
            AlbumTitle = mediaProps?.AlbumTitle ?? string.Empty,
            ThumbnailBytes = mediaProps?.ThumbnailBytes,
            Status = playbackInfo?.Status ?? MediaPlaybackStatus.Stopped,
            CanPlay = playbackInfo?.CanPlay ?? false,
            CanPause = playbackInfo?.CanPause ?? false,
            CanSkipNext = playbackInfo?.CanSkipNext ?? false,
            CanSkipPrevious = playbackInfo?.CanSkipPrevious ?? false,
            IsActiveSession = true,
            Position = timeline?.Position ?? TimeSpan.Zero,
            Duration = timeline != null && timeline.EndTime > timeline.StartTime ? (timeline.EndTime - timeline.StartTime) : TimeSpan.Zero,
            CanSeek = timeline?.CanSeek ?? false
        };

        SetCurrentTrackInternal(newTrack);
    }

    private void SetCurrentTrackInternal(MediaTrackInfo newTrack)
    {
        EventHandler<MediaTrackInfo>? handler;
        lock (_stateLock)
        {
            _currentTrack = newTrack;
            handler = TrackInfoChanged;
        }

        handler?.Invoke(this, newTrack);
    }

    public async Task<bool> PlayAsync()
    {
        await EnsureInitializedAsync();

        ISmtcSessionAdapter? session;
        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            session = _currentSession;
            track = _currentTrack;
        }

        if (session == null || !track.IsActiveSession || !track.CanPlay)
            return false;

        try
        {
            bool success = await session.TryPlayAsync();
            if (success)
            {
                var info = session.GetPlaybackInfo();
                if (info != null)
                {
                    ReconcilePlaybackInfo(info, fallbackStatus: MediaPlaybackStatus.Playing);
                }
            }
            return success;
        }
        catch
        {
            _ = Task.Run(RefreshAsync);
            return false;
        }
    }

    public async Task<bool> PauseAsync()
    {
        await EnsureInitializedAsync();

        ISmtcSessionAdapter? session;
        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            session = _currentSession;
            track = _currentTrack;
        }

        if (session == null || !track.IsActiveSession || !track.CanPause)
            return false;

        try
        {
            bool success = await session.TryPauseAsync();
            if (success)
            {
                var info = session.GetPlaybackInfo();
                if (info != null)
                {
                    ReconcilePlaybackInfo(info, fallbackStatus: MediaPlaybackStatus.Paused);
                }
            }
            return success;
        }
        catch
        {
            _ = Task.Run(RefreshAsync);
            return false;
        }
    }

    public async Task<bool> TogglePlayPauseAsync()
    {
        await EnsureInitializedAsync();

        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            track = _currentTrack;
        }

        if (!track.IsActiveSession)
            return false;

        if (track.Status == MediaPlaybackStatus.Playing)
        {
            return await PauseAsync();
        }
        else
        {
            return await PlayAsync();
        }
    }

    public async Task<bool> SkipNextAsync()
    {
        await EnsureInitializedAsync();

        ISmtcSessionAdapter? session;
        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            session = _currentSession;
            track = _currentTrack;
        }

        if (session == null || !track.IsActiveSession || !track.CanSkipNext)
            return false;

        try
        {
            return await session.TrySkipNextAsync();
        }
        catch
        {
            _ = Task.Run(RefreshAsync);
            return false;
        }
    }

    public async Task<bool> SkipPreviousAsync()
    {
        await EnsureInitializedAsync();

        ISmtcSessionAdapter? session;
        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            session = _currentSession;
            track = _currentTrack;
        }

        if (session == null || !track.IsActiveSession || !track.CanSkipPrevious)
            return false;

        try
        {
            return await session.TrySkipPreviousAsync();
        }
        catch
        {
            _ = Task.Run(RefreshAsync);
            return false;
        }
    }

    public async Task<bool> TrySeekAsync(TimeSpan position)
    {
        await EnsureInitializedAsync();

        ISmtcSessionAdapter? session;
        MediaTrackInfo track;
        lock (_stateLock)
        {
            if (!IsAvailable || _isDisposed) return false;
            session = _currentSession;
            track = _currentTrack;
        }

        if (session == null || !track.IsActiveSession)
            return false;

        try
        {
            return await session.TryChangePlaybackPositionAsync(position.Ticks);
        }
        catch
        {
            return false;
        }
    }

    private void ReconcilePlaybackInfo(SmtcPlaybackInfoSnapshot info, MediaPlaybackStatus fallbackStatus)
    {
        EventHandler<MediaTrackInfo>? handler;
        MediaTrackInfo updated;

        lock (_stateLock)
        {
            if (!_currentTrack.IsActiveSession) return;

            var newStatus = info.Status != MediaPlaybackStatus.Unknown ? info.Status : fallbackStatus;
            updated = _currentTrack with
            {
                Status = newStatus,
                CanPlay = info.CanPlay,
                CanPause = info.CanPause,
                CanSkipNext = info.CanSkipNext,
                CanSkipPrevious = info.CanSkipPrevious
            };

            _currentTrack = updated;
            handler = TrackInfoChanged;
        }

        handler?.Invoke(this, updated);
    }

    public void Dispose()
    {
        ISmtcSessionAdapter? sessionToDispose = null;
        ISmtcSessionManagerAdapter? managerToDispose = null;

        lock (_stateLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;

            if (_currentSession != null)
            {
                sessionToDispose = _currentSession;
                _currentSession = null;
                try
                {
                    sessionToDispose.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                    sessionToDispose.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                    sessionToDispose.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
                }
                catch { }
            }

            if (_sessionManager != null)
            {
                managerToDispose = _sessionManager;
                _sessionManager = null;
                try
                {
                    managerToDispose.CurrentSessionChanged -= OnCurrentSessionChanged;
                }
                catch { }
            }

            _currentTrack = MediaTrackInfo.Empty;
        }

        try { sessionToDispose?.Dispose(); } catch { }
        try { managerToDispose?.Dispose(); } catch { }
    }
}
