namespace Ledge.Tests;

using System;
using System.Runtime.InteropServices;
using Xunit;
using Ledge.Core.Abstractions;
using Ledge.Core.Services;
using Ledge.Tests.Mocks;

public class AudioProcessingTests
{
    private const float DefaultSampleRate = 44100.0f;

    private static float[] GenerateSineWave(float frequencyHz, float sampleRate = DefaultSampleRate, int sampleCount = 1024, float amplitude = 1.0f)
    {
        float[] buffer = new float[sampleCount];
        float delta = (2.0f * MathF.PI * frequencyHz) / sampleRate;
        for (int i = 0; i < sampleCount; i++)
        {
            buffer[i] = amplitude * MathF.Sin(i * delta);
        }
        return buffer;
    }

    private static float[] GenerateStereoInterleaved(float[] left, float[] right)
    {
        int count = Math.Min(left.Length, right.Length);
        float[] stereo = new float[count * 2];
        for (int i = 0; i < count; i++)
        {
            stereo[i * 2] = left[i];
            stereo[i * 2 + 1] = right[i];
        }
        return stereo;
    }

    // -------------------------------------------------------------
    // Demux Stereo to Mono Tests
    // -------------------------------------------------------------

    [Fact]
    public void DemuxStereoToMono_WithInterleavedStereo_AveragesChannelsAccurately()
    {
        float[] stereo = new float[] { 0.8f, 0.4f, -0.4f, -0.2f, 1.0f, -0.6f };
        float[] mono = AudioDspEngine.DemuxStereoToMono(stereo);

        Assert.Equal(3, mono.Length);
        Assert.Equal(0.6f, mono[0], 0.0001f);
        Assert.Equal(-0.3f, mono[1], 0.0001f);
        Assert.Equal(0.2f, mono[2], 0.0001f);
    }

    [Fact]
    public void DemuxStereoToMono_WithEmptyOrNull_ReturnsEmptySafely()
    {
        Assert.Empty(AudioDspEngine.DemuxStereoToMono(Array.Empty<float>()));
        Assert.Empty(AudioDspEngine.DemuxStereoToMono(null!));
    }

    [Fact]
    public void DemuxStereoToMono_PhaseCancellation_YieldsSilence()
    {
        float[] left = new float[] { 0.5f, -0.7f, 1.0f };
        float[] right = new float[] { -0.5f, 0.7f, -1.0f };
        float[] stereo = GenerateStereoInterleaved(left, right);

        float[] mono = AudioDspEngine.DemuxStereoToMono(stereo);

        for (int i = 0; i < mono.Length; i++)
        {
            Assert.Equal(0.0f, mono[i], 0.0001f);
        }
    }

    // -------------------------------------------------------------
    // Peak Volume Tests
    // -------------------------------------------------------------

    [Fact]
    public void ComputePeakVolume_WithVariousSignals_ReturnsNormalizedMax()
    {
        float[] samples = new float[] { 0.1f, -0.85f, 0.4f, -0.2f };
        float peak = AudioDspEngine.ComputePeakVolume(samples);

        Assert.Equal(0.85f, peak, 0.0001f);
    }

    [Fact]
    public void ComputePeakVolume_WithSilence_ReturnsZero()
    {
        float[] samples = new float[] { 0.0f, 0.0f, 0.0f };
        float peak = AudioDspEngine.ComputePeakVolume(samples);

        Assert.Equal(0.0f, peak);
    }

    [Fact]
    public void ComputePeakVolume_WithOversizedValues_ClampsToOne()
    {
        float[] samples = new float[] { 1.5f, -2.0f, 0.5f };
        float peak = AudioDspEngine.ComputePeakVolume(samples);

        Assert.Equal(1.0f, peak);
    }

    [Fact]
    public void ComputePeakVolume_WithNaNOrInfinityOrNull_ReturnsZero()
    {
        Assert.Equal(0.0f, AudioDspEngine.ComputePeakVolume(new float[] { float.NaN }));
        Assert.Equal(0.0f, AudioDspEngine.ComputePeakVolume(new float[] { float.PositiveInfinity }));
        Assert.Equal(0.0f, AudioDspEngine.ComputePeakVolume(Array.Empty<float>()));
        Assert.Equal(0.0f, AudioDspEngine.ComputePeakVolume(null!));
    }

    // -------------------------------------------------------------
    // RMS Volume Tests
    // -------------------------------------------------------------

