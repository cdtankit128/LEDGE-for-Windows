namespace Ledge.App.ViewModels;

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ledge.Core.Abstractions;
using Ledge.Core.Models;
using Ledge.Core.Services;

public enum IslandVisualState
{
    IdleDot,
    IdleClock,
    AudioPlaying,
    Expanded
}

public class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IClockService _clockService;
    private readonly IMediaService _mediaService;
    private readonly IAudioReactiveService _audioService;
    private readonly ISettingsService _settingsService;
    private readonly IStartupService _startupService;
    private readonly FullScreenDetector _fullScreenDetector;
    private readonly IAppVolumeService _appVolumeService;
    private readonly IContextualNotificationService _notificationService;
    private readonly IBatteryService _batteryService;
    private readonly IHardwareAwarenessService _hardwareService;
    private readonly IMicrophoneControlService _micControlService;
    private readonly IClipboardHistoryService _clipboardService;
    private readonly Dispatcher _dispatcher;

    private readonly WindowGeometryService.HoverStateMachine _hoverMachine = new();
    private readonly DispatcherTimer _loopTimer;
    private bool _appNotchOpened;
    private bool _isStickyNotch;
    private bool _userForcedDot;

    // Snapshot of prior state before contextual notification
    private bool? _preNotificationStickyNotch;
    private bool? _preNotificationAppNotchOpened;

    public bool IsStickyNotch
    {
        get => _isStickyNotch;
        set
        {
            if (SetField(ref _isStickyNotch, value))
            {
                EvaluateState();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? RequestOpenSettings;
    public event Action? RequestEnsureTopmost;
    public event Action? RequestCycleMonitor;

    public MainViewModel(
        IClockService clockService,
        IMediaService mediaService,
        IAudioReactiveService audioService,
        ISettingsService settingsService,
        IStartupService startupService,
        FullScreenDetector fullScreenDetector,
        IAppVolumeService? appVolumeService = null,
        IContextualNotificationService? notificationService = null,
        IBatteryService? batteryService = null,
        IHardwareAwarenessService? hardwareService = null,
        IMicrophoneControlService? micControlService = null,
        IClipboardHistoryService? clipboardService = null)
    {
        _clockService = clockService;
        _mediaService = mediaService;
        _audioService = audioService;
        _settingsService = settingsService;
        _startupService = startupService;
        _fullScreenDetector = fullScreenDetector;
        _appVolumeService = appVolumeService ?? new AppVolumeService();
        _notificationService = notificationService ?? new ContextualNotificationService();
        _batteryService = batteryService ?? new BatteryService();
        _hardwareService = hardwareService ?? new HardwareAwarenessService();
        _micControlService = micControlService ?? new MicrophoneControlService();
        _clipboardService = clipboardService ?? new ClipboardHistoryService();
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        _isMicrophoneMuted = _micControlService.IsMuted;

        _micControlService.MuteStateChanged += (muted) =>
        {
            _dispatcher.InvokeAsync(() => { IsMicrophoneMuted = muted; });
        };

        _clipboardService.ItemsChanged += () =>
        {
            _dispatcher.InvokeAsync(RefreshClipboardItems);
        };
        RefreshClipboardItems();

        _notificationService.NotificationChanged += (notification) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                if (notification != null)
                {
                    if (!_preNotificationStickyNotch.HasValue)
                    {
                        _preNotificationStickyNotch = _isStickyNotch;
                        _preNotificationAppNotchOpened = _appNotchOpened;
                    }

                    ContextualIcon = notification.Icon;
                    ContextualTitle = notification.Title;
                    ContextualSubtitle = notification.Subtitle ?? string.Empty;
                    ContextualProgressPercent = notification.ProgressPercent ?? 0.0;
                    HasContextualProgress = notification.ProgressPercent.HasValue;
                    IsShowingContextualNotification = true;
                }
                else
                {
                    IsShowingContextualNotification = false;
                    if (_preNotificationStickyNotch.HasValue)
                    {
                        _isStickyNotch = _preNotificationStickyNotch.Value;
                        _preNotificationStickyNotch = null;
                    }
                    if (_preNotificationAppNotchOpened.HasValue)
                    {
                        _appNotchOpened = _preNotificationAppNotchOpened.Value;
                        _preNotificationAppNotchOpened = null;
                    }
                    EvaluateState();
                }
            });
        };

        _audioService.AudioEndpointChanged += (deviceName, isHeadphones) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                _notificationService.ShowNotification(new ContextualNotification(
                    ContextualNotificationType.AudioDevice,
                    isHeadphones ? "🎧" : "🔊",
                    deviceName,
                    isHeadphones ? "Headphones Connected" : "Audio Output Changed",
                    duration: TimeSpan.FromMilliseconds(2500)
                ));
            });
        };

        _batteryService.BatteryChanged += (info) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                HasBattery = info.HasBattery;
                IsCharging = info.IsCharging;
                BatteryPercent = info.Percent;
                BatteryStatusText = info.IsCharging ? $"⚡ {info.Percent}%" : $"🔋 {info.Percent}%";
            });
        };

        _batteryService.BatteryAlertTriggered += (alertTitle, percent) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                _notificationService.ShowNotification(new ContextualNotification(
                    ContextualNotificationType.Battery,
                    alertTitle.StartsWith("⚡") ? "⚡" : "🪫",
                    alertTitle,
                    $"{percent}% Battery Level",
                    progressPercent: percent,
                    duration: TimeSpan.FromMilliseconds(2500)
                ));
            });
        };

        _hardwareService.ActivityChanged += (activity) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                IsMicrophoneInUse = activity.IsMicrophoneActive;
                IsCameraInUse = activity.IsCameraActive;
            });
        };

        _appVolumeService.VolumeChanged += (s, e) =>
        {
            _dispatcher.InvokeAsync(() =>
            {
                OnPropertyChanged(nameof(ActiveSourceAppName));
                OnPropertyChanged(nameof(AppVolumePercent));
                OnPropertyChanged(nameof(AppVolumePercentText));
                OnPropertyChanged(nameof(IsAppMuted));
            });
        };

        _hoverMachine.IsPinned = _settingsService.Current.IsPinned;
        _hoverMachine.ExpansionChanged += OnHoverExpansionChanged;

        _loopTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _loopTimer.Tick += LoopTimer_Tick;
        _loopTimer.Start();

        // Wire up Clock
        _clockService.TimeChanged += (s, time) => UpdateClockDisplay(time);
        UpdateClockDisplay(DateTime.Now);

        // Wire up Media
        _mediaService.TrackInfoChanged += (s, info) => UpdateMediaDisplay(info);
        UpdateMediaDisplay(_mediaService.CurrentTrack);

        // Wire up Audio Reactive
        _audioService.FrameRendered += (s, frame) => UpdateAudioDisplay(frame);

        // Wire up FullScreen & Foreground Detection
        _fullScreenDetector.FullScreenChanged += OnFullScreenChanged;
        _fullScreenDetector.DesktopForegroundChanged += OnDesktopForegroundChanged;

        // Wire up Settings
        _settingsService.SettingChanged += OnSettingsChanged;

        // Wire up initial audio sensitivity
        _audioService.UpdateSettings(new AudioReactiveSettings
        {
            Sensitivity = _settingsService.Current.AudioSensitivity
        });

        // Initialize with Anti-Gravity deep black & platinum idle theme
        ApplyAntiGravityIdleTheme();
    }

    // --- State Machine ---
    private IslandVisualState _currentState = IslandVisualState.IdleDot;
    public IslandVisualState CurrentState
    {
        get => _currentState;
        private set
        {
            if (SetField(ref _currentState, value))
            {
                OnPropertyChanged(nameof(IsIdleDot));
                OnPropertyChanged(nameof(IsAudioPlaying));
                OnPropertyChanged(nameof(IsExpanded));
            }
        }
    }

    public bool IsIdleDot => CurrentState == IslandVisualState.IdleDot;
    public bool IsIdleClock => CurrentState == IslandVisualState.IdleClock;
    public bool IsAudioPlaying => CurrentState == IslandVisualState.AudioPlaying;
    public bool IsExpanded => CurrentState == IslandVisualState.Expanded;

    private bool _hasActiveAudio;
    public bool HasActiveAudio
    {
        get => _hasActiveAudio;
        private set => SetField(ref _hasActiveAudio, value);
    }

    private bool _isHiddenByFullScreen;
    public bool IsHiddenByFullScreen
    {
        get => _isHiddenByFullScreen;
        private set => SetField(ref _isHiddenByFullScreen, value);
    }

    // --- Clock & Date Properties ---
    private string _timeString = DateTime.Now.ToString("t");
    public string TimeString
    {
        get => _timeString;
        set => SetField(ref _timeString, value);
    }

    private string _dateString = DateTime.Now.ToString("MMM d, ddd");
    public string DateString
    {
        get => _dateString;
        set => SetField(ref _dateString, value);
    }

    // --- Media Properties ---
    private string _trackTitle = "No media playing";
    public string TrackTitle
    {
        get => _trackTitle;
        set => SetField(ref _trackTitle, value);
    }

    private string _trackArtist = "Idle";
    public string TrackArtist
    {
        get => _trackArtist;
        set => SetField(ref _trackArtist, value);
    }

    private bool _isPlaying;
    public bool IsPlaying
    {
        get => _isPlaying;
        set => SetField(ref _isPlaying, value);
    }

    private bool _hasActiveMedia;
    public bool HasActiveMedia
    {
        get => _hasActiveMedia;
        set => SetField(ref _hasActiveMedia, value);
    }

    private ImageSource? _albumArt;
    public ImageSource? AlbumArt
    {
        get => _albumArt;
        set => SetField(ref _albumArt, value);
    }

    private MediaTrackInfo _lastTrack = MediaTrackInfo.Empty;

    // --- Music Seeking Properties ---
    private string _positionText = "0:00";
    public string PositionText
    {
        get => _positionText;
        set => SetField(ref _positionText, value);
    }

    private string _durationText = "0:00";
    public string DurationText
    {
        get => _durationText;
        set => SetField(ref _durationText, value);
    }

    private double _seekPositionPercent;
    public double SeekPositionPercent
    {
        get => _seekPositionPercent;
        set => SetField(ref _seekPositionPercent, value);
    }

    private bool _canSeek;
    public bool CanSeek
    {
        get => _canSeek;
        set => SetField(ref _canSeek, value);
    }

    public bool IsUserDraggingSeek { get; set; }

    private TimeSpan _basePlaybackPosition = TimeSpan.Zero;
    private DateTime _lastPositionAnchorTime = DateTime.UtcNow;
    private TimeSpan _currentTrackDuration = TimeSpan.Zero;

    public async Task SeekToPercentAsync(double percent)
    {
        if (_currentTrackDuration.TotalSeconds > 0)
        {
            var target = TimeSpan.FromSeconds((percent / 100.0) * _currentTrackDuration.TotalSeconds);
            _basePlaybackPosition = target;
            _lastPositionAnchorTime = DateTime.UtcNow;
            await _mediaService.TrySeekAsync(target);
        }
    }

    // --- Dynamic Album Color Palette Properties ---
    private long _paletteSequenceNumber;
    private AlbumPalette _currentPalette = AlbumPalette.Default;
    public AlbumPalette CurrentPalette
    {
        get => _currentPalette;
        private set => SetField(ref _currentPalette, value);
    }

    private Brush _accentBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255));
    public Brush AccentBrush
    {
        get => _accentBrush;
        private set => SetField(ref _accentBrush, value);
    }

    private Brush _specularRimBrush = new LinearGradientBrush(Color.FromArgb(179, 255, 255, 255), Color.FromArgb(80, 255, 255, 255), 90);
    public Brush SpecularRimBrush
    {
        get => _specularRimBrush;
        private set => SetField(ref _specularRimBrush, value);
    }

    private Brush _glassTintBrush = new LinearGradientBrush(Color.FromArgb(235, 10, 10, 14), Color.FromArgb(215, 16, 17, 22), 90);
    public Brush GlassTintBrush
    {
        get => _glassTintBrush;
        private set => SetField(ref _glassTintBrush, value);
    }

    private Color _ambientGlowColor = Colors.White;
    public Color AmbientGlowColor
    {
        get => _ambientGlowColor;
        private set => SetField(ref _ambientGlowColor, value);
    }

    // --- Audio Reactive Properties ---
    private float[] _spectrumBands = new float[16];
    public float[] SpectrumBands
    {
        get => _spectrumBands;
        set => SetField(ref _spectrumBands, value);
    }

    private double _glowBlurRadius = 12.0;
    public double GlowBlurRadius
    {
        get => _glowBlurRadius;
        set => SetField(ref _glowBlurRadius, value);
    }

    private double _glowOpacity = 0.20;
    public double GlowOpacity
    {
        get => _glowOpacity;
        set => SetField(ref _glowOpacity, value);
    }

    public bool IsPinned
    {
        get => _hoverMachine.IsPinned;
        set
        {
            if (_hoverMachine.IsPinned != value)
            {
                _hoverMachine.IsPinned = value;
                _settingsService.Update(s => s.IsPinned = value);
                EvaluateState();
                OnPropertyChanged();
            }
        }
    }

    public AppSettings Settings => _settingsService.Current;

    // --- Per-App Volume Properties ---
    public string ActiveSourceAppName => _appVolumeService.ActiveAppName;
    public double AppVolumePercent
    {
        get => _appVolumeService.Volume * 100.0;
        set
        {
            _appVolumeService.SetVolume((float)(value / 100.0));
            OnPropertyChanged();
            OnPropertyChanged(nameof(AppVolumePercentText));
        }
    }
    public string AppVolumePercentText => $"{_appVolumeService.VolumePercent}%";
    public bool IsAppMuted => _appVolumeService.IsMuted;

    public void IncreaseAppVolume()
    {
        _appVolumeService.ChangeVolume(0.05f);
        TriggerVolumeNotification();
    }

    public void DecreaseAppVolume()
    {
        _appVolumeService.ChangeVolume(-0.05f);
        TriggerVolumeNotification();
    }

    public void ToggleAppMute()
    {
        _appVolumeService.ToggleMute();
        TriggerVolumeNotification();
    }

    private void TriggerVolumeNotification()
    {
        if (CurrentState != IslandVisualState.Expanded)
        {
            _notificationService.ShowNotification(new ContextualNotification(
                ContextualNotificationType.Volume,
                IsAppMuted ? "🔇" : "🔊",
                $"{ActiveSourceAppName} Volume",
                $"{AppVolumePercentText}",
                progressPercent: AppVolumePercent,
                duration: TimeSpan.FromMilliseconds(2200)
            ));
        }
    }

    // --- Contextual Notification Properties ---
    private string _contextualIcon = "🔔";
    public string ContextualIcon
    {
        get => _contextualIcon;
        private set => SetField(ref _contextualIcon, value);
    }

    private string _contextualTitle = string.Empty;
    public string ContextualTitle
    {
        get => _contextualTitle;
        private set => SetField(ref _contextualTitle, value);
    }

    private string _contextualSubtitle = string.Empty;
    public string ContextualSubtitle
    {
        get => _contextualSubtitle;
        private set => SetField(ref _contextualSubtitle, value);
    }

    private double _contextualProgressPercent;
    public double ContextualProgressPercent
    {
        get => _contextualProgressPercent;
        set => SetField(ref _contextualProgressPercent, value);
    }

    private bool _hasContextualProgress;
    public bool HasContextualProgress
    {
        get => _hasContextualProgress;
        private set => SetField(ref _hasContextualProgress, value);
    }

    private bool _isShowingContextualNotification;
    public bool IsShowingContextualNotification
    {
        get => _isShowingContextualNotification;
        private set => SetField(ref _isShowingContextualNotification, value);
    }

    public void DismissContextualNotification()
    {
        _notificationService.Dismiss();
    }

    // --- Battery & Hardware Awareness Properties ---
    private bool _hasBattery;
    public bool HasBattery
    {
        get => _hasBattery;
        private set => SetField(ref _hasBattery, value);
    }

    private bool _isCharging;
    public bool IsCharging
    {
        get => _isCharging;
        private set => SetField(ref _isCharging, value);
    }

    private int _batteryPercent = 100;
    public int BatteryPercent
    {
        get => _batteryPercent;
        private set => SetField(ref _batteryPercent, value);
    }

    private string _batteryStatusText = string.Empty;
    public string BatteryStatusText
    {
        get => _batteryStatusText;
        private set => SetField(ref _batteryStatusText, value);
    }

    private bool _isMicrophoneInUse;
    public bool IsMicrophoneInUse
    {
        get => _isMicrophoneInUse;
        private set => SetField(ref _isMicrophoneInUse, value);
    }

    private bool _isCameraInUse;
    public bool IsCameraInUse
    {
        get => _isCameraInUse;
        private set => SetField(ref _isCameraInUse, value);
    }

    private bool _isMicrophoneMuted;
    public bool IsMicrophoneMuted
    {
        get => _isMicrophoneMuted;
        set => SetField(ref _isMicrophoneMuted, value);
    }

    public void ToggleMicrophoneMute()
    {
        _micControlService.ToggleMute();
        IsMicrophoneMuted = _micControlService.IsMuted;
        _notificationService.ShowNotification(new ContextualNotification(
            ContextualNotificationType.Microphone,
            IsMicrophoneMuted ? "🔇" : "🎤",
            IsMicrophoneMuted ? "Microphone Muted" : "Microphone Unmuted",
            "System Audio Input",
            duration: TimeSpan.FromMilliseconds(2000)
        ));
    }

    // --- Clipboard History Drawer ---
    private bool _isClipboardFlyoutOpen;
    public bool IsClipboardFlyoutOpen
    {
        get => _isClipboardFlyoutOpen;
        set => SetField(ref _isClipboardFlyoutOpen, value);
    }

    public ObservableCollection<string> ClipboardItems { get; } = new();

    public void ToggleClipboardFlyout()
    {
        IsClipboardFlyoutOpen = !IsClipboardFlyoutOpen;
    }

    public void CopyClipboardItem(string item)
    {
        if (string.IsNullOrEmpty(item)) return;
        try
        {
            Clipboard.SetDataObject(item, true);
            _notificationService.ShowNotification(new ContextualNotification(
                ContextualNotificationType.General,
                "📋",
                "Copied to Clipboard",
                item.Length > 25 ? item[..25] + "..." : item,
                duration: TimeSpan.FromMilliseconds(1500)
            ));
            IsClipboardFlyoutOpen = false;
        }
        catch { }
    }

    public void ClearClipboard()
    {
        _clipboardService.Clear();
        RefreshClipboardItems();
    }

    public void AddClipboardText(string text)
    {
        _clipboardService.AddClip(text);
    }

    private void RefreshClipboardItems()
    {
        ClipboardItems.Clear();
        foreach (var item in _clipboardService.Items)
        {
            ClipboardItems.Add(item);
        }
    }

    // --- Multi-Monitor Support ---
    private string _currentMonitorText = "Screen 1";
    public string CurrentMonitorText
    {
        get => _currentMonitorText;
        set => SetField(ref _currentMonitorText, value);
    }

    public void CycleToNextMonitor()
    {
        RequestCycleMonitor?.Invoke();
    }

    // --- Interaction Methods ---
    public void OnMouseEnter()
    {
        // When in idle dot or idle clock state, DO NOT expand on hover!
        if (CurrentState == IslandVisualState.IdleDot || CurrentState == IslandVisualState.IdleClock)
        {
            return;
        }

        _hoverMachine.OnMouseEnter(DateTime.UtcNow);
    }

    public void OnMouseLeave()
    {
        _hoverMachine.OnMouseLeave(DateTime.UtcNow);
    }

    public void HandleDotClick()
    {
        // Single-click on dot: Opens compact notch immediately and keeps it open
        _userForcedDot = false;
        _appNotchOpened = true;
        _isStickyNotch = true;
        _hoverMachine.ForceCollapse();
        EvaluateState();
    }

    public void HandleNotchSingleClick()
    {
        // Single-click on notch: Opens expanded music/control panel
        _userForcedDot = false;
        _hoverMachine.OnClick();
        _appVolumeService.Refresh();
        EvaluateState();
    }

    public void HandleNotchDoubleClick()
    {
        // Double-click on notch: Locks the compact notch in place
        _userForcedDot = false;
        _isStickyNotch = true;
        _appNotchOpened = true;
        _hoverMachine.ForceCollapse();
        EvaluateState();
    }

    public void HandleNotchTripleClick()
    {
        // Triple-click on notch: Switches to dot mode
        _userForcedDot = true;
        _isStickyNotch = false;
        _appNotchOpened = false;
        _hoverMachine.ForceCollapse();
        EvaluateState();
    }

    public void CollapseToNotch()
    {
        _userForcedDot = false;
        _hoverMachine.ForceCollapse();
        _appNotchOpened = true;
        EvaluateState();
    }

    public void OnClick()
    {
        if (CurrentState == IslandVisualState.IdleDot || CurrentState == IslandVisualState.IdleClock)
        {
            HandleDotClick();
        }
        else if (CurrentState == IslandVisualState.AudioPlaying)
        {
            HandleNotchSingleClick();
        }
        else
        {
            CollapseToNotch();
        }
    }

    public void ToggleExpand() => OnClick();
    public void RestartAudio()
    {
        _audioService.Stop();
        _audioService.Start();
    }

    public void TogglePin()
    {
        IsPinned = !IsPinned;
    }

    public void OpenSettings()
    {
        RequestOpenSettings?.Invoke();
    }

    public async Task TogglePlayPauseAsync()
    {
        await _mediaService.TogglePlayPauseAsync();
    }

    public async Task SkipNextAsync()
    {
        await _mediaService.SkipNextAsync();
    }

    public async Task SkipPreviousAsync()
    {
        await _mediaService.SkipPreviousAsync();
    }

    private DateTime _lastAudioFrameReceivedTime = DateTime.MinValue;

    private void LoopTimer_Tick(object? sender, EventArgs e)
    {
        _hoverMachine.Update(DateTime.UtcNow);

        // Audio Watchdog: if no audio frame received in >200ms and not playing, cleanly drop to idle
        if (_lastAudioFrameReceivedTime != DateTime.MinValue &&
            (DateTime.UtcNow - _lastAudioFrameReceivedTime) > TimeSpan.FromMilliseconds(200) &&
            !IsPlaying)
        {
            if (HasActiveAudio || (SpectrumBands != null && SpectrumBands.Any(b => b > 0.0001f)))
            {
                HasActiveAudio = false;
                SpectrumBands = Array.Empty<float>();
                GlowBlurRadius = 12.0;
                GlowOpacity = 0.20;
            }
        }

        EvaluateState();

        if (IsPlaying && HasActiveMedia && _currentTrackDuration.TotalSeconds > 0 && !IsUserDraggingSeek)
        {
            var elapsed = DateTime.UtcNow - _lastPositionAnchorTime;
            var livePos = _basePlaybackPosition + elapsed;
            if (livePos > _currentTrackDuration) livePos = _currentTrackDuration;
            if (livePos < TimeSpan.Zero) livePos = TimeSpan.Zero;

            PositionText = FormatTime(livePos);
            SeekPositionPercent = (livePos.TotalSeconds / _currentTrackDuration.TotalSeconds) * 100.0;
        }
    }

    private static string FormatTime(TimeSpan ts)
    {
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"{ts.Minutes}:{ts.Seconds:D2}";
    }

    private void OnHoverExpansionChanged(bool expanded)
    {
        if (expanded)
        {
            _appVolumeService.Refresh();
        }

        _dispatcher.InvokeAsync(EvaluateState);
    }

    private DateTime _lastAudioActiveTime = DateTime.UtcNow;

    private void EvaluateState()
    {
        bool audioActive = HasActiveMedia || HasActiveAudio;
        if (audioActive)
        {
            _lastAudioActiveTime = DateTime.UtcNow;
        }

        ApplyThemeState(audioActive);

        if (_hoverMachine.IsExpanded || _hoverMachine.IsPinned)
        {
            CurrentState = IslandVisualState.Expanded;
        }
        else if (!_userForcedDot && (audioActive || _isStickyNotch || _appNotchOpened))
        {
            CurrentState = IslandVisualState.AudioPlaying;
        }
        else
        {
            CurrentState = ResolveIdleState();
        }
    }

    private IslandVisualState ResolveIdleState()
    {
        return Settings.IdleMode switch
        {
            IdleDisplayMode.ClockPill => IslandVisualState.IdleClock,
            IdleDisplayMode.AutoFadeDot => (DateTime.UtcNow - _lastAudioActiveTime).TotalSeconds < Settings.AutoFadeTimeoutSeconds
                ? IslandVisualState.IdleClock
                : IslandVisualState.IdleDot,
            _ => IslandVisualState.IdleDot
        };
    }

    private void OnFullScreenChanged(bool isFullScreen)
    {
        _dispatcher.InvokeAsync(() =>
        {
            if (isFullScreen)
            {
                // Enter fullscreen: Temporarily hides Ledge, releases sticky notch
                _isStickyNotch = false;
            }
            IsHiddenByFullScreen = isFullScreen && Settings.AutoHideInFullScreen;
            EvaluateState();
        });
    }

    private void OnDesktopForegroundChanged(bool isDesktop)
    {
        _dispatcher.InvokeAsync(() =>
        {
            RequestEnsureTopmost?.Invoke();
            EvaluateState();
        });
    }

    private void UpdateClockDisplay(DateTime now)
    {
        _dispatcher.InvokeAsync(() =>
        {
            TimeString = now.ToString("t");
            DateString = now.ToString("MMM d, ddd");
        });
    }

    private void UpdateMediaDisplay(MediaTrackInfo track)
    {
        _dispatcher.InvokeAsync(() =>
        {
            bool isNewTrack = !string.Equals(_lastTrack.Title, track.Title, StringComparison.Ordinal) ||
                              !string.Equals(_lastTrack.Artist, track.Artist, StringComparison.Ordinal);
            bool isArtworkChanged = isNewTrack || !ReferenceEquals(_lastTrack.ThumbnailBytes, track.ThumbnailBytes);

            _lastTrack = track;
            _basePlaybackPosition = track.Position;
            _lastPositionAnchorTime = DateTime.UtcNow;
            _currentTrackDuration = track.Duration;
            HasActiveMedia = track.IsActiveSession && !string.IsNullOrWhiteSpace(track.Title);
            TrackTitle = HasActiveMedia ? track.Title : "No media playing";
            TrackArtist = HasActiveMedia ? track.Artist : "Windows Audio Ready";
            IsPlaying = track.Status == MediaPlaybackStatus.Playing;

            PositionText = track.PositionText;
            DurationText = track.DurationText;
            if (!IsUserDraggingSeek)
            {
                SeekPositionPercent = track.PositionPercent * 100.0;
            }
            CanSeek = track.CanSeek && track.Duration.TotalSeconds > 0;

            if (isNewTrack)
            {
                _lastActivePalette = null;
                if (IsPlaying)
                {
                    _userForcedDot = false;
                }
            }

            if (HasActiveMedia && track.ThumbnailBytes != null && track.ThumbnailBytes.Length > 0)
            {
                if (isArtworkChanged || AlbumArt == null)
                {
                    try
                    {
                        var image = new BitmapImage();
                        using var stream = new MemoryStream(track.ThumbnailBytes);
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;
                        image.StreamSource = stream;
                        image.EndInit();
                        image.Freeze();
                        AlbumArt = image;
                    }
                    catch
                    {
                        AlbumArt = null;
                    }

                    if (Settings.DynamicAlbumColorEnabled)
                    {
                        long seq = Interlocked.Increment(ref _paletteSequenceNumber);
                        var bytes = track.ThumbnailBytes;
                        _ = Task.Run(async () =>
                        {
                            var palette = await AlbumColorExtractor.ExtractFromBytesAsync(bytes);
                            await _dispatcher.InvokeAsync(() =>
                            {
                                if (seq == Volatile.Read(ref _paletteSequenceNumber) && Settings.DynamicAlbumColorEnabled)
                                {
                                    UpdatePalette(palette);
                                }
                            });
                        });
                    }
                    else
                    {
                        Interlocked.Increment(ref _paletteSequenceNumber);
                        UpdatePalette(AlbumPalette.Default);
                    }
                }
            }
            else
            {
                Interlocked.Increment(ref _paletteSequenceNumber);
                AlbumArt = null;
                _lastActivePalette = null;
                UpdatePalette(AlbumPalette.Default);
            }

            EvaluateState();
            _appVolumeService.Refresh();
        });
    }

    private bool _isIdleThemeApplied;
    private AlbumPalette? _lastActivePalette;

    private void ApplyThemeState(bool audioActive)
    {
        if (!audioActive)
        {
            if (!_isIdleThemeApplied)
            {
                _isIdleThemeApplied = true;
                ApplyAntiGravityIdleTheme();
            }
        }
        else
        {
            if (_isIdleThemeApplied)
            {
                _isIdleThemeApplied = false;
                UpdatePalette(_lastActivePalette ?? AlbumPalette.Default);
            }
        }
    }

    private void ApplyAntiGravityIdleTheme()
    {
        _isIdleThemeApplied = true;
        CurrentPalette = AlbumPalette.AntiGravityIdle;

        // Anti-Gravity platinum silver (#CBD5E1) primary accent
        var platinum = Color.FromRgb(203, 213, 225);
        var accent = new SolidColorBrush(platinum);
        accent.Freeze();
        AccentBrush = accent;
        AmbientGlowColor = platinum;

        // Anti-Gravity Platinum Rim: Translucent platinum silver gradient
        var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(112, 203, 213, 225), 0.0)); // #70CBD5E1
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(32, 148, 163, 184), 0.5));  // #2094A3B8
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(64, 203, 213, 225), 1.0));  // #40CBD5E1
        rim.Freeze();
        SpecularRimBrush = rim;

        // Anti-Gravity Deep Black Frosted Glass Tint:
        // Top: #EB0A0A0E (alpha 235), Bottom: #D7101116 (alpha 215)
        var glass = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(235, 10, 10, 14), 0.0));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(215, 16, 17, 22), 1.0));
        glass.Freeze();
        GlassTintBrush = glass;

        OnPropertyChanged(nameof(CurrentPalette));
        OnPropertyChanged(nameof(AccentBrush));
        OnPropertyChanged(nameof(SpecularRimBrush));
        OnPropertyChanged(nameof(AmbientGlowColor));
        OnPropertyChanged(nameof(GlassTintBrush));
    }

    private void UpdatePalette(AlbumPalette palette)
    {
        _lastActivePalette = palette;
        bool audioActive = HasActiveMedia || HasActiveAudio;
        if (!audioActive)
        {
            return;
        }

        _isIdleThemeApplied = false;
        CurrentPalette = palette;
        var primaryColor = Color.FromRgb(palette.PrimaryR, palette.PrimaryG, palette.PrimaryB);
        var accent = new SolidColorBrush(primaryColor);
        accent.Freeze();
        AccentBrush = accent;
        AmbientGlowColor = primaryColor;

        // Dynamic Specular Rim: highlight edges with vibrant primary album color
        var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(220, palette.PrimaryR, palette.PrimaryG, palette.PrimaryB), 0.0));
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(60, palette.PrimaryR, palette.PrimaryG, palette.PrimaryB), 0.5));
        rim.GradientStops.Add(new GradientStop(Color.FromArgb(130, palette.PrimaryR, palette.PrimaryG, palette.PrimaryB), 1.0));
        rim.Freeze();
        SpecularRimBrush = rim;

        // Dark Frosted Obsidian Glass Container with Fluid Color Tinting:
        // Maintains deep dark frosted obsidian base (#0A0A0E / #101116) with subtle fluid tint of the album accent color,
        // strictly avoiding light, greyish, or washed-out themes.
        byte bgR1 = (byte)Math.Min(255, (int)(palette.PrimaryR * 0.08f + 10));
        byte bgG1 = (byte)Math.Min(255, (int)(palette.PrimaryG * 0.08f + 10));
        byte bgB1 = (byte)Math.Min(255, (int)(palette.PrimaryB * 0.08f + 14));

        byte bgR2 = (byte)Math.Min(255, (int)(palette.PrimaryR * 0.06f + 16));
        byte bgG2 = (byte)Math.Min(255, (int)(palette.PrimaryG * 0.06f + 17));
        byte bgB2 = (byte)Math.Min(255, (int)(palette.PrimaryB * 0.06f + 22));

        var glass = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(235, bgR1, bgG1, bgB1), 0.0));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(215, bgR2, bgG2, bgB2), 1.0));
        glass.Freeze();
        GlassTintBrush = glass;

        OnPropertyChanged(nameof(CurrentPalette));
        OnPropertyChanged(nameof(AccentBrush));
        OnPropertyChanged(nameof(SpecularRimBrush));
        OnPropertyChanged(nameof(AmbientGlowColor));
        OnPropertyChanged(nameof(GlassTintBrush));
    }

    private void UpdateAudioDisplay(AudioVisualizationFrame frame)
    {
        _dispatcher.InvokeAsync(() =>
        {
            _lastAudioFrameReceivedTime = DateTime.UtcNow;
            SpectrumBands = frame.SpectrumBands;

            // Sensitive sound detection (picks up speech, soft dialogue in Brave/Chrome even at 10-20% volume)
            bool soundDetected = !frame.IsSilent && (frame.PeakAmplitude > 0.0005f || frame.RmsVolume > 0.0003f || (frame.SpectrumBands != null && frame.SpectrumBands.Any(b => b > 0.02f)));
            HasActiveAudio = soundDetected || IsPlaying;

            // Audio-calibrated beat vibration glow: tracks kick drum, sub-bass and rhythmic punch
            float bassEnergy = 0f;
            if (frame.SpectrumBands != null && frame.SpectrumBands.Length >= 4)
            {
                float subBass = frame.SpectrumBands[0];
                float kickBass = frame.SpectrumBands[1];
                float midPunch = (frame.SpectrumBands[0] + frame.SpectrumBands[1] + frame.SpectrumBands[2]) / 3f;
                bassEnergy = Math.Max(midPunch, Math.Max(subBass, kickBass));
            }
            else
            {
                bassEnergy = frame.PeakAmplitude;
            }

            // Calibrated dynamic vibration response: pulses with rhythmic beats regardless of volume level
            GlowBlurRadius = 12.0 + (bassEnergy * 16.0);
            GlowOpacity = 0.20 + (bassEnergy * 0.35);

            EvaluateState();
        });
    }

    private void OnSettingsChanged(AppSettings settings, string propertyName)
    {
        _dispatcher.InvokeAsync(() =>
        {
            _hoverMachine.IsPinned = settings.IsPinned;
            _fullScreenDetector.KeepVisibleInBorderlessFullScreen = settings.KeepVisibleInBorderlessFullScreen;
            IsHiddenByFullScreen = _fullScreenDetector.IsFullScreen && settings.AutoHideInFullScreen;
            if (propertyName == nameof(AppSettings.AudioSensitivity))
            {
                _audioService.UpdateSettings(new AudioReactiveSettings
                {
                    Sensitivity = settings.AudioSensitivity
                });
            }
            if (propertyName == nameof(AppSettings.DynamicAlbumColorEnabled))
            {
                long seq = Interlocked.Increment(ref _paletteSequenceNumber);
                if (settings.DynamicAlbumColorEnabled && HasActiveMedia && _lastTrack.ThumbnailBytes != null && _lastTrack.ThumbnailBytes.Length > 0)
                {
                    var bytes = _lastTrack.ThumbnailBytes;
                    _ = Task.Run(async () =>
                    {
                        var palette = await AlbumColorExtractor.ExtractFromBytesAsync(bytes);
                        await _dispatcher.InvokeAsync(() =>
                        {
                            if (seq == Volatile.Read(ref _paletteSequenceNumber) && Settings.DynamicAlbumColorEnabled)
                            {
                                UpdatePalette(palette);
                            }
                        });
                    });
                }
                else
                {
                    UpdatePalette(AlbumPalette.Default);
                }
            }
            OnPropertyChanged(nameof(Settings));
            OnPropertyChanged(nameof(IsPinned));
            EvaluateState();
        });
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public void Dispose()
    {
        _loopTimer.Stop();
        _notificationService.Dispose();
        _batteryService.Dispose();
        _hardwareService.Dispose();
        _micControlService.Dispose();
        _fullScreenDetector.Dispose();
        _appVolumeService.Dispose();
        _clockService.Dispose();
        _mediaService.Dispose();
        _audioService.Dispose();
    }
}
