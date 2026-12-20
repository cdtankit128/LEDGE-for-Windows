namespace Ledge.Tests;

using System;
using Xunit;
using Ledge.Core.Services;
using InMemoryRegistryProvider = Ledge.Tests.Mocks.InMemoryRegistryProvider;

public class StartupServiceTests
{
    private const string TestExePath = @"C:\Program Files\Ledge\Ledge.exe";

    [Fact]
    public void IsStartupEnabled_WhenRegistryValueDoesNotExist_ReturnsFalse()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.False(startupService.IsStartupEnabled());
    }

    [Fact]
    public void IsStartupEnabled_WhenRegistryValueMatchesCurrentExecutable_ReturnsTrue()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        mockRegistry.Values["Ledge"] = $"\"{TestExePath}\" --startup";
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.True(startupService.IsStartupEnabled());
    }

    [Fact]
    public void IsStartupEnabled_WhenRegistryValuePointsToDifferentExecutable_ReturnsFalse()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        mockRegistry.Values["Ledge"] = "\"C:\\OtherApp\\Other.exe\" --startup";
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.False(startupService.IsStartupEnabled());
    }

    [Fact]
    public void SetStartupEnabled_EnableTrue_SetsProperlyQuotedCommandLineInRegistry()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        bool result = startupService.SetStartupEnabled(true, "--startup");

        Assert.True(result);
        Assert.True(mockRegistry.Values.ContainsKey("Ledge"));
        Assert.Equal($"\"{TestExePath}\" --startup", mockRegistry.Values["Ledge"]);
    }

    [Fact]
    public void SetStartupEnabled_EnableTrue_WithoutArguments_SetsOnlyQuotedPath()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        bool result = startupService.SetStartupEnabled(true, null);

        Assert.True(result);
        Assert.Equal($"\"{TestExePath}\"", mockRegistry.Values["Ledge"]);
    }

    [Fact]
    public void SetStartupEnabled_EnableFalse_RemovesRegistryValue()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        mockRegistry.Values["Ledge"] = $"\"{TestExePath}\" --startup";
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        bool result = startupService.SetStartupEnabled(false);

        Assert.True(result);
        Assert.False(mockRegistry.Values.ContainsKey("Ledge"));
        Assert.False(startupService.IsStartupEnabled());
    }

    [Fact]
    public void SetStartupEnabled_EnableFalse_WhenNotRegistered_SucceedsIdempotently()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        bool result = startupService.SetStartupEnabled(false);

        Assert.True(result);
        Assert.False(mockRegistry.Values.ContainsKey("Ledge"));
    }

    [Fact]
    public void SetStartupEnabled_EnableTrue_WhenAlreadyEnabled_IsIdempotent()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.True(startupService.SetStartupEnabled(true, "--startup"));
        Assert.True(startupService.SetStartupEnabled(true, "--startup"));
        Assert.Equal($"\"{TestExePath}\" --startup", mockRegistry.Values["Ledge"]);
    }

    [Fact]
    public void SetStartupEnabled_WhenPathHasQuotes_DoesNotDoubleQuote()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string alreadyQuoted = $"\"{TestExePath}\"";
        var startupService = new WindowsStartupService(mockRegistry, () => alreadyQuoted);

        startupService.SetStartupEnabled(true, "--startup");

        Assert.Equal($"\"{TestExePath}\" --startup", mockRegistry.Values["Ledge"]);
        Assert.True(startupService.IsStartupEnabled());
    }

    [Fact]
    public void IsStartupEnabled_WhenExecutablePathHasSurroundingQuotes_ReturnsTrueAfterSetStartupEnabled()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string quotedExePath = $"\"{TestExePath}\"";
        var service = new WindowsStartupService(mockRegistry, () => quotedExePath);

        bool setResult = service.SetStartupEnabled(true, "--startup");
        bool isEnabled = service.IsStartupEnabled();

        Assert.True(setResult);
        Assert.True(isEnabled);
    }

    [Fact]
    public void IsStartupEnabled_WhenExecutablePathHasLeadingAndTrailingWhitespace_ReturnsTrueAfterSetStartupEnabled()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string paddedExePath = $"   {TestExePath}   ";
        var service = new WindowsStartupService(mockRegistry, () => paddedExePath);

        bool setResult = service.SetStartupEnabled(true, "--startup");
        bool isEnabled = service.IsStartupEnabled();

        Assert.True(setResult);
        Assert.True(isEnabled);
    }

    [Fact]
    public void IsStartupEnabled_WhenExecutablePathHasBothSurroundingQuotesAndWhitespace_ReturnsTrueAfterSetStartupEnabled()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string quotedAndPadded = $"   \"{TestExePath}\"   ";
        var service = new WindowsStartupService(mockRegistry, () => quotedAndPadded);

        bool setResult = service.SetStartupEnabled(true, "--startup");
        bool isEnabled = service.IsStartupEnabled();

        Assert.True(setResult);
        Assert.True(isEnabled);
    }

    [Fact]
    public void IsStartupEnabled_WhenWhitespaceIsInsideQuotes_ReturnsTrueAfterSetStartupEnabled()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string insideQuotedSpaces = $"\"  {TestExePath}  \"";
        var service = new WindowsStartupService(mockRegistry, () => insideQuotedSpaces);

        bool setResult = service.SetStartupEnabled(true, "--startup");
        bool isEnabled = service.IsStartupEnabled();

        Assert.True(setResult);
        Assert.True(isEnabled);
    }

    [Fact]
    public void CanConfigure_WhenPathHasSurroundingQuotes_ReturnsTrue()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string quotedExePath = $"\"{TestExePath}\"";
        var service = new WindowsStartupService(mockRegistry, () => quotedExePath);

        Assert.True(service.CanConfigure);
    }

    [Fact]
    public void SetStartupEnabled_WhenPathHasUnicode_PreservesCharacters()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string unicodePath = @"C:\Users\ÜberUser\App\Ledge.exe";
        var startupService = new WindowsStartupService(mockRegistry, () => unicodePath);

        startupService.SetStartupEnabled(true, "--startup");

        Assert.Equal($"\"{unicodePath}\" --startup", mockRegistry.Values["Ledge"]);
        Assert.True(startupService.IsStartupEnabled());
    }

    [Fact]
    public void SetStartupEnabled_WhenRegistryAccessDenied_ReturnsFalseWithoutThrowing()
    {
        var mockRegistry = new InMemoryRegistryProvider { SimulateAccessDenied = true };
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        bool result = startupService.SetStartupEnabled(true, "--startup");

        Assert.False(result);
    }

    [Fact]
    public void CanConfigure_WhenRegistryIsWritableAndPathValid_ReturnsTrue()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.True(startupService.CanConfigure);
    }

    [Fact]
    public void CanConfigure_WhenRegistryAccessFails_ReturnsFalse()
    {
        var mockRegistry = new InMemoryRegistryProvider { SimulateAccessDenied = true };
        var startupService = new WindowsStartupService(mockRegistry, () => TestExePath);

        Assert.False(startupService.CanConfigure);
    }

    [Fact]
    public void CanConfigure_WhenExecutablePathIsNullOrEmpty_ReturnsFalse()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => null);

        Assert.False(startupService.CanConfigure);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("   \"\"   ")]
    [InlineData("\"\"\"\"")]
    [InlineData(" \" \" ")]
    [InlineData("\t\"\r\n\" \t")]
    public void SetStartupEnabled_WhenExecutablePathIsQuoteOnlyOrWhitespace_ReturnsFalseAndDoesNotWriteRegistry(string invalidPath)
    {
        var mockRegistry = new InMemoryRegistryProvider();
        var startupService = new WindowsStartupService(mockRegistry, () => invalidPath);

        bool result = startupService.SetStartupEnabled(true, "--startup");

        Assert.False(result);
        Assert.False(mockRegistry.Values.ContainsKey("Ledge"));
        Assert.False(startupService.IsStartupEnabled());
        Assert.False(startupService.CanConfigure);
    }

    [Fact]
    public void SetStartupEnabled_WhenExecutablePathHasInterspersedQuotesAndWhitespace_StripsCleanlyAndEnables()
    {
        var mockRegistry = new InMemoryRegistryProvider();
        string messyPath = $" \" \" {TestExePath} \" \" ";
        var startupService = new WindowsStartupService(mockRegistry, () => messyPath);

        Assert.True(startupService.CanConfigure);
        bool result = startupService.SetStartupEnabled(true, "--startup");

        Assert.True(result);
        Assert.True(mockRegistry.Values.ContainsKey("Ledge"));
        Assert.Equal($"\"{TestExePath}\" --startup", mockRegistry.Values["Ledge"]);
        Assert.True(startupService.IsStartupEnabled());
    }

    [Theory]
    [InlineData("\"\"", "\"\"")]
    [InlineData("\"   \"", "\"\"")]
    [InlineData(" \" \" ", "\"\"")]
    [InlineData(" \" \" C:\\App\\app.exe \" \" ", "\"C:\\App\\app.exe\"")]
    public void BuildCommandLine_StripsQuotesAndWhitespaceSymmetrically(string inputPath, string expectedQuotedExe)
    {
        string result = WindowsStartupService.BuildCommandLine(inputPath, null);
        Assert.Equal(expectedQuotedExe, result);
    }
}
