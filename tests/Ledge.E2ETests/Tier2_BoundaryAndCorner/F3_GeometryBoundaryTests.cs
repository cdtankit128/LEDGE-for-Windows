using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F3_GeometryBoundaryTests
{
    [Fact]
    public void F3_B1_MultiMonitor_TargetsPrimaryScreenBounds()
    {
        // R2: Primary monitor bounds (origin 0,0) targeted correctly in multi-monitor setups
        double primaryScreenWidth = 1920.0;
        double primaryScreenHeight = 1080.0;
        double secondaryScreenX = 1920.0;
        double secondaryScreenWidth = 2560.0;

        // Primary calculation
        var primaryBounds = WindowGeometryVerificationHelper.CalculateBounds(
            screenX: 0.0,
            screenWidth: primaryScreenWidth,
            screenHeight: primaryScreenHeight,
            isExpanded: false);

        primaryBounds.X.Should().Be((1920.0 - 220.0) / 2.0); // 850.0
        primaryBounds.Y.Should().Be(38.0);

        // Verification that secondary display calculation does not distort primary
        var secondaryBounds = WindowGeometryVerificationHelper.CalculateBounds(
            screenX: secondaryScreenX,
            screenWidth: secondaryScreenWidth,
            screenHeight: 1440.0,
            isExpanded: false);

        secondaryBounds.X.Should().Be(1920.0 + (2560.0 - 220.0) / 2.0);
    }

    [Fact]
    public void F3_B2_HighDpiScaling_MaintainsPhysicalOneCentimeter()
    {
        // R2: Under high DPI (125%, 150%, 200%), DIP system preserves physical ~1 cm
        double[] testDpis = new[] { 96.0, 120.0, 144.0, 192.0 };

        foreach (var dpi in testDpis)
        {
            double dip = WindowGeometryService.BaseTopOffsetDip;
            double physicalCm = WindowGeometryService.DipToCentimeters(dip, dpi);

            // Regardless of DPI scaling, 38 DIP maps to ~1.005 cm
            physicalCm.Should().BeInRange(0.95, 1.05);
        }
    }

    [Fact]
    public void F3_B3_RapidMouseEnterLeave_WithinDebounce_DoesNotTriggerExpansion()
    {
        // R2: Rapid hover <150ms cancels debounce without triggering expansion
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        var t0 = new DateTime(2026, 11, 20, 10, 0, 0);

        // Mouse enter at t0
        stateMachine.OnMouseEnter(t0);
        stateMachine.Update(t0.AddMilliseconds(50));
        stateMachine.IsExpanded.Should().BeFalse();

        // Mouse leaves at t0 + 80ms (< 150ms debounce)
        stateMachine.OnMouseLeave(t0.AddMilliseconds(80));

        // Advance past 150ms
        stateMachine.Update(t0.AddMilliseconds(200));
        stateMachine.IsExpanded.Should().BeFalse("leaving before debounce must not expand");
    }

    [Fact]
    public void F3_B4_MouseLeave_DuringPinLock_PreservesExpandedState()
    {
        // R2: Mouse exit when pinned prevents collapse
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        var t0 = new DateTime(2026, 11, 20, 10, 0, 0);

        stateMachine.OnClick(); // instantly expanded
        stateMachine.IsExpanded.Should().BeTrue();

        // Pin enabled
        stateMachine.IsPinned = true;

        // Mouse leaves
        stateMachine.OnMouseLeave(t0);
        stateMachine.Update(t0.AddMilliseconds(500)); // past 350ms hysteresis

        stateMachine.IsExpanded.Should().BeTrue("pin lock must preserve expanded state");
    }

    [Fact]
    public void F3_B5_DisplayResolutionChange_RecalculatesCenteredCoordinates()
    {
        // R2: Resolution change recalculates valid centered X coordinate
        double width = 220.0;

        double leftFhd = WindowGeometryService.CalculateLeftPosition(1920.0, width);
        leftFhd.Should().Be(850.0);

        double left4K = WindowGeometryService.CalculateLeftPosition(3840.0, width);
        left4K.Should().Be(1810.0);

        double leftWqhd = WindowGeometryService.CalculateLeftPosition(2560.0, width);
        leftWqhd.Should().Be(1170.0);
    }
}
