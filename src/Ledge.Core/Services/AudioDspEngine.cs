namespace Ledge.Core.Services;

public static class AudioDspEngine
{
    public const int DefaultFftSize = 1024;
    public const int DefaultBandCount = 16;

    /// <summary>
    /// Demuxes 32-bit IEEE float stereo interleaved samples to mono.
    /// </summary>
    public static float[] DemuxStereoToMono(float[] stereoInterleaved)
    {
        if (stereoInterleaved == null || stereoInterleaved.Length == 0)
            return Array.Empty<float>();

        int monoLength = stereoInterleaved.Length / 2;
        float[] mono = new float[monoLength];

        for (int i = 0; i < monoLength; i++)
        {
            float left = stereoInterleaved[i * 2];
            float right = stereoInterleaved[i * 2 + 1];
            mono[i] = (left + right) * 0.5f;
        }

        return mono;
    }

    /// <summary>
    /// Computes the normalized peak amplitude [0.0, 1.0].
    /// </summary>
    public static float ComputePeakVolume(float[] samples)
    {
        if (samples == null || samples.Length == 0)
            return 0.0f;

        float max = 0.0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float abs = MathF.Abs(samples[i]);
            if (abs > max) max = abs;
        }

        if (float.IsNaN(max) || float.IsInfinity(max))
            return 0.0f;

