namespace Ledge.Core.Abstractions;

/// <summary>
/// Abstraction for interacting with a Windows Registry key.
/// </summary>
public interface IRegistryKey : IDisposable
{
    string? GetStringValue(string name);
    void SetStringValue(string name, string value);
    void DeleteValue(string name);
}

/// <summary>
/// Abstraction for accessing Windows Run registry keys without direct Win32 coupling.
/// </summary>
public interface IRegistryProvider
{
    IRegistryKey? OpenRunKey(bool writable);
}
