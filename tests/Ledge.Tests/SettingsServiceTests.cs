namespace Ledge.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using Ledge.Core.Models;
using Ledge.Core.Services;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _testDirectory;

    public SettingsServiceTests()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "LedgeTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDirectory))
            {
                foreach (var file in Directory.EnumerateFiles(_testDirectory, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }
                    catch
                    {
                    }
                }
                Directory.Delete(_testDirectory, recursive: true);
            }
        }
        catch
        {
            // Test cleanup best-effort
        }
    }

    private string GetTempSettingsPath() => Path.Combine(_testDirectory, "settings.json");

    [Fact]
    public void AppSettings_DefaultValues_MatchSpecification()
    {
        var settings = new AppSettings();

        Assert.Equal(0.0, settings.TopOffsetDelta);
        Assert.Equal(0.0, settings.HorizontalOffset);
        Assert.Equal(220.0, settings.CollapsedWidth);
        Assert.Equal(42.0, settings.CollapsedHeight);
        Assert.Equal(510.0, settings.ExpandedWidth);
        Assert.Equal(180.0, settings.ExpandedHeight);
        Assert.Equal(0.85, settings.Opacity);
        Assert.True(settings.AcrylicEnabled);
        Assert.Equal(1.0f, settings.AudioSensitivity);
        Assert.False(settings.IsPinned);
        Assert.False(settings.LaunchOnStartup);
        Assert.Equal("t", settings.ClockFormat);
        Assert.Equal("D", settings.DateFormat);
    }

    [Fact]
    public void AppSettings_Sanitize_ClampsExtremeValues()
    {
        var settings = new AppSettings
        {
            Opacity = 1.5,
            AudioSensitivity = -1.0f,
            CollapsedWidth = -50.0,
            CollapsedHeight = 5.0,
            ClockFormat = ""
        };

        settings.Sanitize();

        Assert.Equal(1.0, settings.Opacity);
        Assert.Equal(0.01f, settings.AudioSensitivity);
        Assert.Equal(50.0, settings.CollapsedWidth);
        Assert.Equal(20.0, settings.CollapsedHeight);
        Assert.Equal("t", settings.ClockFormat);
    }

    [Fact]
    public void JsonSerialization_RoundtripsSuccessfully()
    {
        var settings = new AppSettings
        {
            TopOffsetDelta = 12.0,
            HorizontalOffset = -5.0,
            Opacity = 0.75,
            AudioSensitivity = 2.5f,
            IsPinned = true,
            ClockFormat = "HH:mm"
        };

        var json = JsonSerializer.Serialize(settings);
        var deserialized = JsonSerializer.Deserialize<AppSettings>(json);

        Assert.NotNull(deserialized);
        Assert.Equal(12.0, deserialized.TopOffsetDelta);
        Assert.Equal(-5.0, deserialized.HorizontalOffset);
        Assert.Equal(0.75, deserialized.Opacity);
        Assert.Equal(2.5f, deserialized.AudioSensitivity);
        Assert.True(deserialized.IsPinned);
        Assert.Equal("HH:mm", deserialized.ClockFormat);
    }

    [Fact]
    public void JsonSettingsService_WhenFileDoesNotExist_CreatesDefaultSettingsFile()
    {
        var path = GetTempSettingsPath();
        using var service = new JsonSettingsService(path);

        Assert.True(File.Exists(path));
        Assert.Equal(0.85, service.Current.Opacity);
        Assert.Equal(220.0, service.Current.CollapsedWidth);
    }

    [Fact]
    public async Task JsonSettingsService_SaveAsync_PersistsAtomicallyWithoutOrphanedTmp()
    {
        var path = GetTempSettingsPath();
        using var service = new JsonSettingsService(path);

        service.Update(s => s.Opacity = 0.5);
        await service.SaveAsync();

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));

        var content = File.ReadAllText(path);
        Assert.Contains("\"Opacity\": 0.5", content);
    }

    [Fact]
    public async Task JsonSettingsService_Reload_RestoresPersistedModifications()
    {
        var path = GetTempSettingsPath();
        using (var service1 = new JsonSettingsService(path))
        {
            service1.Update(s =>
            {
                s.TopOffsetDelta = 25.0;
                s.IsPinned = true;
            });
            await service1.SaveAsync();
        }

        using (var service2 = new JsonSettingsService(path))
        {
            Assert.Equal(25.0, service2.Current.TopOffsetDelta);
            Assert.True(service2.Current.IsPinned);
        }
    }

    [Fact]
    public void JsonSettingsService_CorruptJson_RecoversToDefaultAndPreservesCorruptBackup()
    {
        var path = GetTempSettingsPath();
        File.WriteAllText(path, "{ corrupted json syntax: true, [");

        using var service = new JsonSettingsService(path);

        Assert.NotNull(service.Current);
        Assert.Equal(0.85, service.Current.Opacity);
        Assert.True(File.Exists(path + ".corrupt"));
        Assert.Equal("{ corrupted json syntax: true, [", File.ReadAllText(path + ".corrupt"));
    }

    [Fact]
    public void JsonSettingsService_EmptyFile_RecoversToDefault()
    {
        var path = GetTempSettingsPath();
        File.WriteAllText(path, "");

        using var service = new JsonSettingsService(path);

        Assert.NotNull(service.Current);
        Assert.Equal(0.85, service.Current.Opacity);
    }

    [Fact]
    public void JsonSettingsService_PartialJson_RetainsDefaultsForMissingProperties()
    {
        var path = GetTempSettingsPath();
        File.WriteAllText(path, "{\"Opacity\": 0.60}");

        using var service = new JsonSettingsService(path);

        Assert.Equal(0.60, service.Current.Opacity);
        Assert.Equal(220.0, service.Current.CollapsedWidth);
        Assert.Equal("t", service.Current.ClockFormat);
    }

    [Fact]
    public void JsonSettingsService_Update_FiresSettingChangedWithPropertyName()
    {
        var path = GetTempSettingsPath();
        using var service = new JsonSettingsService(path);

        var events = new List<(AppSettings Settings, string PropertyName)>();
        service.SettingChanged += (s, prop) => events.Add((s, prop));

        service.Update(s => s.Opacity = 0.4);

        Assert.Single(events);
        Assert.Equal(nameof(AppSettings.Opacity), events[0].PropertyName);
        Assert.Equal(0.4, events[0].Settings.Opacity);

        events.Clear();
        service.Update(s =>
        {
            s.TopOffsetDelta = 10.0;
            s.IsPinned = true;
        });

        Assert.Equal(2, events.Count);
        Assert.Contains(events, e => e.PropertyName == nameof(AppSettings.TopOffsetDelta));
        Assert.Contains(events, e => e.PropertyName == nameof(AppSettings.IsPinned));
    }

    [Fact]
    public void JsonSettingsService_Update_ImmediatelyPersistsToDisk()
    {
        var path = GetTempSettingsPath();
        using (var service = new JsonSettingsService(path))
        {
            service.Update(s => s.Opacity = 0.65);
        }

        // Without calling SaveAsync(), reloading in a fresh instance restores persisted modification
        using (var service2 = new JsonSettingsService(path))
        {
            Assert.Equal(0.65, service2.Current.Opacity);
        }
    }

    [Fact]
    public async Task JsonSettingsService_ConcurrentUpdates_DoNotCorruptFileOrThrow()
    {
        var path = GetTempSettingsPath();
        using var service = new JsonSettingsService(path);

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            service.Update(s => s.TopOffsetDelta = i);
            await service.SaveAsync();
        }));

        await Task.WhenAll(tasks);

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));

        var content = File.ReadAllText(path);
        var parsed = JsonSerializer.Deserialize<AppSettings>(content);
        Assert.NotNull(parsed);
    }

    [Fact]
    public void JsonSettingsService_WhenFileIsLocked_FallsBackToDefaultWithoutThrowing()
    {
        var path = GetTempSettingsPath();
        File.WriteAllText(path, "{ corrupt locked json: [");

        using (var lockStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            using var service = new JsonSettingsService(path);

            Assert.NotNull(service.Current);
            Assert.Equal(0.85, service.Current.Opacity);
            Assert.Equal(220.0, service.Current.CollapsedWidth);

            // Verify Reload() is also resilient when the file is locked
            service.Reload();
            Assert.Equal(0.85, service.Current.Opacity);
        }
    }

    [Fact]
    public void JsonSettingsService_WhenPathIsInaccessible_FallsBackToDefaultWithoutThrowing()
    {
        // 1. Inaccessible volume drive (as detected in stress testing)
        var drivePath = @"Z:\nonexistent_volume_drive_ledge_" + Guid.NewGuid().ToString("N") + @"\settings.json";
        using (var service1 = new JsonSettingsService(drivePath))
        {
            Assert.NotNull(service1.Current);
            Assert.Equal(0.85, service1.Current.Opacity);
            Assert.Equal(220.0, service1.Current.CollapsedWidth);
        }

        // 2. Inaccessible directory path whose parent is an existing file
        var blockingFile = Path.Combine(_testDirectory, "blocker_" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(blockingFile, "not a directory");
        var pathUnderFile = Path.Combine(blockingFile, "settings.json");
        using (var service2 = new JsonSettingsService(pathUnderFile))
        {
            Assert.NotNull(service2.Current);
            Assert.Equal(0.85, service2.Current.Opacity);
            Assert.Equal(220.0, service2.Current.CollapsedWidth);
        }
    }

    [Fact]
    public void JsonSettingsService_WhenCorruptFileIsReadOnly_FallsBackToDefaultWithoutThrowing()
    {
        var path = GetTempSettingsPath();
        File.WriteAllText(path, "{ invalid corrupt read-only json [");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        try
        {
            using var service = new JsonSettingsService(path);

            Assert.NotNull(service.Current);
            Assert.Equal(0.85, service.Current.Opacity);
            Assert.Equal(220.0, service.Current.CollapsedWidth);
        }
        finally
        {
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
