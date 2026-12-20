namespace Ledge.Core.Abstractions;

public sealed record SmtcMediaPropertiesSnapshot
{
    public string Title { get; init; } = string.Empty;
    public string Artist { get; init; } = string.Empty;
    public string AlbumTitle { get; init; } = string.Empty;
    public byte[]? ThumbnailBytes { get; init; }
}

public sealed record SmtcPlaybackInfoSnapshot
{
    public MediaPlaybackStatus Status { get; init; } = MediaPlaybackStatus.Stopped;
    public bool CanPlay { get; init; }
    public bool CanPause { get; init; }
    public bool CanSkipNext { get; init; }
    public bool CanSkipPrevious { get; init; }
}

public sealed record SmtcTimelinePropertiesSnapshot
{
    public TimeSpan StartTime { get; init; } = TimeSpan.Zero;
    public TimeSpan EndTime { get; init; } = TimeSpan.Zero;
    public TimeSpan Position { get; init; } = TimeSpan.Zero;
    public TimeSpan MinSeekTime { get; init; } = TimeSpan.Zero;
    public TimeSpan MaxSeekTime { get; init; } = TimeSpan.Zero;
    public bool CanSeek => EndTime > StartTime;
}

public interface ISmtcSessionAdapter : IDisposable
{
    string SourceAppUserModelId { get; }
    event EventHandler? MediaPropertiesChanged;
    event EventHandler? PlaybackInfoChanged;
    event EventHandler? TimelinePropertiesChanged;

    Task<SmtcMediaPropertiesSnapshot?> GetMediaPropertiesAsync();
    SmtcPlaybackInfoSnapshot GetPlaybackInfo();
    SmtcTimelinePropertiesSnapshot GetTimelineProperties();

    Task<bool> TryPlayAsync();
    Task<bool> TryPauseAsync();
    Task<bool> TryTogglePlayPauseAsync();
    Task<bool> TrySkipNextAsync();
    Task<bool> TrySkipPreviousAsync();
    Task<bool> TryChangePlaybackPositionAsync(long positionTicks);
}

public interface ISmtcSessionManagerAdapter : IDisposable
{
    bool IsAvailable { get; }
    event EventHandler? CurrentSessionChanged;
    ISmtcSessionAdapter? GetCurrentSession();
    IReadOnlyList<ISmtcSessionAdapter> GetSessions();
}