    [Fact]
    public void ComputeRmsVolume_WithConstantDC_CalculatesTrueRms()
    {
        float[] samples = new float[] { 0.5f, 0.5f, -0.5f, -0.5f };
        float rms = AudioDspEngine.ComputeRmsVolume(samples);

        Assert.Equal(0.5f, rms, 0.0001f);
    }

    [Fact]
    public void ComputeRmsVolume_WithSquareWave_ReturnsOne()
    {
        float[] samples = new float[] { 1.0f, -1.0f, 1.0f, -1.0f };
        float rms = AudioDspEngine.ComputeRmsVolume(samples);

        Assert.Equal(1.0f, rms, 0.0001f);
    }

    [Fact]
    public void ComputeRmsVolume_WithSineWave_CalculatesRootTwoOverTwo()
    {
        float[] sine = GenerateSineWave(440f, 44100f, 4096, 1.0f);
        float rms = AudioDspEngine.ComputeRmsVolume(sine);

        // Theoretical RMS of pure unit sine is 1 / sqrt(2) ≈ 0.7071
        Assert.InRange(rms, 0.70f, 0.72f);
    }

    [Fact]
    public void ComputeRmsVolume_WithDigitalSilenceOrNull_ReturnsZero()
    {
        Assert.Equal(0.0f, AudioDspEngine.ComputeRmsVolume(new float[1024]));
        Assert.Equal(0.0f, AudioDspEngine.ComputeRmsVolume(Array.Empty<float>()));
        Assert.Equal(0.0f, AudioDspEngine.ComputeRmsVolume(null!));
    }

    // -------------------------------------------------------------
    // Hann Window Tests
    // -------------------------------------------------------------

    [Fact]
    public void ApplyHannWindow_SymmetricAndAttenuatesEdges()
    {
        int size = 1024;
        float[] unitBuffer = new float[size];
        Array.Fill(unitBuffer, 1.0f);

        float[] windowed = AudioDspEngine.ApplyHannWindow(unitBuffer);

        Assert.Equal(size, windowed.Length);
        Assert.Equal(0.0f, windowed[0], 0.001f);
        Assert.Equal(0.0f, windowed[size - 1], 0.001f);
        Assert.Equal(1.0f, windowed[size / 2], 0.01f);

        // Verify mathematical symmetry: w[i] == w[size - 1 - i]
        for (int i = 0; i < size / 2; i++)
        {
            Assert.Equal(windowed[i], windowed[size - 1 - i], 0.0001f);
        }
    }

    [Fact]
    public void ApplyHannWindow_WithEmptyOrNull_ReturnsEmptySafely()
    {
        Assert.Empty(AudioDspEngine.ApplyHannWindow(Array.Empty<float>()));
        Assert.Empty(AudioDspEngine.ApplyHannWindow(null!));
    }

    // -------------------------------------------------------------
    // 1024-Point FFT Tests
    // -------------------------------------------------------------

    [Fact]
    public void ComputeFftMagnitudes_PureSine440Hz_ConcentratesEnergyAtBin10()
    {
        float[] sine = GenerateSineWave(440f, 44100f, 1024, 1.0f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);

        Assert.Equal(512, magnitudes.Length);

        // 440 Hz / (44100 / 1024) = 440 / 43.0664 ≈ 10.22 -> Bin 10
        int maxBin = 0;
        float maxMag = 0.0f;
        for (int i = 0; i < magnitudes.Length; i++)
        {
            if (magnitudes[i] > maxMag)
            {
                maxMag = magnitudes[i];
                maxBin = i;
            }
        }

        Assert.Equal(10, maxBin);
        Assert.True(maxMag > 0.4f, "Peak magnitude at 440 Hz should be significant.");
    }

    [Fact]
    public void ComputeFftMagnitudes_DigitalSilence_ReturnsAllZeroesWithoutNaN()
    {
        float[] silence = new float[1024];
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(silence, 1024);

        Assert.Equal(512, magnitudes.Length);
        for (int i = 0; i < magnitudes.Length; i++)
        {
            Assert.Equal(0.0f, magnitudes[i]);
            Assert.False(float.IsNaN(magnitudes[i]));
            Assert.False(float.IsInfinity(magnitudes[i]));
        }
    }

    // -------------------------------------------------------------
    // 16 Logarithmic Frequency Bands Tests
    // -------------------------------------------------------------

