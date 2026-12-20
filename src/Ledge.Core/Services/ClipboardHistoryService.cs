namespace Ledge.Core.Services;

using System;
using System.Collections.Generic;
using System.Linq;

public interface IClipboardHistoryService
{
    IReadOnlyList<string> Items { get; }
    event Action? ItemsChanged;
    void AddClip(string text);
    void RemoveClip(string text);
    void Clear();
}

public sealed class ClipboardHistoryService : IClipboardHistoryService
{
    private const int MaxItems = 15;
    private readonly object _lock = new();
    private readonly List<string> _items = new();

    public IReadOnlyList<string> Items
    {
        get
        {
            lock (_lock)
            {
                return _items.ToList();
            }
        }
    }

    public event Action? ItemsChanged;

    public void AddClip(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        lock (_lock)
        {
            // Move existing duplicate to top
            _items.Remove(text);
            _items.Insert(0, text);

            if (_items.Count > MaxItems)
            {
                _items.RemoveAt(_items.Count - 1);
            }
        }

        ItemsChanged?.Invoke();
    }

    public void RemoveClip(string text)
    {
        lock (_lock)
        {
            if (_items.Remove(text))
            {
                ItemsChanged?.Invoke();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _items.Clear();
        }

        ItemsChanged?.Invoke();
    }
}
