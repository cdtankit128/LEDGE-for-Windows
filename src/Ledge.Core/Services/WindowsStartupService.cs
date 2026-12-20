namespace Ledge.Core.Services;

using System;
using System.IO;
using System.Linq;
using Ledge.Core.Abstractions;

/// <summary>
/// Windows Startup Service implementing IStartupService.
/// Manages HKCU Run entry with proper command-line quoting and testable dependency hooks.
/// </summary>
public class WindowsStartupService : IStartupService
{
    public const string DefaultValueName = "Ledge";
    private readonly IRegistryProvider _registryProvider;
    private readonly Func<string?> _executablePathProvider;
    private readonly string _valueName;

    public string ExecutablePath => _executablePathProvider() ?? string.Empty;

    public bool CanConfigure
    {
        get
        {
            var exePath = ExecutablePath;
            if (string.IsNullOrWhiteSpace(exePath))
                return false;

            string cleanExePath = exePath.Trim(' ', '\"', '\t', '\r', '\n');
            if (string.IsNullOrWhiteSpace(cleanExePath))
                return false;

            try
            {
                using var key = _registryProvider.OpenRunKey(writable: true);
                return key != null;
            }
            catch
            {
                return false;
            }
        }
    }

    public WindowsStartupService() 
        : this(registryProvider: null, executablePathProvider: null, valueName: DefaultValueName)
    {
    }

    public WindowsStartupService(
        IRegistryProvider? registryProvider = null,
        Func<string?>? executablePathProvider = null,
        string valueName = DefaultValueName)
    {
        _registryProvider = registryProvider ?? new WindowsRegistryProvider();
        _executablePathProvider = executablePathProvider ?? GetDefaultExecutablePath;
        _valueName = string.IsNullOrWhiteSpace(valueName) ? DefaultValueName : valueName;
    }

    public bool IsStartupEnabled()
    {
        try
        {
            var exePath = ExecutablePath;
            if (string.IsNullOrWhiteSpace(exePath))
                return false;

            string cleanExePath = exePath.Trim(' ', '\"', '\t', '\r', '\n');
            if (string.IsNullOrWhiteSpace(cleanExePath))
                return false;

            using var key = _registryProvider.OpenRunKey(writable: false);
            if (key == null)
                return false;

            var registeredValue = key.GetStringValue(_valueName);
            if (string.IsNullOrWhiteSpace(registeredValue))
                return false;

            string registeredExe = ExtractExecutablePath(registeredValue);
            if (string.IsNullOrWhiteSpace(registeredExe))
                return false;

            try
            {
                return string.Equals(
                    Path.GetFullPath(registeredExe),
                    Path.GetFullPath(cleanExePath),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return registeredValue.Contains(cleanExePath, StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            return false;
        }
    }

    public bool SetStartupEnabled(bool enable, string? launchArguments = "--startup")
    {
        try
        {
            using var key = _registryProvider.OpenRunKey(writable: true);
            if (key == null)
                return false;

            if (enable)
            {
                var exePath = ExecutablePath;
                if (string.IsNullOrWhiteSpace(exePath))
                    return false;

                string cleanExePath = exePath.Trim(' ', '\"', '\t', '\r', '\n');
                if (string.IsNullOrWhiteSpace(cleanExePath))
                    return false;

                string command = BuildCommandLine(cleanExePath, launchArguments);
                key.SetStringValue(_valueName, command);
                return true;
            }
            else
            {
                key.DeleteValue(_valueName);
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Checks whether command-line arguments indicate a launch triggered by Windows startup (--startup).
    /// </summary>
    public static bool IsStartupLaunch(string[]? args)
    {
        if (args == null || args.Length == 0)
        {
            return false;
        }

        return args.Any(a => !string.IsNullOrWhiteSpace(a) && 
            string.Equals(a.Trim(), "--startup", StringComparison.OrdinalIgnoreCase));
    }

    public static string BuildCommandLine(string exePath, string? launchArguments)
    {
        string cleanExePath = exePath.Trim(' ', '\"', '\t', '\r', '\n');
        string quotedExe = $"\"{cleanExePath}\"";

        if (string.IsNullOrWhiteSpace(launchArguments))
        {
            return quotedExe;
        }

        return $"{quotedExe} {launchArguments.Trim()}";
    }

    public static string ExtractExecutablePath(string commandLine)
    {
        var trimmed = commandLine.Trim();
        if (trimmed.StartsWith('\"'))
        {
            int closingQuote = trimmed.IndexOf('\"', 1);
            if (closingQuote > 1)
            {
                return trimmed.Substring(1, closingQuote - 1).Trim();
            }
        }

        int spaceIndex = trimmed.IndexOf(' ');
        return spaceIndex > 0 ? trimmed.Substring(0, spaceIndex).Trim() : trimmed;
    }

    private static string GetDefaultExecutablePath()
    {
        var path = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        try
        {
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            path = process.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }
        }
        catch
        {
        }

        return AppContext.BaseDirectory;
    }
}
