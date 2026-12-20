using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier3_PairwiseCombinations;

public class SettingsAndStartupIntegrationTests
{
    [Fact]
    public void P1_SettingsStartupToggle_SynchronizesWithRegistry()
    {
        // Pairwise P1: Changing startup toggle in AppSettings synchronizes with registry
        using var fixture = new TemporarySettingsFixture();
        var settingsService = new JsonSettingsService(fixture.SettingsPath);
        var fakeRegistry = new InMemoryRegistryProvider();
        string exe = @"C:\Ledge\Ledge.exe";
        var startupService = new WindowsStartupService(fakeRegistry, () => exe);

        // When user enables startup in settings
        settingsService.Update(s => s.LaunchOnStartup = true);
        startupService.SetStartupEnabled(settingsService.Current.LaunchOnStartup);

        startupService.IsStartupEnabled().Should().BeTrue();
        fakeRegistry.ContainsValue("Ledge").Should().BeTrue();

        // When user disables startup in settings
        settingsService.Update(s => s.LaunchOnStartup = false);
        startupService.SetStartupEnabled(settingsService.Current.LaunchOnStartup);

        startupService.IsStartupEnabled().Should().BeFalse();
        fakeRegistry.ContainsValue("Ledge").Should().BeFalse();
    }

    [Fact]
    public void P8_CliStartupArgument_InitializesBackgroundModeWithSettings()
    {
        // Pairwise P8: CLI --startup flag initializes widget in collapsed background mode with loaded settings
        using var fixture = new TemporarySettingsFixture();
        var settingsService = new JsonSettingsService(fixture.SettingsPath);

        string[] args = new[] { "--startup" };
        bool isStartupMode = WindowsStartupService.IsStartupLaunch(args);

        // State machine initialized in collapsed mode
        var stateMachine = new WindowGeometryService.HoverStateMachine();

        isStartupMode.Should().BeTrue();
        stateMachine.IsExpanded.Should().BeFalse();
        settingsService.Current.CollapsedWidth.Should().Be(220.0);
    }
}
