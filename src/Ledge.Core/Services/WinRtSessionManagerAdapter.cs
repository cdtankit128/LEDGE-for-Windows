namespace Ledge.Core.Services;

using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Ledge.Core.Abstractions;

/// <summary>
/// Production WinRT adapter wrapping Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.
/// </summary>
public sealed class WinRtSessionManagerAdapter : ISmtcSessionManagerAdapter
{
    private readonly GlobalSystemMediaTransportControlsSessionManager _manager;
    private bool _isDisposed;

    public bool IsAvailable => !_isDisposed;
    public event EventHandler? CurrentSessionChanged;

    public WinRtSessionManagerAdapter(GlobalSystemMediaTransportControlsSessionManager manager)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
    }

    public static async Task<WinRtSessionManagerAdapter> CreateAsync()
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        if (manager == null)
        {
            throw new InvalidOperationException("Failed to obtain GlobalSystemMediaTransportControlsSessionManager.");
        }
        return new WinRtSessionManagerAdapter(manager);
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        CurrentSessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public ISmtcSessionAdapter? GetCurrentSession()
    {
        if (_isDisposed) return null;
        try
        {
            var session = _manager.GetCurrentSession();
            return session != null ? new WinRtSessionAdapter(session) : null;
        }
        catch
        {
            return null;
        }
    }

    public IReadOnlyList<ISmtcSessionAdapter> GetSessions()
    {
        if (_isDisposed) return Array.Empty<ISmtcSessionAdapter>();
        try
        {
            var list = _manager.GetSessions();
            if (list == null) return Array.Empty<ISmtcSessionAdapter>();
            var result = new System.Collections.Generic.List<ISmtcSessionAdapter>();
            foreach (var s in list)
            {
                if (s != null) result.Add(new WinRtSessionAdapter(s));
            }
            return result;
        }
        catch
        {
            return Array.Empty<ISmtcSessionAdapter>();
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        try
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }
        catch { }
    }
}

/// <summary>
/// Production WinRT adapter wrapping Windows.Media.Control.GlobalSystemMediaTransportControlsSession.
/// </summary>
public sealed class WinRtSessionAdapter : ISmtcSessionAdapter
{
    private const long MaxThumbnailSizeBytes = 10 * 1024 * 1024; // 10MB limit
    private readonly GlobalSystemMediaTransportControlsSession _session;
    private bool _isDisposed;

    public string SourceAppUserModelId
    {
        get
        {
            try { return _session.SourceAppUserModelId ?? string.Empty; }
            catch { return string.Empty; }
        }
    }

    public event EventHandler? MediaPropertiesChanged;
    public event EventHandler? PlaybackInfoChanged;
    public event EventHandler? TimelinePropertiesChanged;

    public WinRtSessionAdapter(GlobalSystemMediaTransportControlsSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _session.MediaPropertiesChanged += OnMediaPropertiesChanged;
        _session.PlaybackInfoChanged += OnPlaybackInfoChanged;
        _session.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
    }

    private void OnTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
    {
        TimelinePropertiesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        MediaPropertiesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        PlaybackInfoChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<SmtcMediaPropertiesSnapshot?> GetMediaPropertiesAsync()
    {
        if (_isDisposed) return null;
        try
        {
            var props = await _session.TryGetMediaPropertiesAsync();
            if (props == null) return null;

            byte[]? thumbnailBytes = null;
            if (props.Thumbnail != null)
            {
                try
                {
                    using var stream = await props.Thumbnail.OpenReadAsync();
                    if (stream != null && stream.Size > 0 && stream.Size < MaxThumbnailSizeBytes)
                    {
                        using var netStream = stream.AsStreamForRead();
                        using var ms = new MemoryStream((int)stream.Size);
                        await netStream.CopyToAsync(ms);
                        thumbnailBytes = ms.ToArray();
                    }
                }
                catch
                {
                    // Thumbnail extraction failure shielded so title and artist updates never fail
                    thumbnailBytes = null;
                }
            }

            return new SmtcMediaPropertiesSnapshot
            {
                Title = props.Title ?? string.Empty,
                Artist = props.Artist ?? string.Empty,
                AlbumTitle = props.AlbumTitle ?? string.Empty,
                ThumbnailBytes = thumbnailBytes
            };
        }
        catch
        {
            return null;
        }
    }

    public SmtcPlaybackInfoSnapshot GetPlaybackInfo()
    {
        if (_isDisposed) return new SmtcPlaybackInfoSnapshot();
        try
        {
            var info = _session.GetPlaybackInfo();
            if (info == null) return new SmtcPlaybackInfoSnapshot();

            var status = info.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => MediaPlaybackStatus.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => MediaPlaybackStatus.Paused,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => MediaPlaybackStatus.Stopped,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing => MediaPlaybackStatus.Changing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed => MediaPlaybackStatus.Closed,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Opened => MediaPlaybackStatus.Stopped,
                _ => MediaPlaybackStatus.Unknown
            };

            var controls = info.Controls;
            bool canPlay = controls?.IsPlayEnabled == true ||
                           (controls?.IsPlayPauseToggleEnabled == true && status != MediaPlaybackStatus.Playing);
            bool canPause = controls?.IsPauseEnabled == true ||
                            (controls?.IsPlayPauseToggleEnabled == true && status == MediaPlaybackStatus.Playing);
            bool canSkipNext = controls?.IsNextEnabled ?? false;
            bool canSkipPrevious = controls?.IsPreviousEnabled ?? false;

            return new SmtcPlaybackInfoSnapshot
            {
                Status = status,
                CanPlay = canPlay,
                CanPause = canPause,
                CanSkipNext = canSkipNext,
                CanSkipPrevious = canSkipPrevious
            };
        }
        catch
        {
            return new SmtcPlaybackInfoSnapshot();
        }
    }

    public SmtcTimelinePropertiesSnapshot GetTimelineProperties()
    {
        if (_isDisposed) return new SmtcTimelinePropertiesSnapshot();
        try
        {
            var tl = _session.GetTimelineProperties();
            if (tl == null) return new SmtcTimelinePropertiesSnapshot();
            return new SmtcTimelinePropertiesSnapshot
            {
                StartTime = tl.StartTime,
                EndTime = tl.EndTime,
                Position = tl.Position,
                MinSeekTime = tl.MinSeekTime,
                MaxSeekTime = tl.MaxSeekTime
            };
        }
        catch
        {
            return new SmtcTimelinePropertiesSnapshot();
        }
    }

    public async Task<bool> TryPlayAsync()
    {
        if (_isDisposed) return false;
        try { return await _session.TryPlayAsync(); }
        catch { return false; }
    }

    public async Task<bool> TryPauseAsync()
    {
        if (_isDisposed) return false;
        try { return await _session.TryPauseAsync(); }
        catch { return false; }
    }

    public async Task<bool> TryTogglePlayPauseAsync()
    {
        if (_isDisposed) return false;
        try { return await _session.TryTogglePlayPauseAsync(); }
        catch { return false; }
    }

    public async Task<bool> TrySkipNextAsync()
    {
        if (_isDisposed) return false;
        try { return await _session.TrySkipNextAsync(); }
        catch { return false; }
    }

    public async Task<bool> TrySkipPreviousAsync()
    {
        if (_isDisposed) return false;
        try { return await _session.TrySkipPreviousAsync(); }
        catch { return false; }
    }

    public async Task<bool> TryChangePlaybackPositionAsync(long positionTicks)
    {
        if (_isDisposed) return false;
        try { return await _session.TryChangePlaybackPositionAsync(positionTicks); }
        catch { return false; }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        try
        {
            _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            _session.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }
        catch { }
    }
}
