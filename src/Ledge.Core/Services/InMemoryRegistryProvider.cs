using Ledge.Core.Abstractions;

namespace Ledge.Core.Services;

public sealed class InMemoryRegistryProvider : IRegistryProvider
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Values => _values;

    public bool SimulateAccessDenied { get; set; }
    public bool ReturnNullKey { get; set; }

    public IRegistryKey? OpenRunKey(bool writable)
    {
        if (SimulateAccessDenied)
            throw new UnauthorizedAccessException("Simulated registry access denied.");

        if (ReturnNullKey)
            return null;

        return new InMemoryRegistryKey(this, writable);
    }

    public void SetValueDirectly(string name, string value)
    {
        _values[name] = value;
    }

    public string? GetValueDirectly(string name)
    {
        return _values.TryGetValue(name, out var val) ? val : null;
    }

    public bool ContainsValue(string name)
    {
        return _values.ContainsKey(name);
    }

    private sealed class InMemoryRegistryKey : IRegistryKey
    {
        private readonly InMemoryRegistryProvider _owner;
        private readonly bool _writable;

        public InMemoryRegistryKey(InMemoryRegistryProvider owner, bool writable)
        {
            _owner = owner;
            _writable = writable;
        }

        public string? GetStringValue(string name)
        {
            return _owner._values.TryGetValue(name, out var val) ? val : null;
        }

        public void SetStringValue(string name, string value)
        {
            if (!_writable)
            {
                throw new UnauthorizedAccessException("Key opened as read-only.");
            }
            _owner._values[name] = value;
        }

        public void DeleteValue(string name)
        {
            if (!_writable)
            {
                throw new UnauthorizedAccessException("Key opened as read-only.");
            }
            _owner._values.Remove(name);
        }

        public void Dispose()
        {
        }
    }
}
