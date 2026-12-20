namespace Ledge.Tests;

using System;
using Ledge.Core.Models;
using Ledge.Core.Services;
using Xunit;

public class FullScreenAndTaskbarTests
{
    [Fact]
    public void FullScreenDetector_CreationAndDisposal_WorksCleanly()
    {
        var detector = new FullScreenDetector(pollingIntervalMs: 500);
        Assert.False(detector.IsFullScreen); // Normal desktop state during tests
        detector.Dispose();
    }

    [Fact]
    public void TaskbarGlassService_EnableAndDisable_DoesNotThrow()
    {
        var service = new TaskbarGlassService();
        service.SetTaskbarGlass(true);
        Assert.True(service.IsEnabled);

        service.SetTaskbarGlass(false);
        Assert.False(service.IsEnabled);

        service.Dispose();
    }

    [Fact]
    public void AppSettings_NewFeatures_PersistAndCloneProperly()
    {
        var settings = new AppSettings
        {
            AutoHideInFullScreen = true,
            TaskbarGlassEnabled = true,
            Opacity = 0.70
        };

        var clone = settings.Clone();

        Assert.True(clone.AutoHideInFullScreen);
        Assert.True(clone.TaskbarGlassEnabled);
        Assert.Equal(0.70, clone.Opacity);
    }

    [Fact]
    public void HoverStateMachine_PinToggle_MaintainsExpandedState()
    {
        var machine = new WindowGeometryService.HoverStateMachine();
        Assert.False(machine.IsExpanded);

        machine.IsPinned = true;
        Assert.True(machine.IsPinned);

        machine.OnClick();
        Assert.True(machine.IsExpanded);

        machine.OnMouseLeave(DateTime.UtcNow);
        machine.Update(DateTime.UtcNow.AddSeconds(1));
        Assert.True(machine.IsExpanded); // Stays expanded because pinned
    }

    [Fact]
    public void HoverStateMachine_ForceCollapse_InstantlyCollapses()
    {
        var machine = new WindowGeometryService.HoverStateMachine();
        machine.OnClick();
        Assert.True(machine.IsExpanded);

        machine.ForceCollapse();
        Assert.False(machine.IsExpanded);
    }

    [Fact]
    public void AppSettings_Sanitize_UpgradesCrampedExpandedDimensions()
    {
        var settings = new AppSettings
        {
            ExpandedWidth = 460.0,
            ExpandedHeight = 150.0
        };

        settings.Sanitize();

        Assert.Equal(510.0, settings.ExpandedWidth);
        Assert.Equal(180.0, settings.ExpandedHeight);
    }

    [Fact]
    public void ContextualNotificationService_ShowAndDismiss_FiresEvents()
    {
        using var service = new ContextualNotificationService();
        ContextualNotification? captured = null;
        service.NotificationChanged += n => captured = n;

        var notif = new ContextualNotification(
            ContextualNotificationType.AudioDevice,
            "🎧",
            "AirPods Pro",
            "Headphones Connected"
        );

        service.ShowNotification(notif);
        Assert.NotNull(captured);
        Assert.Equal("AirPods Pro", captured.Title);
        Assert.True(service.HasActiveNotification);

        service.Dismiss();
        Assert.Null(captured);
        Assert.False(service.HasActiveNotification);
    }

    [Fact]
    public void BatteryService_CreationAndQuery_DoesNotThrow()
    {
        using var service = new BatteryService(pollIntervalMs: 60000);
        var current = service.Current;
        Assert.NotNull(current);
        Assert.InRange(current.Percent, 0, 100);
    }

    [Fact]
    public void HardwareAwarenessService_CreationAndQuery_DoesNotThrow()
    {
        using var service = new HardwareAwarenessService(pollIntervalMs: 60000);
        var current = service.Current;
        Assert.NotNull(current);
    }
}
