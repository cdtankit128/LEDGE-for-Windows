using System.Text.Json;
using Ledge.Core.Models;
using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F2_SettingsPersistenceTests
{
    [Fact]
    public void F2_1_DefaultSettings_GeneratedWhenMissing()
    {
        using var fixture = new TemporarySettingsFixture();
        fixture.FileExists.Should().BeFalse();

        var settingsService = new JsonSettingsService(fixture.SettingsPath);

        fixture.FileExists.Should().BeTrue("settings file must be automatically generated if missing");
        settingsService.Current.Should().NotBeNull();
        settingsService.Current.CollapsedWidth.Should().Be(220.0);
    }

    [Fact]
    public void F2_2_AppSettings_DeserializesAllDefaultsAccurately()
    {
        using var fixture = new TemporarySettingsFixture();
        var service = new JsonSettingsService(fixture.SettingsPath);
        var current = service.Current;

        // Verify default schema contracts
        current.TopOffsetDelta.Should().Be(0.0);
        current.HorizontalOffset.Should().Be(0.0);
        current.CollapsedWidth.Should().Be(220.0);
        current.CollapsedHeight.Should().Be(42.0);
        current.ExpandedWidth.Should().Be(510.0);
        current.ExpandedHeight.Should().Be(180.0);
        current.Opacity.Should().Be(0.85);
        current.AcrylicEnabled.Should().BeTrue();
        current.AudioSensitivity.Should().Be(1.0f);
        current.IsPinned.Should().BeFalse();
        current.LaunchOnStartup.Should().BeFalse();
        current.ClockFormat.Should().Be("t");
        current.DateFormat.Should().Be("D");
    }

    [Fact]
    public async Task F2_3_UpdateSetting_PersistsToDiskAsValidJson()
    {
        using var fixture = new TemporarySettingsFixture();
        var service = new JsonSettingsService(fixture.SettingsPath);

        service.Update(s =>
        {
            s.TopOffsetDelta = 15.0;
            s.Opacity = 0.90;
        });

        await service.SaveAsync();

        string json = fixture.ReadCurrentJson();
        json.Should().NotBeNullOrWhiteSpace();

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("TopOffsetDelta").GetDouble().Should().Be(15.0);
        doc.RootElement.GetProperty("Opacity").GetDouble().Should().Be(0.90);
    }

    [Fact]
    public void F2_4_SettingUpdates_FiresReactiveSettingChangedEvent()
    {
        using var fixture = new TemporarySettingsFixture();
        var service = new JsonSettingsService(fixture.SettingsPath);

        var triggeredProperties = new List<string>();
        service.SettingChanged += (settings, propertyName) =>
        {
            triggeredProperties.Add(propertyName);
        };

        service.Update(s =>
        {
            s.AudioSensitivity = 2.5f;
            s.IsPinned = true;
        });

        triggeredProperties.Should().Contain(nameof(AppSettings.AudioSensitivity));
        triggeredProperties.Should().Contain(nameof(AppSettings.IsPinned));
    }

    [Fact]
    public void F2_5_ReloadSettings_RestoresLatestPersistedModifications()
    {
        using var fixture = new TemporarySettingsFixture();
        var service1 = new JsonSettingsService(fixture.SettingsPath);

        // Modify settings on disk externally
        var modifiedSettings = new AppSettings
        {
            TopOffsetDelta = 22.0,
            Opacity = 0.75,
            ClockFormat = "HH:mm"
        };
        string modifiedJson = JsonSerializer.Serialize(modifiedSettings, new JsonSerializerOptions { WriteIndented = true });
        fixture.WriteRawJson(modifiedJson);

        service1.Reload();

        service1.Current.TopOffsetDelta.Should().Be(22.0);
        service1.Current.Opacity.Should().Be(0.75);
        service1.Current.ClockFormat.Should().Be("HH:mm");
    }

    [Fact]
    public async Task F2_6_AtomicSave_LeavesNoOrphanedTmpFiles()
    {
        using var fixture = new TemporarySettingsFixture();
        var service = new JsonSettingsService(fixture.SettingsPath);

        for (int i = 0; i < 5; i++)
        {
            service.Update(s => s.HorizontalOffset = i * 10.0);
            await service.SaveAsync();
        }

        string tempFile = fixture.SettingsPath + ".tmp";
        File.Exists(tempFile).Should().BeFalse("atomic write must delete or move .tmp files without leaving orphans");
    }
}
