namespace Ledge.Tests.Mocks;

using System;
using System.Collections.Generic;
using Ledge.Core.Abstractions;

public sealed class InMemoryRegistryProvider : IRegistryProvider
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool SimulateAccessDenied { get; set; }
    public bool ReturnNullKey { get; set; }

    public IRegistryKey? OpenRunKey(bool writable)
    {
        if (SimulateAccessDenied)
        {
            throw new UnauthorizedAccessException("Simulated registry access denied");
        }

        if (ReturnNullKey)
        {
            return null;
        }

        return new InMemoryRegistryKey(this, writable);
    }

    private sealed class InMemoryRegistryKey : IRegistryKey
    {
        private readonly InMemoryRegistryProvider _provider;
        private readonly bool _writable;

        public InMemoryRegistryKey(InMemoryRegistryProvider provider, bool writable)
        {
            _provider = provider;
            _writable = writable;
        }

        public string? GetStringValue(string name)
        {
            return _provider.Values.TryGetValue(name, out var val) ? val : null;
        }

        public void SetStringValue(string name, string value)
        {
            if (!_writable)
            {
                throw new UnauthorizedAccessException("Key opened as read-only");
            }
            _provider.Values[name] = value;
        }

        public void DeleteValue(string name)
        {
            if (!_writable)
            {
                throw new UnauthorizedAccessException("Key opened as read-only");
            }
            _provider.Values.Remove(name);
        }

        public void Dispose()
        {
        }
    }
}
