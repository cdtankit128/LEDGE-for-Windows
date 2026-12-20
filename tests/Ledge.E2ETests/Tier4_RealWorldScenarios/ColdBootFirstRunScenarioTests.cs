using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class ColdBootFirstRunScenarioTests
{
    [Fact]
    public void Scenario1_ColdBootFirstRun_InitializesDefaultsAndGeometry()
    {
        // Scenario 1: Cold Boot & First Run Workflow
        // 1. User installs and runs app for first time without prior configuration.
        using var fixture = new TemporarySettingsFixture();
        fixture.FileExists.Should().BeFalse();

        // 2. App initializes, creates %APPDATA%\ledge\settings.json with valid defaults.
        var settingsService = new JsonSettingsService(fixture.SettingsPath);
        fixture.FileExists.Should().BeTrue();
        settingsService.Current.CollapsedWidth.Should().Be(220.0);
        settingsService.Current.CollapsedHeight.Should().Be(42.0);

        // 3. Geometry calculates ~1 cm below primary display top, horizontally centered.
        double screenWidth = 1920.0;
        double screenHeight = 1080.0;
        var bounds = WindowGeometryService.CalculateWindowBounds(
            screenWidth,
            screenHeight,
            isExpanded: false,
            topOffsetDelta: settingsService.Current.TopOffsetDelta);

        bounds.Top.Should().Be(38.0);
        bounds.Left.Should().Be((1920.0 - 220.0) / 2.0);
        bounds.Width.Should().Be(220.0);
        bounds.Height.Should().Be(42.0);

        // 4. Clock service starts, formatting current time and date.
        using var clock = new ClockService(autoStart: false);
        clock.FormatTime("t").Should().NotBeNullOrWhiteSpace();
        clock.FormatDate("D").Should().NotBeNullOrWhiteSpace();

        // 5. App remains collapsed until user interaction.
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        stateMachine.IsExpanded.Should().BeFalse();
    }
}
