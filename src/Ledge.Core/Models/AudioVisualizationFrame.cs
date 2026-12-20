namespace Ledge.Core.Abstractions;

public sealed record AudioVisualizationFrame
{
    public float PeakAmplitude { get; init; }
    public float RmsVolume { get; init; }
    public float[] SpectrumBands { get; init; } = Array.Empty<float>();
    public bool IsSilent { get; init; }

    public static AudioVisualizationFrame Empty(int bandCount = 16) => new()
    {
        PeakAmplitude = 0.0f,
        RmsVolume = 0.0f,
        SpectrumBands = new float[bandCount],
        IsSilent = true
    };
}

public sealed record AudioReactiveSettings
{
    public int BandCount { get; init; } = 16;
    public float Sensitivity { get; init; } = 1.0f;
    public float AttackFactor { get; init; } = 0.6f;
    public float DecayFactor { get; init; } = 0.15f;
    public int FftSize { get; init; } = 1024;
}