        return Math.Clamp(max, 0.0f, 1.0f);
    }

    /// <summary>
    /// Computes the root-mean-square (RMS) volume level.
    /// </summary>
    public static float ComputeRmsVolume(float[] samples)
    {
        if (samples == null || samples.Length == 0)
            return 0.0f;

        double sumSquares = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            float s = samples[i];
            sumSquares += s * s;
        }

        double rms = Math.Sqrt(sumSquares / samples.Length);
        if (double.IsNaN(rms) || double.IsInfinity(rms))
            return 0.0f;

        return (float)Math.Clamp(rms, 0.0, 1.0);
    }

    /// <summary>
    /// Applies Hann window to samples in-place or returning a new buffer.
    /// </summary>
    public static float[] ApplyHannWindow(float[] samples)
    {
        if (samples == null || samples.Length == 0)
            return Array.Empty<float>();

        int n = samples.Length;
        float[] windowed = new float[n];
        for (int i = 0; i < n; i++)
        {
            float w = 0.5f * (1.0f - MathF.Cos(2.0f * MathF.PI * i / (n - 1)));
            windowed[i] = samples[i] * w;
        }
        return windowed;
    }

    /// <summary>
    /// Computes 1024-point FFT with Hann windowing, returning 512 magnitude bins.
    /// </summary>
    public static float[] ComputeFftMagnitudes(float[] samples, int fftSize = DefaultFftSize)
    {
        if (samples == null || samples.Length == 0)
            return new float[fftSize / 2];

        // Prepare buffer padded or truncated to fftSize
        float[] buffer = new float[fftSize];
        int copyCount = Math.Min(samples.Length, fftSize);
        Array.Copy(samples, buffer, copyCount);

        // Apply Hann window
        buffer = ApplyHannWindow(buffer);

        // Simple Radix-2 Cooley-Tukey FFT
        Complex[] complex = new Complex[fftSize];
        for (int i = 0; i < fftSize; i++)
        {
            complex[i] = new Complex(buffer[i], 0.0f);
        }

        FftInPlace(complex);

        int binCount = fftSize / 2;
        float[] magnitudes = new float[binCount];
        float normalization = 2.0f / fftSize;

        for (int i = 0; i < binCount; i++)
        {
            float mag = complex[i].Magnitude * normalization;
            if (float.IsNaN(mag) || float.IsInfinity(mag))
                mag = 0.0f;
            magnitudes[i] = mag;
        }

        return magnitudes;
    }

    /// <summary>
    /// Groups 512 FFT bins into 16 logarithmic frequency bands.
    /// </summary>
    public static float[] GroupIntoLogarithmicBands(
        float[] binMagnitudes,
        int bandCount = DefaultBandCount,
        float sampleRate = 44100f,
        float minFreq = 20f,
        float maxFreq = 20000f,
        float sensitivity = 1.0f)
    {
        if (binMagnitudes == null || binMagnitudes.Length == 0)
            return new float[bandCount];

        int fftBins = binMagnitudes.Length;
        float binWidth = (sampleRate / 2.0f) / fftBins;
        float[] bands = new float[bandCount];

        float logMin = MathF.Log10(minFreq);
        float logMax = MathF.Log10(maxFreq);
        float step = (logMax - logMin) / bandCount;

        int lastBin = 0;
        for (int b = 0; b < bandCount; b++)
        {
            float fLow = MathF.Pow(10, logMin + b * step);
            float fHigh = MathF.Pow(10, logMin + (b + 1) * step);

            int startBin = (b == 0) ? 0 : Math.Max(lastBin, (int)Math.Round(fLow / binWidth));
            int endBin = Math.Clamp((int)Math.Round(fHigh / binWidth), startBin, fftBins - 1);
            lastBin = endBin;

            float sum = 0.0f;
            int count = 0;
            for (int i = startBin; i <= endBin; i++)
            {
                sum += binMagnitudes[i];
                count++;
            }

            float avg = count > 0 ? (sum / count) : 0.0f;
            bands[b] = avg * sensitivity;
        }

        return bands;
    }

    /// <summary>
    /// Applies attack/decay smoothing ballistics.
    /// </summary>
    public static float[] ApplyBallistics(
        float[] currentBands,
        float[] previousBands,
        float attackFactor = 0.6f,
        float decayFactor = 0.15f)
    {
        if (currentBands == null || currentBands.Length == 0)
            return Array.Empty<float>();

        int count = currentBands.Length;
        float[] smoothed = new float[count];

        for (int i = 0; i < count; i++)
        {
            float cur = currentBands[i];
            float prev = (previousBands != null && i < previousBands.Length) ? previousBands[i] : 0.0f;

            if (cur > prev)
            {
                smoothed[i] = prev + attackFactor * (cur - prev);
            }
            else
            {
                smoothed[i] = prev - decayFactor * (prev - cur);
            }

            if (float.IsNaN(smoothed[i]) || float.IsInfinity(smoothed[i]))
                smoothed[i] = 0.0f;

            smoothed[i] = Math.Clamp(smoothed[i], 0.0f, 1.0f);
        }

        return smoothed;
    }

    /// <summary>
    /// Calculates dynamic glow radius modulated by the sub-bass energy level.
    /// </summary>
    public static double CalculateGlowRadius(float subBassLevel, double baseRadius = 10.0, double scale = 20.0)
    {
        if (float.IsNaN(subBassLevel) || float.IsInfinity(subBassLevel) || subBassLevel < 0.0f)
        {
            subBassLevel = 0.0f;
        }

        return baseRadius + ((double)subBassLevel * scale);
    }

    /// <summary>
    /// Tracks recent signal energy and computes dynamic automatic gain control (AGC)
    /// to normalize visualizer dynamics independently of playback volume.
    /// </summary>
    public static float ComputeAdaptiveGain(
        float currentPeak,
        float currentRms,
        ref float recentPeakTracker,
        float targetPeak = 0.85f,
        float minPeakFloor = 0.015f,
        float fastAttack = 0.50f,
        float slowDecay = 0.05f,
        float maxGainBoost = 35.0f)
    {
        if (currentPeak < 0.0005f && currentRms < 0.0003f)
        {
            // Pure digital silence - do not amplify background noise
            return 1.0f;
        }

        if (float.IsNaN(currentPeak) || float.IsInfinity(currentPeak)) currentPeak = 0.0f;
        if (float.IsNaN(recentPeakTracker) || float.IsInfinity(recentPeakTracker) || recentPeakTracker < minPeakFloor)
        {
            recentPeakTracker = minPeakFloor;
        }

        if (currentPeak > recentPeakTracker)
        {
            // Fast attack when volume turns up (adapts in ~2-3 frames)
            recentPeakTracker += fastAttack * (currentPeak - recentPeakTracker);
        }
        else
        {
            // Smooth decay when volume turns down (~1.5s adaptation)
            recentPeakTracker -= slowDecay * (recentPeakTracker - currentPeak);
        }

        recentPeakTracker = Math.Clamp(recentPeakTracker, minPeakFloor, 1.0f);

        float gain = targetPeak / recentPeakTracker;
        if (float.IsNaN(gain) || float.IsInfinity(gain))
            gain = 1.0f;

        return Math.Clamp(gain, 0.8f, maxGainBoost);
    }

    private struct Complex
    {
        public float Real;
        public float Imag;

        public Complex(float real, float imag)
        {
            Real = real;
            Imag = imag;
        }

        public float Magnitude => MathF.Sqrt(Real * Real + Imag * Imag);

        public static Complex operator +(Complex a, Complex b) => new(a.Real + b.Real, a.Imag + b.Imag);
        public static Complex operator -(Complex a, Complex b) => new(a.Real - b.Real, a.Imag - b.Imag);
        public static Complex operator *(Complex a, Complex b) =>
            new(a.Real * b.Real - a.Imag * b.Imag, a.Real * b.Imag + a.Imag * b.Real);
    }

    private static void FftInPlace(Complex[] data)
    {
        int n = data.Length;
        if ((n & (n - 1)) != 0)
            throw new ArgumentException("FFT size must be a power of 2.");

        // Bit-reversal
        int j = 0;
        for (int i = 0; i < n - 1; i++)
        {
            if (i < j)
            {
                Complex temp = data[i];
                data[i] = data[j];
                data[j] = temp;
            }

            int k = n >> 1;
            while (k <= j)
            {
                j -= k;
                k >>= 1;
            }
            j += k;
        }

        // Cooley-Tukey decimation-in-time
        for (int len = 2; len <= n; len <<= 1)
        {
            float angle = -2.0f * MathF.PI / len;
            Complex wlen = new Complex(MathF.Cos(angle), MathF.Sin(angle));
            for (int i = 0; i < n; i += len)
            {
                Complex w = new Complex(1.0f, 0.0f);
                for (int m = 0; m < len / 2; m++)
                {
                    Complex u = data[i + m];
                    Complex v = data[i + m + len / 2] * w;
                    data[i + m] = u + v;
                    data[i + m + len / 2] = u - v;
                    w = w * wlen;
                }
            }
        }
    }
}
