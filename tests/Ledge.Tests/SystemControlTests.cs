namespace Ledge.Tests;

using System;
using System.Linq;
using Ledge.Core.Services;
using Xunit;

public sealed class SystemControlTests
{
    [Fact]
    public void ClipboardHistoryService_AddAndDeduplicate_BehavesAsExpected()
    {
        var service = new ClipboardHistoryService();
        service.Clear();

        service.AddClip("First");
        service.AddClip("Second");
        service.AddClip("First"); // Duplicate moves to top

        Assert.Equal(2, service.Items.Count);
        Assert.Equal("First", service.Items[0]);
        Assert.Equal("Second", service.Items[1]);
    }

    [Fact]
    public void ClipboardHistoryService_MaxItems_PrunesOldest()
    {
        var service = new ClipboardHistoryService();
        service.Clear();

        for (int i = 0; i < 20; i++)
        {
            service.AddClip($"Clip {i}");
        }

        Assert.Equal(15, service.Items.Count);
        Assert.Equal("Clip 19", service.Items[0]);
        Assert.Equal("Clip 5", service.Items[14]);
    }

    [Fact]
    public void WindowGeometryService_GetScreens_ReturnsValidScreens()
    {
        var screens = WindowGeometryService.GetScreens();
        Assert.NotEmpty(screens);
        Assert.Contains(screens, s => s.Width > 0 && s.Height > 0);
    }

    [Fact]
    public void WindowGeometryService_CalculateWindowPositionOnScreen_CalculatesCorrectly()
    {
        var screen = new WindowGeometryService.ScreenInfo(0, 1920, 0, 1920, 1080, false);
        var (left, top) = WindowGeometryService.CalculateWindowPositionOnScreen(screen, 580, topOffsetDelta: 10, horizontalOffset: 5);

        // Center on screen: 1920 + (1920 - 580) / 2 + 5 = 1920 + 670 + 5 = 2595
        Assert.Equal(2595, left);
        // Top: 0 + 38 + 10 = 48
        Assert.Equal(48, top);
    }

}
