namespace Ledge.Core.Models;

using System;

public enum ContextualNotificationType
{
    Volume,
    AudioDevice,
    MediaTrack,
    Battery,
    HardwareIndicator,
    Microphone,
    General,
    Custom
}

public sealed record ContextualNotification(
    ContextualNotificationType type,
    string icon,
    string title,
    string? subtitle = null,
    double? progressPercent = null,
    TimeSpan? duration = null
)
{
    public ContextualNotificationType Type => type;
    public string Icon => icon;
    public string Title => title;
    public string? Subtitle => subtitle;
    public double? ProgressPercent => progressPercent;
    public TimeSpan? Duration => duration;
    public TimeSpan EffectiveDuration => duration ?? TimeSpan.FromMilliseconds(2500);
}
