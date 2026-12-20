using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ledge.Core.Abstractions;
using Ledge.Core.Models;

namespace Ledge.Core.Services;

/// <summary>
/// Thread-safe JSON settings service with atomic file operations and automatic corrupt file recovery.
/// </summary>
public sealed class JsonSettingsService : ISettingsService, IDisposable
{
    private readonly string _filePath;
    private readonly object _syncLock = new();
    private readonly SemaphoreSlim _fileLock = new(1, 1);
    private AppSettings _current;
    private bool _disposed;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public event Action<AppSettings, string>? SettingChanged;

    public static string DefaultSettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ledge");

    public static string DefaultSettingsFilePath =>
        Path.Combine(DefaultSettingsDirectory, "settings.json");

    public string FilePath => _filePath;

    public AppSettings Current
    {
        get
        {
            lock (_syncLock)
            {
                return _current.Clone();
            }
        }
    }

    public JsonSettingsService() : this(DefaultSettingsFilePath)
    {
    }

    public JsonSettingsService(string? settingsFilePath)
    {
        _filePath = string.IsNullOrWhiteSpace(settingsFilePath)
            ? DefaultSettingsFilePath
            : settingsFilePath;

        _current = new AppSettings();
        _current.Sanitize();

        Reload();
    }

    public void Update(Action<AppSettings> updateAction)
    {
        ArgumentNullException.ThrowIfNull(updateAction);

        AppSettings before;
        AppSettings snapshot;
        List<string> changedProperties = new();

        lock (_syncLock)
        {
            before = _current.Clone();
            updateAction(_current);
            _current.Sanitize();
            snapshot = _current.Clone();

            if (before.TopOffsetDelta != snapshot.TopOffsetDelta) changedProperties.Add(nameof(AppSettings.TopOffsetDelta));
            if (before.HorizontalOffset != snapshot.HorizontalOffset) changedProperties.Add(nameof(AppSettings.HorizontalOffset));
            if (before.CollapsedWidth != snapshot.CollapsedWidth) changedProperties.Add(nameof(AppSettings.CollapsedWidth));
            if (before.CollapsedHeight != snapshot.CollapsedHeight) changedProperties.Add(nameof(AppSettings.CollapsedHeight));
            if (before.ExpandedWidth != snapshot.ExpandedWidth) changedProperties.Add(nameof(AppSettings.ExpandedWidth));
            if (before.ExpandedHeight != snapshot.ExpandedHeight) changedProperties.Add(nameof(AppSettings.ExpandedHeight));
            if (before.Opacity != snapshot.Opacity) changedProperties.Add(nameof(AppSettings.Opacity));
            if (before.AcrylicEnabled != snapshot.AcrylicEnabled) changedProperties.Add(nameof(AppSettings.AcrylicEnabled));
            if (before.AudioSensitivity != snapshot.AudioSensitivity) changedProperties.Add(nameof(AppSettings.AudioSensitivity));
            if (before.IsPinned != snapshot.IsPinned) changedProperties.Add(nameof(AppSettings.IsPinned));
            if (before.LaunchOnStartup != snapshot.LaunchOnStartup) changedProperties.Add(nameof(AppSettings.LaunchOnStartup));
            if (before.AutoHideInFullScreen != snapshot.AutoHideInFullScreen) changedProperties.Add(nameof(AppSettings.AutoHideInFullScreen));
            if (before.KeepVisibleInBorderlessFullScreen != snapshot.KeepVisibleInBorderlessFullScreen) changedProperties.Add(nameof(AppSettings.KeepVisibleInBorderlessFullScreen));
            if (before.IdleMode != snapshot.IdleMode) changedProperties.Add(nameof(AppSettings.IdleMode));
            if (before.AutoFadeTimeoutSeconds != snapshot.AutoFadeTimeoutSeconds) changedProperties.Add(nameof(AppSettings.AutoFadeTimeoutSeconds));
            if (before.AdaptiveFramerateEnabled != snapshot.AdaptiveFramerateEnabled) changedProperties.Add(nameof(AppSettings.AdaptiveFramerateEnabled));
            if (before.BatterySaverOptimizationEnabled != snapshot.BatterySaverOptimizationEnabled) changedProperties.Add(nameof(AppSettings.BatterySaverOptimizationEnabled));
            if (before.DynamicAlbumColorEnabled != snapshot.DynamicAlbumColorEnabled) changedProperties.Add(nameof(AppSettings.DynamicAlbumColorEnabled));
            if (before.UseOpaqueGlassFallback != snapshot.UseOpaqueGlassFallback) changedProperties.Add(nameof(AppSettings.UseOpaqueGlassFallback));
            if (before.TaskbarGlassEnabled != snapshot.TaskbarGlassEnabled) changedProperties.Add(nameof(AppSettings.TaskbarGlassEnabled));
            if (!string.Equals(before.ClockFormat, snapshot.ClockFormat, StringComparison.Ordinal)) changedProperties.Add(nameof(AppSettings.ClockFormat));
            if (!string.Equals(before.DateFormat, snapshot.DateFormat, StringComparison.Ordinal)) changedProperties.Add(nameof(AppSettings.DateFormat));
        }

        // Persist immediately to disk so settings are NEVER lost on system restart, reboot, or abrupt termination
        try
        {
            _fileLock.Wait();
            try
            {
                WriteFileAtomically(snapshot);
            }
            finally
            {
                _fileLock.Release();
            }
        }
        catch (Exception)
        {
            // Disk write failure must not crash in-memory state
        }

        // Fire reactive events outside lock
        if (changedProperties.Count > 0)
        {
            foreach (var prop in changedProperties)
            {
                SettingChanged?.Invoke(snapshot, prop);
            }
        }
    }

