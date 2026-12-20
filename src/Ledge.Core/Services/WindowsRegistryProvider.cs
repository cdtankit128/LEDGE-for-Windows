namespace Ledge.Core.Services;

using System;
using Microsoft.Win32;
using Ledge.Core.Abstractions;

/// <summary>
/// Production registry provider targeting HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// </summary>
public sealed class WindowsRegistryProvider : IRegistryProvider
{
    public const string DefaultRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly string _subKeyPath;

    public WindowsRegistryProvider(string subKeyPath = DefaultRunSubKey)
    {
        _subKeyPath = subKeyPath;
    }

    public IRegistryKey? OpenRunKey(bool writable)
    {
        try
        {
            var key = Registry.CurrentUser.OpenSubKey(_subKeyPath, writable);
            return key != null ? new WindowsRegistryKeyWrapper(key) : null;
        }
        catch
        {
            return null;
        }
    }

    private sealed class WindowsRegistryKeyWrapper : IRegistryKey
    {
        private readonly RegistryKey _key;

        public WindowsRegistryKeyWrapper(RegistryKey key)
        {
            _key = key;
        }

        public string? GetStringValue(string name)
        {
            return _key.GetValue(name) as string;
        }

        public void SetStringValue(string name, string value)
        {
            _key.SetValue(name, value, RegistryValueKind.String);
        }

        public void DeleteValue(string name)
        {
            try
            {
                _key.DeleteValue(name, throwOnMissingValue: false);
            }
            catch (ArgumentException)
            {
                // Value does not exist - idempotent success
            }
        }

        public void Dispose()
        {
            _key.Dispose();
        }
    }
}
