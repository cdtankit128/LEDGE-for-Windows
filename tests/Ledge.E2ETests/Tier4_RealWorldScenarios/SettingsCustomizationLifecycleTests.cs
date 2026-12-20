using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class SettingsCustomizationLifecycleTests
{
    [Fact]
    public async Task Scenario3_SettingsCustomization_AppliesLiveAndPersistsAcrossRestart()
    {
        // Scenario 3: User Customization & Dynamic Restyling
        using var fixture = new TemporarySettingsFixture();

        // 1. Initial launch
        var service1 = new JsonSettingsService(fixture.SettingsPath);
        service1.Current.TopOffsetDelta.Should().Be(0.0);
        service1.Current.Opacity.Should().Be(0.85);
        service1.Current.AudioSensitivity.Should().Be(1.0f);

        // 2. User adjusts settings: top offset to +12 (50 DIP total), opacity to 0.70, sensitivity to 1.5
        var notifiedChanges = new List<string>();
        service1.SettingChanged += (s, prop) => notifiedChanges.Add(prop);

        service1.Update(s =>
        {
            s.TopOffsetDelta = 12.0;
            s.Opacity = 0.70;
            s.AudioSensitivity = 1.5f;
        });

        await service1.SaveAsync();

        // 3. Live notification received
        notifiedChanges.Should().Contain(nameof(Ledge.Core.Models.AppSettings.TopOffsetDelta));
        notifiedChanges.Should().Contain(nameof(Ledge.Core.Models.AppSettings.Opacity));
        notifiedChanges.Should().Contain(nameof(Ledge.Core.Models.AppSettings.AudioSensitivity));

        // 4. Live geometry placement updates immediately
        double liveTop = WindowGeometryService.CalculateTopPosition(service1.Current.TopOffsetDelta);
        liveTop.Should().Be(50.0);

        // 5. App restarted (new service instance from same persisted file)
        var service2 = new JsonSettingsService(fixture.SettingsPath);
        service2.Current.TopOffsetDelta.Should().Be(12.0);
        service2.Current.Opacity.Should().Be(0.70);
        service2.Current.AudioSensitivity.Should().Be(1.5f);
    }
}
