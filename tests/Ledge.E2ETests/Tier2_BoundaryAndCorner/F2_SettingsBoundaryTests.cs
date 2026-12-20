using System.Text.Json;
using Ledge.Core.Models;
using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F2_SettingsBoundaryTests
{
    [Fact]
    public void F2_B1_EmptySettingsFile_0Bytes_RecoversToDefault()
    {
        // R5: 0-byte file recovers cleanly to schema default settings
        using var fixture = new TemporarySettingsFixture();
        fixture.CreateEmptyFile();
        fixture.FileExists.Should().BeTrue();

        var service = new JsonSettingsService(fixture.SettingsPath);

        service.Current.Should().NotBeNull();
        service.Current.CollapsedWidth.Should().Be(220.0);
        service.Current.Opacity.Should().Be(0.85);
        fixture.BackupExists.Should().BeTrue("corrupt/empty file should be backed up to .bak");
    }

    [Fact]
    public void F2_B2_CorruptedJson_RecoversToDefault()
    {
        // R5: Malformed JSON recovers cleanly to schema defaults
        using var fixture = new TemporarySettingsFixture();
        fixture.CorruptFile();

        var service = new JsonSettingsService(fixture.SettingsPath);

        service.Current.Should().NotBeNull();
        service.Current.CollapsedHeight.Should().Be(42.0);
        fixture.BackupExists.Should().BeTrue();
    }

    [Fact]
    public void F2_B3_PartiallyMissingJson_UsesSchemaDefaults()
    {
        // R5: Partial JSON retains defaults for unspecified properties
        using var fixture = new TemporarySettingsFixture();
        fixture.WriteRawJson("{\n  \"TopOffsetDelta\": 10.0\n}");

        var service = new JsonSettingsService(fixture.SettingsPath);

        service.Current.TopOffsetDelta.Should().Be(10.0);
        // Omitted properties should have default values
        service.Current.CollapsedWidth.Should().Be(220.0);
        service.Current.Opacity.Should().Be(0.85);
        service.Current.AudioSensitivity.Should().Be(1.0f);
    }

    [Fact]
    public void F2_B4_ExtremeBoundaryValues_ClampedSafely()
    {
        // R5: Opacity clamped in [0.0, 1.0], sensitivity clamped in [0.01, 10.0]
        var settings = new AppSettings
        {
            Opacity = 5.0,
            AudioSensitivity = 100.0f
        };
        settings.Sanitize();
        settings.Opacity.Should().Be(1.0);
        settings.AudioSensitivity.Should().Be(10.0f);

        settings.Opacity = -2.0;
        settings.AudioSensitivity = -0.5f;
        settings.Sanitize();
        settings.Opacity.Should().Be(0.0);
        settings.AudioSensitivity.Should().Be(0.01f);
    }

    [Fact]
    public void F2_B5_NegativeOrZeroDimensions_ClampedToMinimum()
    {
        // R5: Non-positive dimensions clamped to safe minimums
        var settings = new AppSettings
        {
            CollapsedWidth = -100.0,
            CollapsedHeight = 0.0,
            ExpandedWidth = -50.0,
            ExpandedHeight = 0.0
        };
        settings.Sanitize();

        settings.CollapsedWidth.Should().BeGreaterThanOrEqualTo(50.0);
        settings.CollapsedHeight.Should().BeGreaterThanOrEqualTo(20.0);
        settings.ExpandedWidth.Should().BeGreaterThanOrEqualTo(100.0);
        settings.ExpandedHeight.Should().BeGreaterThanOrEqualTo(40.0);
    }

    [Fact]
    public async Task F2_B6_ConcurrentSettingUpdates_DoNotCorruptJson()
    {
        // R5: Rapid concurrent Update() calls preserve valid JSON
        using var fixture = new TemporarySettingsFixture();
        var service = new JsonSettingsService(fixture.SettingsPath);

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(() =>
        {
            service.Update(s =>
            {
                s.HorizontalOffset = i * 2.0;
                s.AudioSensitivity = 1.0f + (i * 0.1f);
            });
        })).ToArray();

        await Task.WhenAll(tasks);
        await service.SaveAsync();

        string json = fixture.ReadCurrentJson();
        Action parseAction = () => JsonDocument.Parse(json);
        parseAction.Should().NotThrow("concurrent updates must maintain valid JSON structure");
    }
}
