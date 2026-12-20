using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F1_StartupAndLifecycleTests
{
    [Fact]
    public void F1_1_AppLaunchesCleanly_WithDefaultArguments()
    {
        // R1: App launches in standard interactive mode with empty CLI arguments
        string[] args = Array.Empty<string>();
        bool isStartupMode = WindowsStartupService.IsStartupLaunch(args);

        isStartupMode.Should().BeFalse("default launch without arguments must not enter background mode");

        // Null argument safety
        WindowsStartupService.IsStartupLaunch(null).Should().BeFalse();
    }

    [Fact]
    public void F1_2_AppAcceptsStartupFlag_EntersBackgroundMode()
    {
        // R1: --startup flag recognized, indicates OS login auto-launch
        string[] args = new[] { "--startup" };
        bool isStartupMode = WindowsStartupService.IsStartupLaunch(args);

        isStartupMode.Should().BeTrue("launch with --startup must enter background auto-launch mode");

        // Case insensitivity verification
        WindowsStartupService.IsStartupLaunch(new[] { "--STARTUP" }).Should().BeTrue();
    }

    [Fact]
    public void F1_3_StartupService_VerifiesRegistryKeyPath_PointsToExecutable()
    {
        // R1: StartupService verifies registered path against current executable
        var fakeRegistry = new InMemoryRegistryProvider();
        string testExe = @"C:\Program Files\Ledge\Ledge.exe";
        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => testExe);

        // Before enabling
        startupService.IsStartupEnabled().Should().BeFalse();

        // Enable startup
        bool enabled = startupService.SetStartupEnabled(true);
        enabled.Should().BeTrue();

        // Verification of registered path
        string? registeredValue = fakeRegistry.GetValueDirectly("Ledge");
        registeredValue.Should().NotBeNull();
        registeredValue.Should().StartWith($"\"{testExe}\"");
        startupService.IsStartupEnabled().Should().BeTrue();
    }

    [Fact]
    public void F1_4_EnableStartup_AddsRegistryRunKey()
    {
        // R1: Enabling startup adds "Ledge" entry to HKCU Run key
        var fakeRegistry = new InMemoryRegistryProvider();
        string testExe = @"C:\Apps\Ledge.exe";
        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => testExe);

        fakeRegistry.ContainsValue("Ledge").Should().BeFalse();

        bool result = startupService.SetStartupEnabled(true, "--startup");
        result.Should().BeTrue();

        fakeRegistry.ContainsValue("Ledge").Should().BeTrue();
        string? val = fakeRegistry.GetValueDirectly("Ledge");
        val.Should().Be($"\"{testExe}\" --startup");
    }

    [Fact]
    public void F1_5_DisableStartup_RemovesRegistryRunKey()
    {
        // R1: Disabling startup deletes "Ledge" entry from HKCU Run key
        var fakeRegistry = new InMemoryRegistryProvider();
        string testExe = @"C:\Apps\Ledge.exe";
        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => testExe);

        // Seed with existing registry entry
        startupService.SetStartupEnabled(true, "--startup");
        fakeRegistry.ContainsValue("Ledge").Should().BeTrue();

        // Disable
        bool result = startupService.SetStartupEnabled(false);
        result.Should().BeTrue();

        fakeRegistry.ContainsValue("Ledge").Should().BeFalse();
        startupService.IsStartupEnabled().Should().BeFalse();
    }
}
