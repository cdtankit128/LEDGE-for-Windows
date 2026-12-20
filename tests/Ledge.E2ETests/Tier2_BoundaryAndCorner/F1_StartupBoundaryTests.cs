using Ledge.Core.Services;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F1_StartupBoundaryTests
{
    [Fact]
    public void F1_B1_App_HandlesUnknownCliArguments_Gracefully()
    {
        // R1: Extra/invalid CLI flags are handled gracefully without exceptions
        string[] rawArgs = new[] { "--unexpected-flag", "--foo=bar", "/invalid", "-xyz" };

        bool isStartupMode = WindowsStartupService.IsStartupLaunch(rawArgs);
        isStartupMode.Should().BeFalse();

        // Mixed arguments containing startup among invalid arguments
        string[] mixedArgs = new[] { "--foo", "--startup", "--bar" };
        WindowsStartupService.IsStartupLaunch(mixedArgs).Should().BeTrue();

        // Process arguments without throwing
        Action act = () =>
        {
            _ = WindowsStartupService.IsStartupLaunch(rawArgs);
            _ = WindowsStartupService.IsStartupLaunch(mixedArgs);
            _ = WindowsStartupService.IsStartupLaunch(null);
            _ = WindowsStartupService.IsStartupLaunch(Array.Empty<string>());
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void F1_B2_StartupRegistration_SimulatedAccessDenied_HandledGracefully()
    {
        // R1: Permission failure/unauthorized access returns false without crashing
        var fakeRegistry = new InMemoryRegistryProvider
        {
            SimulateAccessDenied = true
        };

        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => @"C:\Ledge\Ledge.exe");

        startupService.CanConfigure.Should().BeFalse();
        startupService.IsStartupEnabled().Should().BeFalse();

        bool result = startupService.SetStartupEnabled(true);
        result.Should().BeFalse("access denied must return false instead of leaking exception");
    }

    [Fact]
    public void F1_B3_StartupRegistration_HandlesPathsWithSpacesAndQuotes()
    {
        // R1: Exe path with spaces and quotes formatted safely
        string complexPath = "\"C:\\Program Files (x86)\\Ledge App\\Ledge.exe\"";
        string commandLine = WindowsStartupService.BuildCommandLine(complexPath, "--startup");

        commandLine.Should().Be("\"C:\\Program Files (x86)\\Ledge App\\Ledge.exe\" --startup");

        string extracted = WindowsStartupService.ExtractExecutablePath(commandLine);
        extracted.Should().Be(@"C:\Program Files (x86)\Ledge App\Ledge.exe");
    }

    [Fact]
    public void F1_B4_StartupStatusCheck_MissingRegistryValue_ReturnsFalse()
    {
        // R1: Non-existent registry value returns false cleanly
        var fakeRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => @"C:\Ledge\Ledge.exe");

        startupService.IsStartupEnabled().Should().BeFalse();
    }

    [Fact]
    public void F1_B5_EnableStartup_WhenAlreadyEnabled_IsIdempotent()
    {
        // R1: Enabling startup repeatedly does not duplicate or corrupt registry entries
        var fakeRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(
            fakeRegistry,
            executablePathProvider: () => @"C:\Ledge\Ledge.exe");

        startupService.SetStartupEnabled(true).Should().BeTrue();
        startupService.SetStartupEnabled(true).Should().BeTrue();

        startupService.IsStartupEnabled().Should().BeTrue();
        fakeRegistry.GetValueDirectly("Ledge").Should().Be("\"C:\\Ledge\\Ledge.exe\" --startup");
    }
}