    [Fact]
    public void GroupIntoLogarithmicBands_Generates16BandsWithinValidRange()
    {
        float[] sine = GenerateSineWave(440f, 44100f, 1024, 1.0f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16);

        Assert.Equal(16, bands.Length);
        for (int i = 0; i < 16; i++)
        {
            Assert.InRange(bands[i], 0.0f, 1.0f);
        }
    }

    [Fact]
    public void GroupIntoLogarithmicBands_440HzSine_ConcentratesEnergyInBand7()
    {
        float[] sine = GenerateSineWave(440f, 44100f, 1024, 1.0f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16);

        int maxBand = 0;
        float maxVal = 0.0f;
        for (int i = 0; i < 16; i++)
        {
            if (bands[i] > maxVal)
            {
                maxVal = bands[i];
                maxBand = i;
            }
        }

        Assert.Equal(7, maxBand);
        Assert.True(bands[7] > 0.1f);
    }

    [Fact]
    public void GroupIntoLogarithmicBands_60HzSine_ConcentratesEnergyInBands0To2()
    {
        float[] sine = GenerateSineWave(60f, 44100f, 1024, 1.0f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16);

        float subBassSum = bands[0] + bands[1] + bands[2];
        float totalSum = 0.0f;
        for (int i = 0; i < 16; i++) totalSum += bands[i];

        Assert.True(totalSum > 0.0f);
        // Over 60% of total energy concentrated in sub-bass bands 0-2
        Assert.True(subBassSum / totalSum > 0.60f);
    }

    [Fact]
    public void GroupIntoLogarithmicBands_15kHzSine_ConcentratesEnergyInBands13To15()
    {
        float[] sine = GenerateSineWave(15000f, 44100f, 1024, 1.0f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16);

        float trebleSum = bands[13] + bands[14] + bands[15];
        float totalSum = 0.0f;
        for (int i = 0; i < 16; i++) totalSum += bands[i];

        Assert.True(totalSum > 0.0f);
        // Over 70% of total energy concentrated in high treble bands 13-15
        Assert.True(trebleSum / totalSum > 0.70f);
    }

    [Fact]
    public void GroupIntoLogarithmicBands_SensitivityParameter_ScalesLinearly()
    {
        float[] sine = GenerateSineWave(440f, 44100f, 1024, 0.4f);
        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(sine, 1024);

        float[] bandsStandard = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16, sensitivity: 1.0f);
        float[] bandsBoosted = AudioDspEngine.GroupIntoLogarithmicBands(magnitudes, bandCount: 16, sensitivity: 2.0f);

