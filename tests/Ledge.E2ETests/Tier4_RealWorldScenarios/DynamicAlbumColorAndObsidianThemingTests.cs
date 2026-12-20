using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using FluentAssertions;
using Ledge.App.ViewModels;
using Ledge.Core.Abstractions;
using Ledge.Core.Models;
using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;
using Moq;
using Xunit;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class DynamicAlbumColorAndObsidianThemingTests : IDisposable
{
    private readonly TemporarySettingsFixture _settingsFixture;
    private readonly JsonSettingsService _settingsService;
    private readonly MockMediaSessionFixture _mediaService;
    private readonly Mock<IClockService> _mockClock;
    private readonly Mock<IAudioReactiveService> _mockAudio;
    private readonly Mock<IStartupService> _mockStartup;
    private readonly FullScreenDetector _fullScreenDetector;

    public DynamicAlbumColorAndObsidianThemingTests()
    {
        _settingsFixture = new TemporarySettingsFixture();
        _settingsService = new JsonSettingsService(_settingsFixture.SettingsPath);
        _mediaService = new MockMediaSessionFixture();
        _mockClock = new Mock<IClockService>();
        _mockAudio = new Mock<IAudioReactiveService>();
        _mockStartup = new Mock<IStartupService>();
        _fullScreenDetector = new FullScreenDetector(pollingIntervalMs: 10000);
    }

    private static async Task RunOnStaDispatcherAsync(Func<Dispatcher, Task> testAction)
    {
        var tcs = new TaskCompletionSource<bool>();
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await testAction(dispatcher);
                    tcs.SetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            });

            Dispatcher.Run();
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        await tcs.Task;
    }

    private MainViewModel CreateViewModel()
    {
        return new MainViewModel(
            _mockClock.Object,
            _mediaService,
            _mockAudio.Object,
            _settingsService,
            _mockStartup.Object,
            _fullScreenDetector);
    }

    private static byte[] CreateSolidBmp(int width, int height, byte r, byte g, byte b)
    {
        int rowStride = width * 4;
        int pixelDataSize = rowStride * height;
        int fileSize = 54 + pixelDataSize;
        byte[] bmp = new byte[fileSize];

        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(width).CopyTo(bmp, 18);
        BitConverter.GetBytes(height).CopyTo(bmp, 22);
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)32).CopyTo(bmp, 28);
        BitConverter.GetBytes(pixelDataSize).CopyTo(bmp, 34);

        for (int i = 54; i < fileSize; i += 4)
        {
            bmp[i] = b;
            bmp[i + 1] = g;
            bmp[i + 2] = r;
            bmp[i + 3] = 255;
        }

        return bmp;
    }

    [Fact]
    public async Task IdleState_AppliesAntiGravityTheme_WithPlatinumSilverAndDarkObsidian()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            // R3: Idle state presents sleek dark Anti-Gravity theme (deep obsidian glass with platinum silver accents)
            using var vm = CreateViewModel();

            // 1. CurrentPalette is AntiGravityIdle
            vm.CurrentPalette.Should().Be(AlbumPalette.AntiGravityIdle);
            vm.CurrentPalette.PrimaryHex.Should().Be("#CBD5E1");

            // 2. AccentBrush is platinum silver (#CBD5E1: 203, 213, 225)
            var accentSolid = vm.AccentBrush as SolidColorBrush;
            accentSolid.Should().NotBeNull();
            accentSolid!.Color.R.Should().Be(203);
            accentSolid.Color.G.Should().Be(213);
            accentSolid.Color.B.Should().Be(225);

            // 3. AmbientGlowColor is platinum silver
            vm.AmbientGlowColor.R.Should().Be(203);
            vm.AmbientGlowColor.G.Should().Be(213);
            vm.AmbientGlowColor.B.Should().Be(225);

            // 4. GlassTintBrush is deep dark obsidian gradient
            var glassGrad = vm.GlassTintBrush as LinearGradientBrush;
            glassGrad.Should().NotBeNull();
            glassGrad!.GradientStops.Should().HaveCount(2);

            // Top stop: #EB0A0A0E (alpha 235, R=10, G=10, B=14)
            var topStop = glassGrad.GradientStops[0];
            topStop.Color.A.Should().Be(235);
            topStop.Color.R.Should().BeLessThanOrEqualTo(15);
            topStop.Color.G.Should().BeLessThanOrEqualTo(15);
            topStop.Color.B.Should().BeLessThanOrEqualTo(20);

            // Bottom stop: #D7101116 (alpha 215, R=16, G=17, B=22)
            var bottomStop = glassGrad.GradientStops[1];
            bottomStop.Color.A.Should().Be(215);
            bottomStop.Color.R.Should().BeLessThanOrEqualTo(20);
            bottomStop.Color.G.Should().BeLessThanOrEqualTo(20);
            bottomStop.Color.B.Should().BeLessThanOrEqualTo(25);

            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task ActiveTrackWithRedAlbumArt_ExtractsAndAppliesRedPalette_WithObsidianTint()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            // R1: True red extraction without 180° rotation
            // R2: Dark frosted glass container theming (obsidian glass base with subtle fluid tinting)
            // R3: Vibrant specular rim, ambient drop-shadow glow, and visualizer bars
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            var redTrack = new MediaTrackInfo
            {
                Title = "Red Track",
                Artist = "Artist",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            };

            _mediaService.UpdateTrack(redTrack);

            // Allow background WinRT extraction & dispatcher invoke
            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }

            // 1. Primary palette is true red
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);
            vm.CurrentPalette.PrimaryG.Should().BeLessThan(50);
            vm.CurrentPalette.PrimaryB.Should().BeLessThan(50);

            // 2. AccentBrush carries true vibrant red
            var accent = vm.AccentBrush as SolidColorBrush;
            accent.Should().NotBeNull();
            accent!.Color.R.Should().BeGreaterThan(200);
            accent.Color.G.Should().BeLessThan(50);
            accent.Color.B.Should().BeLessThan(50);

            // 3. AmbientGlowColor carries vibrant red
            vm.AmbientGlowColor.R.Should().BeGreaterThan(200);
            vm.AmbientGlowColor.G.Should().BeLessThan(50);
            vm.AmbientGlowColor.B.Should().BeLessThan(50);

            // 4. SpecularRimBrush carries vibrant red highlight
            var rimGrad = vm.SpecularRimBrush as LinearGradientBrush;
            rimGrad.Should().NotBeNull();
            rimGrad!.GradientStops[0].Color.R.Should().BeGreaterThan(200);
            rimGrad.GradientStops[0].Color.G.Should().BeLessThan(50);

            // 5. Container Glass maintains deep dark obsidian theme (R, G <= 35, B <= 40)
            var glassGrad = vm.GlassTintBrush as LinearGradientBrush;
            glassGrad.Should().NotBeNull();
            foreach (var stop in glassGrad!.GradientStops)
            {
                stop.Color.R.Should().BeLessThanOrEqualTo(35);
                stop.Color.G.Should().BeLessThanOrEqualTo(35);
                stop.Color.B.Should().BeLessThanOrEqualTo(40);
            }
        });
    }

    [Fact]
    public async Task ActiveTrackWithDynamicColorDisabled_FallsBackToDefaultWhitePalette()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            _settingsService.Update(s => s.DynamicAlbumColorEnabled = false);
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            var redTrack = new MediaTrackInfo
            {
                Title = "Red Track",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            };

            _mediaService.UpdateTrack(redTrack);
            await Task.Delay(100);

            vm.CurrentPalette.Should().Be(AlbumPalette.Default);
            vm.CurrentPalette.PrimaryHex.Should().Be("#FFFFFF");
        });
    }

    [Fact]
    public async Task TogglingDynamicColorRuntime_UpdatesPaletteImmediately()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Red Track",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);

            // Toggle off at runtime
            _settingsService.Update(s => s.DynamicAlbumColorEnabled = false);
            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryHex != "#FFFFFF"; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.Should().Be(AlbumPalette.Default);

            // Toggle back on at runtime
            _settingsService.Update(s => s.DynamicAlbumColorEnabled = true);
            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);
        });
    }

    [Fact]
    public async Task RapidTrackSwitchToTrackWithoutArtwork_DoesNotApplyStalePalette()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            // Defect verification: Stale background extraction from prior track
            // must NOT overwrite the active track when the new track has no artwork
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Slow Track With Art",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            // Immediately switch to track without thumbnail
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Instant Track Without Art",
                ThumbnailBytes = null,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            // Wait to allow any pending background tasks to complete
            await Task.Delay(200);

            // Active track has no artwork -> palette must remain Default (white/neutral), NOT red
            vm.CurrentPalette.Should().Be(AlbumPalette.Default);
            vm.CurrentPalette.PrimaryHex.Should().Be("#FFFFFF");
        });
    }

    [Fact]
    public async Task PlaybackStopping_TransitionsBackToAntiGravityIdleTheme()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Red Track",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);

            // Stop playback session
            _mediaService.SimulateSessionTerminated();
            for (int i = 0; i < 40 && vm.CurrentPalette != AlbumPalette.AntiGravityIdle; i++)
            {
                await Task.Delay(30);
            }

            // Must revert cleanly to AntiGravityIdle
            vm.CurrentPalette.Should().Be(AlbumPalette.AntiGravityIdle);
            vm.CurrentPalette.PrimaryHex.Should().Be("#CBD5E1");
        });
    }

    [Fact]
    public async Task PlaybackStopping_ClearsAlbumArtAndDoesNotLeakStalePaletteToNewTrack()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Red Track",
                Artist = "Artist 1",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);
            vm.CurrentPalette.PrimaryG.Should().BeLessThan(50);
            vm.AlbumArt.Should().NotBeNull();

            // Stop playback session
            _mediaService.SimulateSessionTerminated();
            for (int i = 0; i < 40 && vm.CurrentPalette != AlbumPalette.AntiGravityIdle; i++)
            {
                await Task.Delay(30);
            }

            // Stale album art must be cleared when session terminates
            vm.AlbumArt.Should().BeNull();
            vm.CurrentPalette.Should().Be(AlbumPalette.AntiGravityIdle);

            // When new blue track arrives, it transitions cleanly to blue without flashing red
            byte[] blueBmp = CreateSolidBmp(32, 32, 0, 0, 255);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Blue Track",
                Artist = "Artist 2",
                ThumbnailBytes = blueBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryR >= 50; i++)
            {
                await Task.Delay(30);
            }

            // Extracted blue successfully
            vm.CurrentPalette.PrimaryB.Should().BeGreaterThan(200);
            vm.CurrentPalette.PrimaryR.Should().BeLessThan(50);
            vm.AlbumArt.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task AudioSpectrumControl_WithDominantTrackAccent_UpdatesRenderingAndBarBrush()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            var ctrl = new Ledge.App.Controls.AudioSpectrumControl();
            ctrl.BarCount.Should().Be(16);

            // 1. Idle accent: Platinum silver
            var idleBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
            idleBrush.Freeze();
            ctrl.BarBrush = idleBrush;
            ctrl.BarBrush.Should().Be(idleBrush);

            // 2. Active track: True red accent
            var redBrush = new SolidColorBrush(Color.FromRgb(255, 0, 0));
            redBrush.Freeze();
            ctrl.BarBrush = redBrush;
            ctrl.BarBrush.Should().Be(redBrush);

            // 3. Audio frame bands update
            var bands = new float[] { 0.8f, 0.6f, 0.4f, 0.2f };
            ctrl.UpdateBands(bands);

            // 4. Null and empty bands handled safely without exception
            ctrl.UpdateBands(Array.Empty<float>());
            ctrl.UpdateBands(null!);

            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task TogglingDynamicColorWhilePlaybackTerminated_DoesNotResurrectDeadTrackPalette()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            using var vm = CreateViewModel();

            byte[] redBmp = CreateSolidBmp(32, 32, 255, 0, 0);
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Red Track",
                Artist = "Artist 1",
                ThumbnailBytes = redBmp,
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true
            });

            for (int i = 0; i < 40 && vm.CurrentPalette.PrimaryG >= 50; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.PrimaryR.Should().BeGreaterThan(200);

            // Terminate media session
            _mediaService.SimulateSessionTerminated();
            for (int i = 0; i < 40 && vm.CurrentPalette != AlbumPalette.AntiGravityIdle; i++)
            {
                await Task.Delay(30);
            }
            vm.CurrentPalette.Should().Be(AlbumPalette.AntiGravityIdle);

            // Now toggle DynamicAlbumColorEnabled while idle/terminated
            _settingsService.Update(s => s.DynamicAlbumColorEnabled = false);
            await Task.Delay(50);
            _settingsService.Update(s => s.DynamicAlbumColorEnabled = true);
            await Task.Delay(200);

            // Palette must still be AntiGravityIdle, NOT red
            vm.CurrentPalette.Should().Be(AlbumPalette.AntiGravityIdle);

            // Now simulate non-media system sound
            // (e.g. video in browser without media session)
            _mockAudio.Raise(a => a.FrameRendered += null, _mockAudio.Object, new AudioVisualizationFrame
            {
                PeakAmplitude = 0.5f,
                RmsVolume = 0.3f,
                IsSilent = false,
                SpectrumBands = new float[16] { 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }
            });

            await Task.Delay(100);

            // Must NOT have resurrected the dead track's red palette!
            // When general audio is active with no active media, it should be Default (white), NOT red
            vm.CurrentPalette.Should().Be(AlbumPalette.Default);
        });
    }

    [Fact]
    public async Task ChangingSettings_WhileAudioIsActive_PreservesAudioPlayingStateAndUpdatesAudioSensitivity()
    {
        await RunOnStaDispatcherAsync(async dispatcher =>
        {
            using var vm = new MainViewModel(
                _mockClock.Object,
                _mediaService,
                _mockAudio.Object,
                _settingsService,
                _mockStartup.Object,
                _fullScreenDetector);

            // Verify initial audio sensitivity wired up
            _mockAudio.Verify(a => a.UpdateSettings(It.Is<AudioReactiveSettings>(s => Math.Abs(s.Sensitivity - 1.0f) < 0.001f)), Times.Once);

            // Simulate active audio playback with media session
            _mediaService.UpdateTrack(new MediaTrackInfo
            {
                Title = "Test Track",
                Artist = "Test Artist",
                Status = MediaPlaybackStatus.Playing,
                IsActiveSession = true,
                Duration = TimeSpan.FromMinutes(3),
                Position = TimeSpan.FromSeconds(30)
            });

            _mockAudio.Raise(a => a.FrameRendered += null, _mockAudio.Object, new AudioVisualizationFrame
            {
                PeakAmplitude = 0.6f,
                RmsVolume = 0.4f,
                IsSilent = false,
                SpectrumBands = new float[16] { 0.8f, 0.7f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f, 0, 0, 0, 0, 0, 0, 0, 0 }
            });

            await Task.Delay(100);
            vm.CurrentState.Should().Be(IslandVisualState.AudioPlaying);

            // Now change various settings as a user would in the Settings dialog
            _settingsService.Update(s => s.TopOffsetDelta = 15.0);
            await Task.Delay(50);
            vm.CurrentState.Should().Be(IslandVisualState.AudioPlaying, "Settings change must NOT collapse visualizer");

            _settingsService.Update(s => s.Opacity = 0.65);
            await Task.Delay(50);
            vm.CurrentState.Should().Be(IslandVisualState.AudioPlaying, "Opacity change must NOT collapse visualizer");

            _settingsService.Update(s => s.AudioSensitivity = 2.5f);
            await Task.Delay(50);
            vm.CurrentState.Should().Be(IslandVisualState.AudioPlaying, "AudioSensitivity change must NOT collapse visualizer");

            // Verify audio service received the updated sensitivity
            _mockAudio.Verify(a => a.UpdateSettings(It.Is<AudioReactiveSettings>(s => Math.Abs(s.Sensitivity - 2.5f) < 0.001f)), Times.Once);
        });
    }

    public void Dispose()
    {
        _fullScreenDetector.Dispose();
        _settingsService.Dispose();
        _settingsFixture.Dispose();
    }
}
