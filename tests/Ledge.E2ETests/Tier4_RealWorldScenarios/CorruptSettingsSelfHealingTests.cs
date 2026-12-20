using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class CorruptSettingsSelfHealingTests
{
    [Fact]
    public void Scenario4_CorruptSettings_BacksUpAndSelfHealsWithDefaults()
    {
        // Scenario 4: Crash-Resilience & Corrupt Settings Self-Healing
        using var fixture = new TemporarySettingsFixture();

        // 1. Simulate corrupted disk settings file (abrupt power loss / manual edit error)
        fixture.CorruptFile();
        fixture.FileExists.Should().BeTrue();
        fixture.BackupExists.Should().BeFalse();

        // 2. User launches application -> JsonSettingsService self-heals
        var service = new JsonSettingsService(fixture.SettingsPath);

        // 3. Valid defaults restored without crash
        service.Current.Should().NotBeNull();
        service.Current.CollapsedWidth.Should().Be(220.0);
        service.Current.CollapsedHeight.Should().Be(42.0);
        service.Current.Opacity.Should().Be(0.85);

        // 4. Corrupt file backed up to .bak
        fixture.BackupExists.Should().BeTrue("corrupt configuration must be backed up to .bak for forensics");
    }
}
