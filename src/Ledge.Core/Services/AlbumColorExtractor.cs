namespace Ledge.Core.Services;

using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

public sealed record AlbumPalette
{
    public byte PrimaryR { get; init; } = 255;
    public byte PrimaryG { get; init; } = 255;
    public byte PrimaryB { get; init; } = 255;

    public string PrimaryHex => $"#{PrimaryR:X2}{PrimaryG:X2}{PrimaryB:X2}";
    public string SpecularRimHex => $"#B3{PrimaryR:X2}{PrimaryG:X2}{PrimaryB:X2}";
    public string AmbientGlowHex => $"#40{PrimaryR:X2}{PrimaryG:X2}{PrimaryB:X2}";
    public string BackgroundTintHex => $"#C0{Math.Min(255, (int)(PrimaryR * 0.08f + 10)):X2}{Math.Min(255, (int)(PrimaryG * 0.08f + 10)):X2}{Math.Min(255, (int)(PrimaryB * 0.08f + 14)):X2}";

    public static AlbumPalette Default { get; } = new()
    {
        PrimaryR = 255,
        PrimaryG = 255,
        PrimaryB = 255
    };

    public static AlbumPalette AntiGravityIdle { get; } = new()
    {
        PrimaryR = 203,
        PrimaryG = 213,
        PrimaryB = 225
    };
}

public static class AlbumColorExtractor
{
    public static async Task<AlbumPalette> ExtractFromBytesAsync(byte[]? imageBytes)
    {
        if (imageBytes == null || imageBytes.Length == 0)
        {
            return AlbumPalette.Default;
        }

        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(imageBytes);
                await writer.StoreAsync();
            }

            var decoder = await BitmapDecoder.CreateAsync(stream);
            var transform = new BitmapTransform
            {
                ScaledWidth = 32,
                ScaledHeight = 32,
                InterpolationMode = BitmapInterpolationMode.NearestNeighbor
            };

            var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Ignore,
                transform,
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);

            byte[] pixels = pixelData.DetachPixelData();
            return ExtractDominantPalette(pixels);
        }
        catch
        {
            return AlbumPalette.Default;
        }
    }

    public static AlbumPalette ExtractDominantPalette(byte[] bgraPixels)
    {
        if (bgraPixels == null || bgraPixels.Length < 4)
        {
            return AlbumPalette.Default;
        }

        const int binCount = 12;
        var binWeights = new float[binCount];
        var binR = new long[binCount];
        var binG = new long[binCount];
        var binB = new long[binCount];
        var binPixelCount = new int[binCount];

        int totalPixels = bgraPixels.Length / 4;
        for (int i = 0; i < totalPixels; i++)
        {
            int offset = i * 4;
            byte b = bgraPixels[offset];
            byte g = bgraPixels[offset + 1];
            byte r = bgraPixels[offset + 2];

            RgbToHsl(r, g, b, out float h, out float s, out float l);

            // Filter out near-blacks, near-whites, and neutral grays
            if (l < 0.15f || l > 0.92f || s < 0.20f)
            {
                continue;
            }

            int bin = Math.Clamp((int)(h / 30f), 0, binCount - 1);
            float weight = s * (1f - Math.Abs((2f * l) - 1f));

            binWeights[bin] += weight;
            binR[bin] += r;
            binG[bin] += g;
            binB[bin] += b;
            binPixelCount[bin]++;
        }

        int bestBin = -1;
        float maxWeight = 0f;
        for (int b = 0; b < binCount; b++)
        {
            if (binWeights[b] > maxWeight && binPixelCount[b] >= 3)
            {
                maxWeight = binWeights[b];
                bestBin = b;
            }
        }

        if (bestBin < 0 || binPixelCount[bestBin] == 0)
        {
            return AlbumPalette.Default;
        }

        byte finalR = (byte)Math.Clamp(binR[bestBin] / binPixelCount[bestBin], 0, 255);
        byte finalG = (byte)Math.Clamp(binG[bestBin] / binPixelCount[bestBin], 0, 255);
        byte finalB = (byte)Math.Clamp(binB[bestBin] / binPixelCount[bestBin], 0, 255);

        return new AlbumPalette
        {
            PrimaryR = finalR,
            PrimaryG = finalG,
            PrimaryB = finalB
        };
    }

    private static void RgbToHsl(byte rByte, byte gByte, byte bByte, out float h, out float s, out float l)
    {
        float r = rByte / 255f;
        float g = gByte / 255f;
        float b = bByte / 255f;

        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        float delta = max - min;

        l = (max + min) / 2f;

        if (delta < 0.0001f)
        {
            h = 0f;
            s = 0f;
            return;
        }

        s = l > 0.5f ? delta / (2f - max - min) : delta / (max + min);

        if (Math.Abs(max - r) < 0.0001f)
        {
            h = ((g - b) / delta) + (g < b ? 6f : 0f);
        }
        else if (Math.Abs(max - g) < 0.0001f)
        {
            h = ((b - r) / delta) + 2f;
        }
        else
        {
            h = ((r - g) / delta) + 4f;
        }

        h *= 60f;
        if (h < 0f) h += 360f;
    }
}
