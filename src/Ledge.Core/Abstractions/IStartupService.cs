namespace Ledge.Core.Abstractions;

public interface IStartupService
{
    bool IsStartupEnabled();
    bool SetStartupEnabled(bool enable, string? launchArguments = "--startup");
    string ExecutablePath { get; }
    bool CanConfigure { get; }
}
