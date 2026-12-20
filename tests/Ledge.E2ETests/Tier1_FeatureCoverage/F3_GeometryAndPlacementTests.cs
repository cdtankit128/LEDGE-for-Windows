using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F3_GeometryAndPlacementTests
{
    [Fact]
    public void F3_1_WindowPlacement_CalculatesOneCentimeterTopOffset()
    {
        // R2: Floating glass patch ~1 cm below the top edge of the primary display
        // Standard Windows 96 DPI: 1 inch = 2.54 cm -> 96 / 2.54 = ~37.795 DIP per cm.
        // 38 DIP corresponds to ~1.005 cm.
        double top = WindowGeometryService.CalculateTopPosition();
        top.Should().Be(38.0);

        double cm = WindowGeometryVerificationHelper.CalculatePhysicalOffsetCm(top);
        cm.Should().BeInRange(0.95, 1.05, "~38 DIP top offset corresponds physically to ~1 cm");
    }

    [Fact]
    public void F3_2_WindowPlacement_HorizontallyCentersAcrossDisplay()
    {
        // R2: Horizontally centered: Left = (ScreenWidth - Width) / 2
        double screenWidth = 1920.0;
        double collapsedWidth = 220.0;
        double expectedLeft = (1920.0 - 220.0) / 2.0; // 850.0

        double calculatedLeft = WindowGeometryService.CalculateLeftPosition(screenWidth, collapsedWidth);
        calculatedLeft.Should().Be(expectedLeft);
    }

    [Fact]
    public void F3_3_CollapsedGeometry_MatchesBaseDimensions()
    {
        // R2: Collapsed geometry matches base 220 width x 42 height DIPs
        var bounds = WindowGeometryService.CalculateWindowBounds(
            screenWidth: 1920.0,
            screenHeight: 1080.0,
            isExpanded: false);

        bounds.Width.Should().Be(220.0);
        bounds.Height.Should().Be(42.0);
        bounds.Top.Should().Be(38.0);
        bounds.Left.Should().Be(850.0);
    }

    [Fact]
    public void F3_4_ExpandedGeometry_MatchesExpandedDimensions()
    {
        // R2: Expanded geometry matches 510 width x 180 height DIPs
        var bounds = WindowGeometryService.CalculateWindowBounds(
            screenWidth: 1920.0,
            screenHeight: 1080.0,
            isExpanded: true);

        bounds.Width.Should().Be(510.0);
        bounds.Height.Should().Be(180.0);
        bounds.Top.Should().Be(38.0);
        bounds.Left.Should().Be((1920.0 - 510.0) / 2.0); // 705.0
    }

    [Fact]
    public void F3_5_HoverStateMachine_TransitionsAfterDebounce()
    {
        // R2: Hover state machine triggers expansion after 150ms debounce
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        var startTime = new DateTime(2026, 11, 20, 12, 0, 0);

        stateMachine.IsExpanded.Should().BeFalse();

        // Mouse enters
        stateMachine.OnMouseEnter(startTime);
        stateMachine.IsHovered.Should().BeTrue();

        // 100ms later: still inside debounce window -> still collapsed
        stateMachine.Update(startTime.AddMilliseconds(100));
        stateMachine.IsExpanded.Should().BeFalse();

        // 150ms mark reached -> expands
        stateMachine.Update(startTime.AddMilliseconds(150));
        stateMachine.IsExpanded.Should().BeTrue();
    }
}
