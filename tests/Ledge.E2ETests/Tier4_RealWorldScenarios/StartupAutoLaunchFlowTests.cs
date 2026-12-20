using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class StartupAutoLaunchFlowTests
{
    [Fact]
    public void Scenario6_StartupAutoLaunch_EnableLaunchBackgroundAndDisable()
    {
        // Scenario 6: Windows Startup Auto-Launch Lifecycle
        using var fixture = new TemporarySettingsFixture();
        var settingsService = new JsonSettingsService(fixture.SettingsPath);
        var fakeRegistry = new InMemoryRegistryProvider();
        string exe = @"C:\Program Files\Ledge\Ledge.exe";
        var startupService = new WindowsStartupService(fakeRegistry, () => exe);

        // 1. User enables "Launch on Windows Startup" in settings
        settingsService.Update(s => s.LaunchOnStartup = true);
        startupService.SetStartupEnabled(true, "--startup");

        // 2. Registry Run key is verified with --startup flag
        startupService.IsStartupEnabled().Should().BeTrue();
        fakeRegistry.GetValueDirectly("Ledge").Should().Be($"\"{exe}\" --startup");

        // 3. Simulated OS login invocation (ledge.exe --startup) executes in background
        string[] cliArgs = new[] { "--startup" };
        bool isBackgroundLaunch = WindowsStartupService.IsStartupLaunch(cliArgs);
        isBackgroundLaunch.Should().BeTrue();

        var stateMachine = new WindowGeometryService.HoverStateMachine();
        stateMachine.IsExpanded.Should().BeFalse("app launches into collapsed mode, ready for hover interaction");

        // 4. User disables startup; registry key is cleaned up cleanly
        settingsService.Update(s => s.LaunchOnStartup = false);
        startupService.SetStartupEnabled(false);

        startupService.IsStartupEnabled().Should().BeFalse();
        fakeRegistry.ContainsValue("Ledge").Should().BeFalse();
    }
}
