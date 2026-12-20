using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier3_PairwiseCombinations;

public class AudioSensitivityAndVisualizerTests
{
    [Fact]
    public void P3_AudioSensitivityScalar_ScalesSpectrumBands()
    {
        // Pairwise P3: Audio sensitivity scalar directly scales output spectrum bands
        float[] samples = SyntheticAudioGenerator.GenerateSineWave(440f, 44100f, 1024, 0.5f);
        float[] fft = AudioDspEngine.ComputeFftMagnitudes(samples, 1024);

        float[] normalBands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16, sensitivity: 1.0f);
        float[] boostedBands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16, sensitivity: 2.0f);

        normalBands.Max().Should().BeGreaterThan(0.0f);
        boostedBands.Max().Should().BeGreaterThan(normalBands.Max());
        boostedBands.Max().Should().BeApproximately(normalBands.Max() * 2.0f, 0.05f);
    }

    [Fact]
    public void P7_AudioSubBassBand_ModulatesVibrationGlow()
    {
        // Pairwise P7: Sub-bass band amplitude (>60Hz) modulates dynamic drop-shadow glow radius/opacity
        float[] samples60Hz = SyntheticAudioGenerator.GenerateSineWave(60f, 44100f, 1024, 0.9f);
        float[] fft = AudioDspEngine.ComputeFftMagnitudes(samples60Hz, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16);

        float subBassLevel = bands[0] + bands[1];
        subBassLevel.Should().BeGreaterThan(0.2f);

        // Sub-bass modulates dynamic glow radius via production AudioDspEngine method
        double baseGlowRadius = 10.0;
        double scale = 20.0;
        double dynamicGlowRadius = AudioDspEngine.CalculateGlowRadius(subBassLevel, baseGlowRadius, scale);

        dynamicGlowRadius.Should().BeGreaterThan(baseGlowRadius);
        dynamicGlowRadius.Should().Be(baseGlowRadius + (subBassLevel * scale));

        // Boundary cases: zero, negative
        AudioDspEngine.CalculateGlowRadius(0.0f, baseGlowRadius, scale).Should().Be(baseGlowRadius);
        AudioDspEngine.CalculateGlowRadius(-1.0f, baseGlowRadius, scale).Should().Be(baseGlowRadius);
    }

    [Fact]
    public void P10_SettingsReload_AltersAudioBallisticsDecay()
    {
        // Pairwise P10: Changing attack/decay factors immediately alters smoothing filter decay rate
        float[] initialFrame = new[] { 1.0f };
        float[] silentFrame = new[] { 0.0f };

        // Test with slow decay (decayFactor = 0.1)
        float[] slowDecayed = AudioDspEngine.ApplyBallistics(silentFrame, initialFrame, attackFactor: 0.6f, decayFactor: 0.1f);

        // Test with fast decay (decayFactor = 0.5)
        float[] fastDecayed = AudioDspEngine.ApplyBallistics(silentFrame, initialFrame, attackFactor: 0.6f, decayFactor: 0.5f);

        // Faster decay drops level further
        fastDecayed[0].Should().BeLessThan(slowDecayed[0]);
    }
}