    public async Task SaveAsync()
    {
        AppSettings snapshot;
        lock (_syncLock)
        {
            snapshot = _current.Clone();
        }

        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            WriteFileAtomically(snapshot);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public void Reload()
    {
        _fileLock.Wait();
        AppSettings loaded;
        try
        {
            bool exists = false;
            try
            {
                exists = File.Exists(_filePath);
            }
            catch
            {
                exists = false;
            }

            if (!exists)
            {
                loaded = new AppSettings();
                loaded.Sanitize();
                TryWriteFileAtomically(loaded);
            }
            else
            {
                try
                {
                    var fileInfo = new FileInfo(_filePath);
                    if (fileInfo.Length == 0)
                    {
                        BackupCorruptFile();
                        loaded = new AppSettings();
                        loaded.Sanitize();
                        TryWriteFileAtomically(loaded);
                    }
                    else
                    {
                        var json = File.ReadAllText(_filePath);
                        if (string.IsNullOrWhiteSpace(json))
                        {
                            BackupCorruptFile();
                            loaded = new AppSettings();
                            loaded.Sanitize();
                            TryWriteFileAtomically(loaded);
                        }
                        else
                        {
                            loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
                            loaded.Sanitize();
                        }
                    }
                }
                catch (Exception)
                {
                    BackupCorruptFile();
                    loaded = new AppSettings();
                    loaded.Sanitize();
                    TryWriteFileAtomically(loaded);
                }
            }
        }
        finally
        {
            _fileLock.Release();
        }

        lock (_syncLock)
        {
            _current = loaded;
        }

        SettingChanged?.Invoke(Current, "All");
    }

    private void TryWriteFileAtomically(AppSettings settings)
    {
        try
        {
            WriteFileAtomically(settings);
        }
        catch (Exception)
        {
            // Best-effort disk write during recovery/initialization;
            // disk failure must not prevent falling back to safe in-memory defaults.
        }
    }

    private void WriteFileAtomically(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _filePath + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(tempPath, json);

            File.Move(tempPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup
                }
            }
        }
    }

    private void BackupCorruptFile()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var corruptPath = _filePath + ".corrupt";
                var bakPath = _filePath + ".bak";

                TryRemoveReadOnly(corruptPath);
                TryRemoveReadOnly(bakPath);

                // Create both .corrupt and .bak for cross-milestone test compatibility
                File.Copy(_filePath, corruptPath, overwrite: true);
                File.Copy(_filePath, bakPath, overwrite: true);
            }
        }
        catch (Exception)
        {
            // Best effort corrupt backup preservation; locked or unreadable files must not crash recovery
        }
    }

    private static void TryRemoveReadOnly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var attrs = File.GetAttributes(path);
                if (attrs.HasFlag(FileAttributes.ReadOnly))
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }
            }
        }
        catch
        {
            // Best-effort attribute clearing
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _fileLock.Dispose();
            _disposed = true;
        }
    }
}
