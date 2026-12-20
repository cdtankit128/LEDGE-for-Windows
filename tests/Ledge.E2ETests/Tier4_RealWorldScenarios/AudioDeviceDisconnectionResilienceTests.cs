using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class AudioDeviceDisconnectionResilienceTests
{
    [Fact]
    public void Scenario5_AudioDeviceDisconnect_DecaysVisualsAndRecovers()
    {
        // Scenario 5: Audio Device Change & Silence Handling
        // 1. Audio stream active
        float[] activeAudio = SyntheticAudioGenerator.GenerateSineWave(440f, 44100f, 1024, 0.8f);
        float[] activeFft = AudioDspEngine.ComputeFftMagnitudes(activeAudio, 1024);
        float[] activeBands = AudioDspEngine.GroupIntoLogarithmicBands(activeFft, 16);
        float[] smoothed = AudioDspEngine.ApplyBallistics(activeBands, Array.Empty<float>(), attackFactor: 0.6f, decayFactor: 0.2f);

        smoothed.Max().Should().BeGreaterThan(0.0f);

        // 2. Audio stream disconnects / feeds silence
        float[] silence = SyntheticAudioGenerator.GenerateDigitalSilence(1024);
        float[] silenceFft = AudioDspEngine.ComputeFftMagnitudes(silence, 1024);
        float[] silenceBands = AudioDspEngine.GroupIntoLogarithmicBands(silenceFft, 16);

        // 3. Spectrum smoothly decays to zero over subsequent frames
        for (int frame = 0; frame < 20; frame++)
        {
            smoothed = AudioDspEngine.ApplyBallistics(silenceBands, smoothed, attackFactor: 0.6f, decayFactor: 0.2f);
        }

        smoothed.Max().Should().BeLessThan(0.05f, "visualizer must decay smoothly toward zero during silence/disconnect");

        // 4. Audio reconnects -> recovers capture
        float[] reconnectedAudio = SyntheticAudioGenerator.GenerateSineWave(1000f, 44100f, 1024, 1.0f);
        float[] recFft = AudioDspEngine.ComputeFftMagnitudes(reconnectedAudio, 1024);
        float[] recBands = AudioDspEngine.GroupIntoLogarithmicBands(recFft, 16, sensitivity: 2.0f);
        smoothed = AudioDspEngine.ApplyBallistics(recBands, smoothed, attackFactor: 0.6f, decayFactor: 0.2f);

        smoothed.Max().Should().BeGreaterThan(0.05f, "visualizer must immediately recover when audio resumes");
    }
}