        Assert.True(bandsBoosted[7] > bandsStandard[7]);
        Assert.Equal(bandsStandard[7] * 2.0f, bandsBoosted[7], 0.001f);
    }

    // -------------------------------------------------------------
    // Ballistics Smoothing Tests
    // -------------------------------------------------------------

    [Fact]
    public void ApplyBallistics_AttackAndDecay_SmoothsTransitionsCorrectly()
    {
        float[] previous = new float[] { 0.0f, 1.0f };
        float[] current = new float[] { 1.0f, 0.0f };

        // Attack = 0.60, Decay = 0.15
        float[] smoothed = AudioDspEngine.ApplyBallistics(current, previous, attackFactor: 0.6f, decayFactor: 0.15f);

        // Band 0 (rising): 0.0 + 0.60 * (1.0 - 0.0) = 0.60
        Assert.Equal(0.60f, smoothed[0], 0.0001f);

        // Band 1 (falling): 1.0 - 0.15 * (1.0 - 0.0) = 0.85
        Assert.Equal(0.85f, smoothed[1], 0.0001f);
    }

    [Fact]
    public void ApplyBallistics_MultiFrameDecay_DecaysMonotonicallyToZero()
    {
        float[] bands = new float[] { 1.0f };
        float[] silentTarget = new float[] { 0.0f };

        float lastValue = bands[0];
        for (int frame = 0; frame < 20; frame++)
        {
            bands = AudioDspEngine.ApplyBallistics(silentTarget, bands, attackFactor: 0.6f, decayFactor: 0.15f);
            Assert.True(bands[0] <= lastValue, $"Decay at frame {frame} should be monotonic.");
            lastValue = bands[0];
        }

        // After 20 frames of decay with 0.15 factor: 1.0 * (0.85)^20 ≈ 0.0387
        Assert.True(bands[0] < 0.05f);
    }

    // -------------------------------------------------------------
    // Dynamic Sub-Bass Glow Radius Tests
    // -------------------------------------------------------------

    [Fact]
    public void CalculateGlowRadius_SubBassModulation_CalculatesCorrectOffsets()
    {
        double baseRadius = 10.0;
        double scale = 20.0;

        double radiusZero = AudioDspEngine.CalculateGlowRadius(0.0f, baseRadius, scale);
        double radiusHalf = AudioDspEngine.CalculateGlowRadius(0.5f, baseRadius, scale);
        double radiusFull = AudioDspEngine.CalculateGlowRadius(1.0f, baseRadius, scale);

        Assert.Equal(10.0, radiusZero, 0.0001);
        Assert.Equal(20.0, radiusHalf, 0.0001);
        Assert.Equal(30.0, radiusFull, 0.0001);
    }

    [Fact]
    public void CalculateGlowRadius_InvalidInputs_ReturnsBaseRadiusSafely()
    {
        Assert.Equal(10.0, AudioDspEngine.CalculateGlowRadius(-0.5f, 10.0, 20.0));
        Assert.Equal(10.0, AudioDspEngine.CalculateGlowRadius(float.NaN, 10.0, 20.0));
        Assert.Equal(10.0, AudioDspEngine.CalculateGlowRadius(float.PositiveInfinity, 10.0, 20.0));
    }

    // -------------------------------------------------------------
    // WasapiAudioReactiveService Pipeline Tests
    // -------------------------------------------------------------

    [Fact]
    public void WasapiAudioReactiveService_WithMockCapture_StartsAndProcessesAudioFrames()
    {
        var mockWaveIn = new MockWaveIn();
        using var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings { BandCount = 16, Sensitivity = 1.0f },
            () => mockWaveIn);

        AudioVisualizationFrame? renderedFrame = null;
        service.FrameRendered += (sender, frame) => renderedFrame = frame;

        service.Start();

        Assert.True(service.IsCapturing);
        Assert.True(service.IsDeviceAvailable);
        Assert.Equal(1, mockWaveIn.StartRecordingCalls);

        // Generate stereo 440 Hz IEEE float audio bytes
        float[] sineMono = GenerateSineWave(440f, 44100f, 1024, 0.8f);
        float[] stereo = GenerateStereoInterleaved(sineMono, sineMono);
        byte[] pcmBytes = MemoryMarshal.AsBytes(stereo.AsSpan()).ToArray();

        mockWaveIn.SimulateDataAvailable(pcmBytes, pcmBytes.Length);

        Assert.NotNull(renderedFrame);
        Assert.False(renderedFrame!.IsSilent);
        Assert.True(renderedFrame.PeakAmplitude > 0.5f);
        Assert.True(renderedFrame.RmsVolume > 0.3f);
        Assert.Equal(16, renderedFrame.SpectrumBands.Length);
        Assert.True(renderedFrame.SpectrumBands[7] > 0.05f, "Band 7 should capture 440 Hz tone.");
    }

    [Fact]
    public void WasapiAudioReactiveService_OnDeviceDisconnect_DispatchesEmptyFrameAndUpdatesState()
    {
        var mockWaveIn = new MockWaveIn();
        using var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings { BandCount = 16 },
            () => mockWaveIn);

        AudioVisualizationFrame? latestFrame = null;
        service.FrameRendered += (sender, frame) => latestFrame = frame;

        service.Start();
        Assert.True(service.IsCapturing);

        // Simulate device disconnect (AUDCLNT_E_DEVICE_INVALIDATED)
        mockWaveIn.SimulateDeviceDisconnect();

        Assert.False(service.IsCapturing);
        Assert.False(service.IsDeviceAvailable);
        Assert.NotNull(latestFrame);
        Assert.True(latestFrame!.IsSilent);
        Assert.Equal(0.0f, latestFrame.PeakAmplitude);
        Assert.Equal(0.0f, latestFrame.RmsVolume);
    }

    [Fact]
    public void WasapiAudioReactiveService_StopAndDispose_CleansUpCaptureSafely()
    {
        var mockWaveIn = new MockWaveIn();
        var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings(),
            () => mockWaveIn);

        service.Start();
        Assert.True(service.IsCapturing);

        service.Stop();
        Assert.False(service.IsCapturing);
        Assert.Equal(1, mockWaveIn.StopRecordingCalls);

        service.Dispose();
        Assert.True(mockWaveIn.IsDisposed);
    }

    [Fact]
    public void WasapiAudioReactiveService_UpdateSettings_ResizesBandsDynamically()
    {
        var mockWaveIn = new MockWaveIn();
        using var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings { BandCount = 16 },
            () => mockWaveIn);

        AudioVisualizationFrame? renderedFrame = null;
        service.FrameRendered += (sender, frame) => renderedFrame = frame;

        service.Start();

        // Update settings to 32 bands
        service.UpdateSettings(new AudioReactiveSettings { BandCount = 32, Sensitivity = 1.5f });

        float[] sineMono = GenerateSineWave(440f, 44100f, 1024, 0.8f);
        float[] stereo = GenerateStereoInterleaved(sineMono, sineMono);
        byte[] pcmBytes = MemoryMarshal.AsBytes(stereo.AsSpan()).ToArray();

        mockWaveIn.SimulateDataAvailable(pcmBytes, pcmBytes.Length);

        Assert.NotNull(renderedFrame);
        Assert.Equal(32, renderedFrame!.SpectrumBands.Length);
    }

    [Fact]
    public void WasapiAudioReactiveService_WithoutAudioHardware_HandlesGracefully()
    {
        // Factory returns null (simulating no device found)
        using var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings(),
            captureFactory: () => null!);

        service.Start();

        // Must handle missing device gracefully without throwing
        Assert.False(service.IsCapturing);
        Assert.False(service.IsDeviceAvailable);
    }

    [Fact]
    public void ComputeAdaptiveGain_LowVolumePlayback_BoostsGainForDynamicVibration()
    {
        float tracker = 0.85f;
        // Simulate playing audio at 20% volume (peak ~0.17)
        float gain = 1.0f;
        for (int i = 0; i < 40; i++)
        {
            gain = AudioDspEngine.ComputeAdaptiveGain(0.17f, 0.10f, ref tracker);
        }

        // Gain should smoothly scale up to compensate for 20% volume
        Assert.True(gain > 3.0f, $"Adaptive gain at 20% volume should be > 3.0, but was {gain}");
        Assert.True(gain <= 35.0f);
    }

    [Fact]
    public void ComputeAdaptiveGain_FullVolumePlayback_YieldsNominalGain()
    {
        float tracker = 0.2f;
        // Simulate playing audio at 100% volume (peak ~0.85)
        float gain = 1.0f;
        for (int i = 0; i < 10; i++)
        {
            gain = AudioDspEngine.ComputeAdaptiveGain(0.85f, 0.5f, ref tracker);
        }

        // Fast attack quickly reaches nominal gain ~1.0
        Assert.InRange(gain, 0.8f, 1.3f);
    }

    [Fact]
    public void ComputeAdaptiveGain_DigitalSilence_DoesNotAmplifyNoise()
    {
        float tracker = 0.5f;
        float gain = AudioDspEngine.ComputeAdaptiveGain(0.0f, 0.0f, ref tracker);
        Assert.Equal(1.0f, gain);
    }

    [Fact]
    public void WasapiAudioReactiveService_LowVolumePlayback_ProducesActiveBandsViaAGC()
    {
        var mockWaveIn = new MockWaveIn();
        using var service = new WasapiAudioReactiveService(
            new AudioReactiveSettings { BandCount = 16 },
            () => mockWaveIn);

        AudioVisualizationFrame? renderedFrame = null;
        service.FrameRendered += (sender, frame) => renderedFrame = frame;

        service.Start();

        // Simulate 20% volume audio signal (amplitude 0.16)
        float[] quietSine = GenerateSineWave(120f, 44100f, 1024, 0.16f);
        float[] stereo = GenerateStereoInterleaved(quietSine, quietSine);
        byte[] pcmBytes = MemoryMarshal.AsBytes(stereo.AsSpan()).ToArray();

        // Feed several frames so AGC tracker converges
        for (int i = 0; i < 20; i++)
        {
            mockWaveIn.SimulateDataAvailable(pcmBytes, pcmBytes.Length);
        }

        Assert.NotNull(renderedFrame);
        // Peak is low (0.16)
        Assert.True(renderedFrame!.PeakAmplitude < 0.25f);
        // But the spectrum bands must be boosted by AGC so the visualizer and vibration bounce energetically
        Assert.True(renderedFrame.SpectrumBands.Max() > 0.20f, $"Max band at 20% volume should be boosted by AGC > 0.20, was {renderedFrame.SpectrumBands.Max()}");
    }
}
