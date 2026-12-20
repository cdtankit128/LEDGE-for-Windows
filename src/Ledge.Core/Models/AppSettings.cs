namespace Ledge.Core.Models;

public enum IdleDisplayMode
{
    CameraDot = 0,
    ClockPill = 1,
    AutoFadeDot = 2
}

public sealed class AppSettings
{
    public double TopOffsetDelta { get; set; } = 0.0; // DIPs delta from default 38 DIP (~1 cm)
    public double HorizontalOffset { get; set; } = 0.0;
    public double CollapsedWidth { get; set; } = 220.0;
    public double CollapsedHeight { get; set; } = 42.0;
    public double ExpandedWidth { get; set; } = 510.0;
    public double ExpandedHeight { get; set; } = 180.0;
    public double Opacity { get; set; } = 0.85;
    public bool AcrylicEnabled { get; set; } = true;
    public float AudioSensitivity { get; set; } = 1.0f;
    public bool IsPinned { get; set; } = false;
    public bool LaunchOnStartup { get; set; } = false;
    public bool AutoHideInFullScreen { get; set; } = true;
    public bool KeepVisibleInBorderlessFullScreen { get; set; } = false;
    public bool TaskbarGlassEnabled { get; set; } = false;
    public string ClockFormat { get; set; } = "t"; // Short time
    public string DateFormat { get; set; } = "D"; // Long date

    public IdleDisplayMode IdleMode { get; set; } = IdleDisplayMode.CameraDot;
    public int AutoFadeTimeoutSeconds { get; set; } = 15;
    public bool AdaptiveFramerateEnabled { get; set; } = true;
    public bool BatterySaverOptimizationEnabled { get; set; } = true;
    public bool DynamicAlbumColorEnabled { get; set; } = true;
    public bool UseOpaqueGlassFallback { get; set; } = false;

    public AppSettings Clone()
    {
        return new AppSettings
        {
            TopOffsetDelta = this.TopOffsetDelta,
            HorizontalOffset = this.HorizontalOffset,
            CollapsedWidth = this.CollapsedWidth,
            CollapsedHeight = this.CollapsedHeight,
            ExpandedWidth = this.ExpandedWidth,
            ExpandedHeight = this.ExpandedHeight,
            Opacity = this.Opacity,
            AcrylicEnabled = this.AcrylicEnabled,
            AudioSensitivity = this.AudioSensitivity,
            IsPinned = this.IsPinned,
            LaunchOnStartup = this.LaunchOnStartup,
            AutoHideInFullScreen = this.AutoHideInFullScreen,
            KeepVisibleInBorderlessFullScreen = this.KeepVisibleInBorderlessFullScreen,
            TaskbarGlassEnabled = this.TaskbarGlassEnabled,
            ClockFormat = this.ClockFormat,
            DateFormat = this.DateFormat,
            IdleMode = this.IdleMode,
            AutoFadeTimeoutSeconds = this.AutoFadeTimeoutSeconds,
            AdaptiveFramerateEnabled = this.AdaptiveFramerateEnabled,
            BatterySaverOptimizationEnabled = this.BatterySaverOptimizationEnabled,
            DynamicAlbumColorEnabled = this.DynamicAlbumColorEnabled,
            UseOpaqueGlassFallback = this.UseOpaqueGlassFallback
        };
    }

    public void Sanitize()
    {
        // F2-B4: Opacity clamped in [0.0, 1.0]
        if (double.IsNaN(Opacity) || double.IsInfinity(Opacity))
        {
            Opacity = 0.85;
        }
        else
        {
            Opacity = Math.Clamp(Opacity, 0.0, 1.0);
        }

        // F2-B4: AudioSensitivity clamped in [0.01, 10.0]
        if (float.IsNaN(AudioSensitivity) || float.IsInfinity(AudioSensitivity))
        {
            AudioSensitivity = 1.0f;
        }
        else
        {
            AudioSensitivity = Math.Clamp(AudioSensitivity, 0.01f, 10.0f);
        }

        // Dimensions clamped to safe positive minimums and upgraded to fit rich media content
        CollapsedWidth = Math.Max(50.0, CollapsedWidth);
        CollapsedHeight = Math.Max(20.0, CollapsedHeight);
        if (ExpandedWidth < 500.0)
        {
            ExpandedWidth = 510.0;
        }
        if (ExpandedHeight < 175.0)
        {
            ExpandedHeight = 180.0;
        }

        // F4-B5: Null/whitespace format fallback
        if (string.IsNullOrWhiteSpace(ClockFormat))
        {
            ClockFormat = "t";
        }

        if (string.IsNullOrWhiteSpace(DateFormat))
        {
            DateFormat = "D";
        }
    }
}
