using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier3_PairwiseCombinations;

public class GeometryAndSettingsResizeTests
{
    [Fact]
    public void P2_SettingsTopOffset_DynamicallyShiftsTargetY()
    {
        // Pairwise P2: Vertical top offset in settings dynamically shifts target Y coordinate
        using var fixture = new TemporarySettingsFixture();
        var settingsService = new JsonSettingsService(fixture.SettingsPath);

        double baseTop = WindowGeometryService.CalculateTopPosition(settingsService.Current.TopOffsetDelta);
        baseTop.Should().Be(38.0);

        // User changes delta to +12 DIP
        settingsService.Update(s => s.TopOffsetDelta = 12.0);
        double shiftedTop = WindowGeometryService.CalculateTopPosition(settingsService.Current.TopOffsetDelta);
        shiftedTop.Should().Be(50.0);
    }

    [Fact]
    public void P11_MultiDisplayAndSettingsOffset_CalculatesSafelyWithinVirtualBounds()
    {
        // Pairwise P11: Multi-screen metrics + custom offsets calculate safely within virtual desktop
        using var fixture = new TemporarySettingsFixture();
        var settingsService = new JsonSettingsService(fixture.SettingsPath);

        settingsService.Update(s =>
        {
            s.HorizontalOffset = 50.0;
            s.TopOffsetDelta = 10.0;
        });

        double secondaryScreenX = 1920.0;
        double secondaryScreenWidth = 1920.0;
        double secondaryScreenHeight = 1080.0;

        var bounds = WindowGeometryVerificationHelper.CalculateBounds(
            secondaryScreenX,
            secondaryScreenWidth,
            secondaryScreenHeight,
            isExpanded: false,
            topOffsetDelta: settingsService.Current.TopOffsetDelta,
            horizontalOffset: settingsService.Current.HorizontalOffset);

        // Expected X: 1920 + (1920 - 220) / 2 + 50 = 1920 + 850 + 50 = 2820.0
        bounds.X.Should().Be(2820.0);
        bounds.Y.Should().Be(48.0);
        bounds.Width.Should().Be(220.0);
        bounds.Height.Should().Be(42.0);
    }

    [Fact]
    public void P12_CorruptSettings_RestoresDefaultGeometry()
    {
        // Pairwise P12: Self-healing corrupt settings restores default 38 DIP top offset and 220x42 dimensions
        using var fixture = new TemporarySettingsFixture();
        fixture.CorruptFile();

        var settingsService = new JsonSettingsService(fixture.SettingsPath);

        double top = WindowGeometryService.CalculateTopPosition(settingsService.Current.TopOffsetDelta);
        top.Should().Be(38.0);

        var bounds = WindowGeometryService.CalculateWindowBounds(1920.0, 1080.0, isExpanded: false);
        bounds.Width.Should().Be(220.0);
        bounds.Height.Should().Be(42.0);
        bounds.Top.Should().Be(38.0);
    }
}
