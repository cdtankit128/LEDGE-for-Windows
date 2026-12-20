namespace Ledge.E2ETests.TestFixtures;

public static class SyntheticAudioGenerator
{
    public const float DefaultSampleRate = 44100.0f;

    public static float[] GenerateSilence(int sampleCount)
    {
        return new float[sampleCount];
    }

    public static float[] GenerateDigitalSilence(int sampleCount)
    {
        return GenerateSilence(sampleCount);
    }

    public static float[] GenerateSineWave(
        float frequencyHz,
        float sampleRate = DefaultSampleRate,
        int sampleCount = 1024,
        float amplitude = 1.0f)
    {
        float[] buffer = new float[sampleCount];
        float delta = (2.0f * MathF.PI * frequencyHz) / sampleRate;

        for (int i = 0; i < sampleCount; i++)
        {
            buffer[i] = amplitude * MathF.Sin(i * delta);
        }

        return buffer;
    }

    public static float[] GenerateStereoSineWave(
        float frequencyHz,
        float sampleRate = DefaultSampleRate,
        int frameCount = 1024,
        float amplitude = 1.0f)
    {
        float[] mono = GenerateSineWave(frequencyHz, sampleRate, frameCount, amplitude);
        return GenerateStereoInterleaved(mono, mono);
    }

    public static float[] GenerateStereoInterleaved(float[] left, float[] right)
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

    public static float[] GenerateSquareWave(int sampleCount = 1024, float amplitude = 1.0f, int period = 64)
    {
        float[] buffer = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            buffer[i] = ((i / (period / 2)) % 2 == 0) ? amplitude : -amplitude;
        }
        return buffer;
    }

    public static float[] GenerateImpulse(int sampleCount = 1024, float amplitude = 1.0f, int spikeIndex = 0)
    {
        float[] buffer = new float[sampleCount];
        if (spikeIndex >= 0 && spikeIndex < sampleCount)
        {
            buffer[spikeIndex] = amplitude;
        }
        return buffer;
    }

    public static float[] GenerateWhiteNoise(int sampleCount = 1024, float amplitude = 1.0f, int seed = 42)
    {
        var rand = new Random(seed);
        float[] buffer = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            buffer[i] = (float)((rand.NextDouble() * 2.0 - 1.0) * amplitude);
        }
        return buffer;
    }
}
