using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F6_AudioDspTests
{
    [Fact]
    public void F6_1_LoopbackDemux_Demuxes32BitFloatStereoToMono()
    {
        // R4: Audio loopback demuxes 32-bit IEEE float stereo interleaved to mono
        float[] left = new[] { 0.8f, -0.4f, 0.2f, 0.0f };
        float[] right = new[] { 0.4f, -0.2f, 0.4f, 0.0f };
        float[] stereo = SyntheticAudioGenerator.GenerateStereoInterleaved(left, right);

        float[] mono = AudioDspEngine.DemuxStereoToMono(stereo);

        mono.Length.Should().Be(4);
        mono[0].Should().BeApproximately(0.6f, 0.0001f);
        mono[1].Should().BeApproximately(-0.3f, 0.0001f);
        mono[2].Should().BeApproximately(0.3f, 0.0001f);
        mono[3].Should().BeApproximately(0.0f, 0.0001f);
    }

    [Fact]
    public void F6_2_PeakVolume_ComputesNormalizedAmplitude()
    {
        // R4: Peak amplitude is normalized within [0.0, 1.0]
        float[] samples = new[] { 0.1f, -0.75f, 0.5f, -0.2f };

        float peak = AudioDspEngine.ComputePeakVolume(samples);

        peak.Should().BeApproximately(0.75f, 0.0001f);
    }

    [Fact]
    public void F6_3_RmsVolume_CalculatesRootMeanSquare()
    {
        // R4: True RMS: sqrt(sum(s^2)/N)
        // For values [0.5, -0.5, 0.5, -0.5], squares = [0.25, 0.25, 0.25, 0.25], mean = 0.25, sqrt = 0.5
        float[] samples = new[] { 0.5f, -0.5f, 0.5f, -0.5f };

        float rms = AudioDspEngine.ComputeRmsVolume(samples);

        rms.Should().BeApproximately(0.5f, 0.0001f);
    }

    [Fact]
    public void F6_4_HannWindowedFft_Produces512FrequencyBins()
    {
        // R4: 1024-point FFT with Hann windowing yields 512 frequency bin magnitudes
        float[] samples = SyntheticAudioGenerator.GenerateSineWave(1000f, 44100f, 1024, 0.8f);

        float[] magnitudes = AudioDspEngine.ComputeFftMagnitudes(samples, 1024);

        magnitudes.Should().NotBeNull();
        magnitudes.Length.Should().Be(512);

        // Verify energy is non-zero around 1000Hz (bin ~23)
        magnitudes.Max().Should().BeGreaterThan(0.1f);
    }

    [Fact]
    public void F6_5_LogarithmicBands_Groups16Bands()
    {
        // R4: Groups spectrum into 16 logarithmic bands
        float[] samples = SyntheticAudioGenerator.GenerateSineWave(440f, 44100f, 1024, 1.0f);
        float[] binMagnitudes = AudioDspEngine.ComputeFftMagnitudes(samples, 1024);

        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(binMagnitudes, 16);

        bands.Should().NotBeNull();
        bands.Length.Should().Be(16);
        bands.Should().OnlyContain(b => b >= 0.0f && b <= 1.0f);
    }

    [Fact]
    public void F6_6_Ballistics_SmoothsAttackAndDecay()
    {
        // R4: Attack increases, decay smooths drops
        float[] prev = new[] { 0.2f, 0.8f };
        float[] current = new[] { 0.6f, 0.2f }; // index 0 is rising (attack), index 1 is falling (decay)

        float[] smoothed = AudioDspEngine.ApplyBallistics(current, prev, attackFactor: 0.5f, decayFactor: 0.2f);

        // index 0: prev + 0.5 * (0.6 - 0.2) = 0.2 + 0.2 = 0.4
        smoothed[0].Should().BeApproximately(0.4f, 0.001f);

        // index 1: prev - 0.2 * (0.8 - 0.2) = 0.8 - 0.12 = 0.68
        smoothed[1].Should().BeApproximately(0.68f, 0.001f);
    }
}
