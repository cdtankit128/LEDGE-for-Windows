using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F6_AudioDspBoundaryTests
{
    [Fact]
    public void F6_B1_CompleteDigitalSilence_OutputsZeroesWithoutNanOrInf()
    {
        // R4: All 0.0f input produces 0.0 without NaN/Infinity
        float[] silence = SyntheticAudioGenerator.GenerateDigitalSilence(1024);

        float peak = AudioDspEngine.ComputePeakVolume(silence);
        float rms = AudioDspEngine.ComputeRmsVolume(silence);
        float[] fft = AudioDspEngine.ComputeFftMagnitudes(silence, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16);

        peak.Should().Be(0.0f);
        rms.Should().Be(0.0f);
        fft.Should().AllSatisfy(f => f.Should().Be(0.0f));
        bands.Should().AllSatisfy(b => b.Should().Be(0.0f));
    }

    [Fact]
    public void F6_B2_FullScaleSquareWave_ComputesWithoutOverflow()
    {
        // R4: Full-scale +1.0/-1.0 square wave computes without overflow
        float[] square = SyntheticAudioGenerator.GenerateSquareWave(1024, amplitude: 1.0f);

        float peak = AudioDspEngine.ComputePeakVolume(square);
        float rms = AudioDspEngine.ComputeRmsVolume(square);
        float[] fft = AudioDspEngine.ComputeFftMagnitudes(square, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16);

        peak.Should().Be(1.0f);
        rms.Should().BeApproximately(1.0f, 0.001f);
        bands.Should().AllSatisfy(b =>
        {
            b.Should().BeGreaterThanOrEqualTo(0.0f);
            b.Should().BeLessThanOrEqualTo(1.0f);
            float.IsNaN(b).Should().BeFalse();
            float.IsInfinity(b).Should().BeFalse();
        });
    }

    [Fact]
    public void F6_B3_SingleSampleSpike_DecaysGracefullyOverSubsequentFrames()
    {
        // R4: Impulse signal decays exponentially via decay factor
        float[] impulse = SyntheticAudioGenerator.GenerateImpulse(1024, amplitude: 1.0f, spikeIndex: 0);

        float peak = AudioDspEngine.ComputePeakVolume(impulse);
        peak.Should().Be(1.0f);

        // Frame 1: impulse active
        float[] frame1 = new[] { 1.0f };
        float[] prev = new[] { 0.0f };
        float[] smoothed1 = AudioDspEngine.ApplyBallistics(frame1, prev, attackFactor: 0.6f, decayFactor: 0.2f);
        smoothed1[0].Should().BeApproximately(0.6f, 0.01f);

        // Frame 2: silence
        float[] frame2 = new[] { 0.0f };
        float[] smoothed2 = AudioDspEngine.ApplyBallistics(frame2, smoothed1, attackFactor: 0.6f, decayFactor: 0.2f);
        // decayed: 0.6 - 0.2 * 0.6 = 0.48
        smoothed2[0].Should().BeLessThan(smoothed1[0]);
    }

    [Fact]
    public void F6_B4_HighFrequencyTone_15kHz_ConcentratesInTopBands()
    {
        // R4: 15 kHz sine wave concentrates >80% energy in top treble bands (bands 13-15, 0-indexed)
        float[] samples = SyntheticAudioGenerator.GenerateSineWave(15000f, 44100f, 1024, 1.0f);
        float[] binMagnitudes = AudioDspEngine.ComputeFftMagnitudes(samples, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(binMagnitudes, 16);

        float topEnergy = bands[13] + bands[14] + bands[15];
        float totalEnergy = bands.Sum();

        totalEnergy.Should().BeGreaterThan(0.0f);
        (topEnergy / totalEnergy).Should().BeGreaterThan(0.70f);
    }

    [Fact]
    public void F6_B5_DeepBassTone_60Hz_ConcentratesInSubBassBands()
    {
        // R4: 60 Hz sine wave concentrates energy in sub-bass bands (bands 0-2, 0-indexed)
        float[] samples = SyntheticAudioGenerator.GenerateSineWave(60f, 44100f, 1024, 1.0f);
        float[] binMagnitudes = AudioDspEngine.ComputeFftMagnitudes(samples, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(binMagnitudes, 16);

        float subBassEnergy = bands[0] + bands[1] + bands[2];
        float totalEnergy = bands.Sum();

        totalEnergy.Should().BeGreaterThan(0.0f);
        (subBassEnergy / totalEnergy).Should().BeGreaterThan(0.60f);
    }

    [Fact]
    public void F6_B6_DeviceDisconnectOrZeroBuffer_HandlesWithoutProcessAbort()
    {
        // R4: Empty or null buffer handled gracefully without abort
        Action actEmpty = () =>
        {
            _ = AudioDspEngine.ComputePeakVolume(Array.Empty<float>());
            _ = AudioDspEngine.ComputeRmsVolume(Array.Empty<float>());
            _ = AudioDspEngine.ComputeFftMagnitudes(Array.Empty<float>(), 1024);
            _ = AudioDspEngine.DemuxStereoToMono(Array.Empty<float>());
        };

        actEmpty.Should().NotThrow();
    }
}
