namespace Ledge.App.ViewModels;

using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Ledge.Core.Abstractions;
using Ledge.Core.Models;
using Ledge.Core.Services;

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly ISettingsService _settingsService;
    private readonly IStartupService _startupService;
    private readonly TaskbarGlassService? _taskbarGlassService;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingsViewModel(
        ISettingsService settingsService,
        IStartupService startupService,
        TaskbarGlassService? taskbarGlassService = null)
    {
        _settingsService = settingsService;
        _startupService = startupService;
        _taskbarGlassService = taskbarGlassService;
        LoadFromSettings(_settingsService.Current);
    }

    private double _topOffsetDelta;
    public double TopOffsetDelta
    {
        get => _topOffsetDelta;
        set
        {
            if (SetField(ref _topOffsetDelta, value))
            {
                ApplyLiveUpdate(s => s.TopOffsetDelta = value);
            }
        }
    }

    private double _horizontalOffset;
    public double HorizontalOffset
    {
        get => _horizontalOffset;
        set
        {
            if (SetField(ref _horizontalOffset, value))
            {
                ApplyLiveUpdate(s => s.HorizontalOffset = value);
            }
        }
    }

    private double _collapsedWidth;
    public double CollapsedWidth
    {
        get => _collapsedWidth;
        set
        {
            if (SetField(ref _collapsedWidth, value))
            {
                ApplyLiveUpdate(s => s.CollapsedWidth = value);
            }
        }
    }

    private double _collapsedHeight;
    public double CollapsedHeight
    {
        get => _collapsedHeight;
        set
        {
            if (SetField(ref _collapsedHeight, value))
            {
                ApplyLiveUpdate(s => s.CollapsedHeight = value);
            }
        }
    }

    private double _expandedWidth;
    public double ExpandedWidth
    {
        get => _expandedWidth;
        set
        {
            if (SetField(ref _expandedWidth, value))
            {
                ApplyLiveUpdate(s => s.ExpandedWidth = value);
            }
        }
    }

    private double _expandedHeight;
    public double ExpandedHeight
    {
        get => _expandedHeight;
        set
        {
            if (SetField(ref _expandedHeight, value))
            {
                ApplyLiveUpdate(s => s.ExpandedHeight = value);
            }
        }
    }

    private double _opacity;
    public double Opacity
    {
        get => _opacity;
        set
        {
            if (SetField(ref _opacity, value))
            {
                ApplyLiveUpdate(s => s.Opacity = value);
            }
        }
    }

    private float _audioSensitivity;
    public float AudioSensitivity
    {
        get => _audioSensitivity;
        set
        {
            if (SetField(ref _audioSensitivity, value))
            {
                ApplyLiveUpdate(s => s.AudioSensitivity = value);
            }
        }
    }

    private bool _launchOnStartup;
    public bool LaunchOnStartup
    {
        get => _launchOnStartup;
        set
        {
            if (SetField(ref _launchOnStartup, value))
            {
                _startupService.SetStartupEnabled(value);
                ApplyLiveUpdate(s => s.LaunchOnStartup = value);
            }
        }
    }

    private bool _autoHideInFullScreen;
    public bool AutoHideInFullScreen
    {
        get => _autoHideInFullScreen;
        set
        {
            if (SetField(ref _autoHideInFullScreen, value))
            {
                ApplyLiveUpdate(s => s.AutoHideInFullScreen = value);
            }
        }
    }

    private bool _keepVisibleInBorderlessFullScreen;
    public bool KeepVisibleInBorderlessFullScreen
    {
        get => _keepVisibleInBorderlessFullScreen;
        set
        {
            if (SetField(ref _keepVisibleInBorderlessFullScreen, value))
            {
                ApplyLiveUpdate(s => s.KeepVisibleInBorderlessFullScreen = value);
            }
        }
    }

    private int _idleModeIndex;
    public int IdleModeIndex
    {
        get => _idleModeIndex;
        set
        {
            if (SetField(ref _idleModeIndex, value))
            {
                ApplyLiveUpdate(s => s.IdleMode = (IdleDisplayMode)value);
            }
        }
    }

    private bool _dynamicAlbumColorEnabled;
    public bool DynamicAlbumColorEnabled
    {
        get => _dynamicAlbumColorEnabled;
        set
        {
            if (SetField(ref _dynamicAlbumColorEnabled, value))
            {
                ApplyLiveUpdate(s => s.DynamicAlbumColorEnabled = value);
            }
        }
    }

    private bool _adaptiveFramerateEnabled;
    public bool AdaptiveFramerateEnabled
    {
        get => _adaptiveFramerateEnabled;
        set
        {
            if (SetField(ref _adaptiveFramerateEnabled, value))
            {
                ApplyLiveUpdate(s => s.AdaptiveFramerateEnabled = value);
            }
        }
    }

    private bool _batterySaverOptimizationEnabled;
    public bool BatterySaverOptimizationEnabled
    {
        get => _batterySaverOptimizationEnabled;
        set
        {
            if (SetField(ref _batterySaverOptimizationEnabled, value))
            {
                ApplyLiveUpdate(s => s.BatterySaverOptimizationEnabled = value);
            }
        }
    }

    private bool _useOpaqueGlassFallback;
    public bool UseOpaqueGlassFallback
    {
        get => _useOpaqueGlassFallback;
        set
        {
            if (SetField(ref _useOpaqueGlassFallback, value))
            {
                ApplyLiveUpdate(s => s.UseOpaqueGlassFallback = value);
            }
        }
    }

    private bool _taskbarGlassEnabled;
    public bool TaskbarGlassEnabled
    {
        get => _taskbarGlassEnabled;
        set
        {
            if (SetField(ref _taskbarGlassEnabled, value))
            {
                _taskbarGlassService?.SetTaskbarGlass(value);
                ApplyLiveUpdate(s => s.TaskbarGlassEnabled = value);
            }
        }
    }

    private bool _isPinned;
    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (SetField(ref _isPinned, value))
            {
                ApplyLiveUpdate(s => s.IsPinned = value);
            }
        }
    }

    public void ResetToDefaults()
    {
        var defaults = new AppSettings();
        LoadFromSettings(defaults);
        _settingsService.Update(s =>
        {
            s.TopOffsetDelta = defaults.TopOffsetDelta;
            s.HorizontalOffset = defaults.HorizontalOffset;
            s.CollapsedWidth = defaults.CollapsedWidth;
            s.CollapsedHeight = defaults.CollapsedHeight;
            s.ExpandedWidth = defaults.ExpandedWidth;
            s.ExpandedHeight = defaults.ExpandedHeight;
            s.Opacity = defaults.Opacity;
            s.AudioSensitivity = defaults.AudioSensitivity;
            s.IsPinned = defaults.IsPinned;
            s.LaunchOnStartup = defaults.LaunchOnStartup;
            s.AutoHideInFullScreen = defaults.AutoHideInFullScreen;
            s.KeepVisibleInBorderlessFullScreen = defaults.KeepVisibleInBorderlessFullScreen;
            s.IdleMode = defaults.IdleMode;
            s.DynamicAlbumColorEnabled = defaults.DynamicAlbumColorEnabled;
            s.AdaptiveFramerateEnabled = defaults.AdaptiveFramerateEnabled;
            s.BatterySaverOptimizationEnabled = defaults.BatterySaverOptimizationEnabled;
            s.UseOpaqueGlassFallback = defaults.UseOpaqueGlassFallback;
            s.TaskbarGlassEnabled = defaults.TaskbarGlassEnabled;
        });
        _startupService.SetStartupEnabled(defaults.LaunchOnStartup);
        _taskbarGlassService?.SetTaskbarGlass(defaults.TaskbarGlassEnabled);
    }

    private void LoadFromSettings(AppSettings s)
    {
        _topOffsetDelta = s.TopOffsetDelta;
        _horizontalOffset = s.HorizontalOffset;
        _collapsedWidth = s.CollapsedWidth;
        _collapsedHeight = s.CollapsedHeight;
        _expandedWidth = s.ExpandedWidth;
        _expandedHeight = s.ExpandedHeight;
        _opacity = s.Opacity;
        _audioSensitivity = s.AudioSensitivity;
        _isPinned = s.IsPinned;
        _autoHideInFullScreen = s.AutoHideInFullScreen;
        _keepVisibleInBorderlessFullScreen = s.KeepVisibleInBorderlessFullScreen;
        _idleModeIndex = (int)s.IdleMode;
        _dynamicAlbumColorEnabled = s.DynamicAlbumColorEnabled;
        _adaptiveFramerateEnabled = s.AdaptiveFramerateEnabled;
        _batterySaverOptimizationEnabled = s.BatterySaverOptimizationEnabled;
        _useOpaqueGlassFallback = s.UseOpaqueGlassFallback;
        _taskbarGlassEnabled = s.TaskbarGlassEnabled;
        _launchOnStartup = _startupService.IsStartupEnabled();

        OnPropertyChanged(string.Empty);
    }

    private void ApplyLiveUpdate(Action<AppSettings> action)
    {
        _settingsService.Update(action);
    }

    public async System.Threading.Tasks.Task SaveSettingsAsync()
    {
        await _settingsService.SaveAsync();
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
}
