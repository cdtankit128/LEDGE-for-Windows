namespace Ledge.Tests;

using System;
using System.Threading.Tasks;
using Ledge.Core.Services;
using Xunit;

public class AlbumColorExtractorTests
{
    [Fact]
    public async Task ExtractFromBytesAsync_NullOrEmpty_ReturnsDefaultWhitePalette()
    {
        var resultNull = await AlbumColorExtractor.ExtractFromBytesAsync(null);
        var resultEmpty = await AlbumColorExtractor.ExtractFromBytesAsync(Array.Empty<byte>());

        Assert.Equal(255, resultNull.PrimaryR);
        Assert.Equal(255, resultNull.PrimaryG);
        Assert.Equal(255, resultNull.PrimaryB);
        Assert.Equal("#FFFFFF", resultNull.PrimaryHex);

        Assert.Equal(255, resultEmpty.PrimaryR);
        Assert.Equal("#FFFFFF", resultEmpty.PrimaryHex);
    }

    [Fact]
    public void ExtractDominantPalette_CyanPixels_ExtractsVibrantCyan()
    {
        // Create 32x32 image with vibrant cyan BGRA pixels (B=255, G=240, R=10, A=255)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 255;     // Blue
            bgra[i * 4 + 1] = 240; // Green
            bgra[i * 4 + 2] = 10;  // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        Assert.True(palette.PrimaryB > 200, "Expected high blue");
        Assert.True(palette.PrimaryG > 200, "Expected high green");
        Assert.True(palette.PrimaryR < 50, "Expected low red");
        Assert.StartsWith("#B3", palette.SpecularRimHex);
        Assert.StartsWith("#40", palette.AmbientGlowHex);
        Assert.StartsWith("#C0", palette.BackgroundTintHex);
    }

    [Fact]
    public void ExtractDominantPalette_NearBlackOrGray_FallsBackToDefault()
    {
        // Dark near-black pixels (L < 0.15)
        byte[] bgra = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++)
        {
            bgra[i * 4] = 10;
            bgra[i * 4 + 1] = 10;
            bgra[i * 4 + 2] = 10;
            bgra[i * 4 + 3] = 255;
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);
        Assert.Equal(255, palette.PrimaryR);
        Assert.Equal(255, palette.PrimaryG);
        Assert.Equal(255, palette.PrimaryB);
    }

    [Fact]
    public void ExtractDominantPalette_RedPixels_ExtractsTrueVibrantRed()
    {
        // Pure red pixels (H = 0°, S = 1.0, L = 0.5)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 0;       // Blue
            bgra[i * 4 + 1] = 0;   // Green
            bgra[i * 4 + 2] = 255; // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        // True vibrant red: High Red, Minimal Green, Minimal Blue
        Assert.True(palette.PrimaryR > 200, $"Expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryG < 50, $"Expected low green, got {palette.PrimaryG}");
        Assert.True(palette.PrimaryB < 50, $"Expected low blue, got {palette.PrimaryB}");
        Assert.Equal("#FF0000", palette.PrimaryHex);
    }

    [Fact]
    public void ExtractDominantPalette_CrimsonPixels_ExtractsTrueCrimson()
    {
        // Crimson pixels (R=240, G=10, B=60, H ≈ 347°)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 60;      // Blue
            bgra[i * 4 + 1] = 10;  // Green
            bgra[i * 4 + 2] = 240; // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        // True crimson: High Red, Low Green, Moderate-Low Blue
        Assert.True(palette.PrimaryR > 200, $"Expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryG < 50, $"Expected low green, got {palette.PrimaryG}");
        Assert.True(palette.PrimaryB < 100, $"Expected moderate-low blue, got {palette.PrimaryB}");
    }

    [Fact]
    public void ExtractDominantPalette_BoundaryHue30_RedOrange_ExtractsTrueRedOrange()
    {
        // Boundary hue 30.0° (RGB 255, 128, 0, quantized to H ≈ 30.12°)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 0;       // Blue
            bgra[i * 4 + 1] = 128; // Green
            bgra[i * 4 + 2] = 255; // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        // True red-orange: High Red, Moderate-High Green, Minimal Blue
        Assert.True(palette.PrimaryR > 200, $"Expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryG >= 100, $"Expected moderate/high green, got {palette.PrimaryG}");
        Assert.True(palette.PrimaryB < 50, $"Expected low blue, got {palette.PrimaryB}");
    }

    [Fact]
    public void ExtractDominantPalette_BoundaryHue330_Crimson_ExtractsTrueCrimson()
    {
        // Boundary hue 330.0° (RGB 255, 0, 128, quantized to H ≈ 329.88°)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 128;     // Blue
            bgra[i * 4 + 1] = 0;   // Green
            bgra[i * 4 + 2] = 255; // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        // True crimson hue 330°: High Red, Minimal Green, Moderate-High Blue
        Assert.True(palette.PrimaryR > 200, $"Expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryG < 50, $"Expected low green, got {palette.PrimaryG}");
        Assert.True(palette.PrimaryB >= 100, $"Expected moderate/high blue, got {palette.PrimaryB}");
    }

    [Fact]
    public void ExtractDominantPalette_PastelRed_DoesNotOverflowToDefaultWhite()
    {
        // Pastel red with nominal L=0.88, S=0.80 (RGB 255, 194, 194)
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = 194;     // Blue
            bgra[i * 4 + 1] = 194; // Green
            bgra[i * 4 + 2] = 255; // Red
            bgra[i * 4 + 3] = 255; // Alpha
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        // Should not overflow to Default pure white (255, 255, 255)
        // True pastel red: Red dominant over green and blue without artificial rotation
        Assert.True(palette.PrimaryR > palette.PrimaryB, "Expected true red higher than blue");
        Assert.True(palette.PrimaryR > palette.PrimaryG, "Expected true red higher than green");
    }

    [Fact]
    public void ExtractDominantPalette_ScarletBurgundyRubyHues_ExtractAccurately()
    {
        // 1. Scarlet (RGB 255, 36, 0)
        byte[] scarletBgra = CreateSolidBgra(255, 36, 0);
        var scarletPalette = AlbumColorExtractor.ExtractDominantPalette(scarletBgra);
        Assert.True(scarletPalette.PrimaryR > 200, "Scarlet expected high red");
        Assert.True(scarletPalette.PrimaryG < 60, "Scarlet expected low green");
        Assert.True(scarletPalette.PrimaryB < 50, "Scarlet expected low blue");

        // 2. Burgundy (RGB 128, 0, 32)
        byte[] burgundyBgra = CreateSolidBgra(128, 0, 32);
        var burgundyPalette = AlbumColorExtractor.ExtractDominantPalette(burgundyBgra);
        Assert.True(burgundyPalette.PrimaryR > 100, "Burgundy expected primary red dominance");
        Assert.True(burgundyPalette.PrimaryR > burgundyPalette.PrimaryB, "Burgundy expected red > blue");
        Assert.True(burgundyPalette.PrimaryG < 30, "Burgundy expected low green");

        // 3. Ruby Red (RGB 224, 17, 95)
        byte[] rubyBgra = CreateSolidBgra(224, 17, 95);
        var rubyPalette = AlbumColorExtractor.ExtractDominantPalette(rubyBgra);
        Assert.True(rubyPalette.PrimaryR > 180, "Ruby expected high red");
        Assert.True(rubyPalette.PrimaryR > rubyPalette.PrimaryB, "Ruby expected red > blue");
        Assert.True(rubyPalette.PrimaryG < 50, "Ruby expected low green");
    }

    [Fact]
    public void ExtractDominantPalette_AmberVioletEmeraldSapphire_ExtractAccurately()
    {
        // 1. Amber (RGB 255, 191, 0)
        byte[] amberBgra = CreateSolidBgra(255, 191, 0);
        var amberPalette = AlbumColorExtractor.ExtractDominantPalette(amberBgra);
        Assert.True(amberPalette.PrimaryR > 200, "Amber expected high red");
        Assert.True(amberPalette.PrimaryG > 150, "Amber expected high green");
        Assert.True(amberPalette.PrimaryB < 50, "Amber expected low blue");

        // 2. Violet (RGB 138, 43, 226)
        byte[] violetBgra = CreateSolidBgra(138, 43, 226);
        var violetPalette = AlbumColorExtractor.ExtractDominantPalette(violetBgra);
        Assert.True(violetPalette.PrimaryB > 180, "Violet expected high blue");
        Assert.True(violetPalette.PrimaryR > 100, "Violet expected moderate/high red");
        Assert.True(violetPalette.PrimaryG < 80, "Violet expected low green");

        // 3. Emerald (RGB 80, 200, 120)
        byte[] emeraldBgra = CreateSolidBgra(80, 200, 120);
        var emeraldPalette = AlbumColorExtractor.ExtractDominantPalette(emeraldBgra);
        Assert.True(emeraldPalette.PrimaryG > 160, "Emerald expected high green");
        Assert.True(emeraldPalette.PrimaryG > emeraldPalette.PrimaryR, "Emerald expected green > red");
        Assert.True(emeraldPalette.PrimaryG > emeraldPalette.PrimaryB, "Emerald expected green > blue");

        // 4. Sapphire (RGB 15, 82, 186)
        byte[] sapphireBgra = CreateSolidBgra(15, 82, 186);
        var sapphirePalette = AlbumColorExtractor.ExtractDominantPalette(sapphireBgra);
        Assert.True(sapphirePalette.PrimaryB > 150, "Sapphire expected high blue");
        Assert.True(sapphirePalette.PrimaryB > sapphirePalette.PrimaryR, "Sapphire expected blue > red");
        Assert.True(sapphirePalette.PrimaryR < 50, "Sapphire expected low red");
    }

    [Fact]
    public void AlbumPalette_DarkObsidianBackgroundTint_RendersDeepDarkObsidian()
    {
        // Check Default white palette background tint
        string defaultTint = AlbumPalette.Default.BackgroundTintHex;
        Assert.StartsWith("#C0", defaultTint);
        int r = Convert.ToInt32(defaultTint.Substring(3, 2), 16);
        int g = Convert.ToInt32(defaultTint.Substring(5, 2), 16);
        int b = Convert.ToInt32(defaultTint.Substring(7, 2), 16);
        Assert.True(r <= 35, $"Default background tint R={r} should be dark obsidian (<= 35)");
        Assert.True(g <= 35, $"Default background tint G={g} should be dark obsidian (<= 35)");
        Assert.True(b <= 40, $"Default background tint B={b} should be dark obsidian (<= 40)");

        // Check AntiGravityIdle palette background tint
        string idleTint = AlbumPalette.AntiGravityIdle.BackgroundTintHex;
        Assert.StartsWith("#C0", idleTint);
        int idleR = Convert.ToInt32(idleTint.Substring(3, 2), 16);
        int idleG = Convert.ToInt32(idleTint.Substring(5, 2), 16);
        int idleB = Convert.ToInt32(idleTint.Substring(7, 2), 16);
        Assert.True(idleR <= 35, $"Idle background tint R={idleR} should be dark obsidian (<= 35)");
        Assert.True(idleG <= 35, $"Idle background tint G={idleG} should be dark obsidian (<= 35)");
        Assert.True(idleB <= 40, $"Idle background tint B={idleB} should be dark obsidian (<= 40)");
    }

    private static byte[] CreateSolidBgra(byte r, byte g, byte b)
    {
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            bgra[i * 4] = b;
            bgra[i * 4 + 1] = g;
            bgra[i * 4 + 2] = r;
            bgra[i * 4 + 3] = 255;
        }
        return bgra;
    }

    [Fact]
    public void AntiGravityIdle_Palette_HasPlatinumSilverValues()
    {
        var idle = AlbumPalette.AntiGravityIdle;
        Assert.Equal(203, idle.PrimaryR);
        Assert.Equal(213, idle.PrimaryG);
        Assert.Equal(225, idle.PrimaryB);
        Assert.Equal("#CBD5E1", idle.PrimaryHex);
    }

    [Fact]
    public async Task ExtractFromBytesAsync_InvalidBytes_ReturnsDefaultWhitePalette()
    {
        byte[] invalidBytes = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var result = await AlbumColorExtractor.ExtractFromBytesAsync(invalidBytes);

        Assert.Equal(255, result.PrimaryR);
        Assert.Equal(255, result.PrimaryG);
        Assert.Equal(255, result.PrimaryB);
        Assert.Equal("#FFFFFF", result.PrimaryHex);
    }

    [Fact]
    public async Task ExtractFromBytesAsync_ValidRedBmpBytes_ExtractsTrueRed()
    {
        byte[] redBmp = CreateSolidBmpBytes(32, 32, 255, 0, 0);
        var result = await AlbumColorExtractor.ExtractFromBytesAsync(redBmp);

        Assert.True(result.PrimaryR > 200, $"Expected high red from decoded BMP, got {result.PrimaryR}");
        Assert.True(result.PrimaryG < 50, $"Expected low green from decoded BMP, got {result.PrimaryG}");
        Assert.True(result.PrimaryB < 50, $"Expected low blue from decoded BMP, got {result.PrimaryB}");
    }

    [Theory]
    [InlineData(255, 0, 0)]       // Pure Red
    [InlineData(220, 20, 60)]     // Crimson
    [InlineData(255, 36, 0)]      // Scarlet
    [InlineData(128, 0, 32)]      // Burgundy
    [InlineData(224, 17, 95)]     // Ruby
    [InlineData(0, 255, 0)]       // Pure Green
    [InlineData(0, 0, 255)]       // Pure Blue
    [InlineData(255, 255, 255)]   // Pure White
    [InlineData(0, 0, 0)]         // Pure Black
    public void AlbumPalette_BackgroundTintHex_AllExtremePrimaryColors_RemainDeepDarkObsidian(byte pr, byte pg, byte pb)
    {
        var palette = new AlbumPalette { PrimaryR = pr, PrimaryG = pg, PrimaryB = pb };
        string tint = palette.BackgroundTintHex;

        Assert.StartsWith("#C0", tint);
        int r = Convert.ToInt32(tint.Substring(3, 2), 16);
        int g = Convert.ToInt32(tint.Substring(5, 2), 16);
        int b = Convert.ToInt32(tint.Substring(7, 2), 16);

        Assert.True(r <= 35, $"Background tint R={r} for primary ({pr},{pg},{pb}) should be <= 35");
        Assert.True(g <= 35, $"Background tint G={g} for primary ({pr},{pg},{pb}) should be <= 35");
        Assert.True(b <= 40, $"Background tint B={b} for primary ({pr},{pg},{pb}) should be <= 40");
    }

    [Fact]
    public void ExtractDominantPalette_DeepCrimsonHue_ExtractsAccurately()
    {
        // Deep Crimson (RGB 170, 0, 40, H ≈ 345.9°)
        byte[] bgra = CreateSolidBgra(170, 0, 40);
        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        Assert.True(palette.PrimaryR > 150, $"Deep crimson expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryR > palette.PrimaryB, "Deep crimson expected red > blue");
        Assert.True(palette.PrimaryG < 20, $"Deep crimson expected minimal green, got {palette.PrimaryG}");
    }

    [Fact]
    public void ExtractDominantPalette_VibrantRedWithWhiteAndBlackBackground_ExtractsVibrantRed()
    {
        // Realistic album cover composition:
        // 50% white background, 30% black frame, 20% vibrant scarlet subject
        byte[] bgra = new byte[32 * 32 * 4];
        for (int i = 0; i < 32 * 32; i++)
        {
            if (i < 512) // 50% white
            {
                bgra[i * 4] = 255;
                bgra[i * 4 + 1] = 255;
                bgra[i * 4 + 2] = 255;
                bgra[i * 4 + 3] = 255;
            }
            else if (i < 819) // 30% black
            {
                bgra[i * 4] = 10;
                bgra[i * 4 + 1] = 10;
                bgra[i * 4 + 2] = 10;
                bgra[i * 4 + 3] = 255;
            }
            else // 20% vibrant red
            {
                bgra[i * 4] = 5;       // Blue
                bgra[i * 4 + 1] = 15;  // Green
                bgra[i * 4 + 2] = 245; // Red
                bgra[i * 4 + 3] = 255;
            }
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);

        Assert.True(palette.PrimaryR > 200, $"Expected high red, got {palette.PrimaryR}");
        Assert.True(palette.PrimaryG < 50, $"Expected low green, got {palette.PrimaryG}");
        Assert.True(palette.PrimaryB < 50, $"Expected low blue, got {palette.PrimaryB}");
    }

    [Fact]
    public void ExtractDominantPalette_AllPureWhiteOrAllPureGray_FallsBackToDefault()
    {
        // 1. All pure white (L=1.0 > 0.92)
        byte[] whiteBgra = CreateSolidBgra(255, 255, 255);
        var whitePalette = AlbumColorExtractor.ExtractDominantPalette(whiteBgra);
        Assert.Equal(255, whitePalette.PrimaryR);
        Assert.Equal(255, whitePalette.PrimaryG);
        Assert.Equal(255, whitePalette.PrimaryB);

        // 2. All neutral gray (S=0.0 < 0.20)
        byte[] grayBgra = CreateSolidBgra(128, 128, 128);
        var grayPalette = AlbumColorExtractor.ExtractDominantPalette(grayBgra);
        Assert.Equal(255, grayPalette.PrimaryR);
        Assert.Equal(255, grayPalette.PrimaryG);
        Assert.Equal(255, grayPalette.PrimaryB);
    }

    [Fact]
    public void ExtractDominantPalette_BelowPixelCountThreshold_FallsBackToDefault()
    {
        // Only 2 red pixels (below binPixelCount threshold of 3), rest pure black
        byte[] bgra = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++)
        {
            bgra[i * 4] = 0;
            bgra[i * 4 + 1] = 0;
            bgra[i * 4 + 2] = i < 2 ? (byte)255 : (byte)0;
            bgra[i * 4 + 3] = 255;
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);
        Assert.Equal(255, palette.PrimaryR);
        Assert.Equal(255, palette.PrimaryG);
        Assert.Equal(255, palette.PrimaryB);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public void ExtractDominantPalette_TruncatedOrUnalignedBuffers_NeverThrowsAndReturnsDefault(int length)
    {
        byte[] unaligned = new byte[length];
        Array.Fill(unaligned, (byte)255);

        var palette = AlbumColorExtractor.ExtractDominantPalette(unaligned);

        Assert.NotNull(palette);
        Assert.Equal(255, palette.PrimaryR);
        Assert.Equal(255, palette.PrimaryG);
        Assert.Equal(255, palette.PrimaryB);
    }

    [Fact]
    public void ExtractDominantPalette_ExactlyThreePixelsAtThreshold_ExtractsColorSuccessfully()
    {
        // Exactly 3 red pixels (meets binPixelCount >= 3 threshold), rest near black
        byte[] bgra = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++)
        {
            bgra[i * 4] = 0;
            bgra[i * 4 + 1] = 0;
            bgra[i * 4 + 2] = i < 3 ? (byte)255 : (byte)10;
            bgra[i * 4 + 3] = 255;
        }

        var palette = AlbumColorExtractor.ExtractDominantPalette(bgra);
        Assert.Equal(255, palette.PrimaryR);
        Assert.Equal(0, palette.PrimaryG);
        Assert.Equal(0, palette.PrimaryB);
        Assert.Equal("#FF0000", palette.PrimaryHex);
    }

    [Fact]
    public async Task ExtractFromBytesAsync_MultiColoredBmp_ExtractsDominantWarmColor()
    {
        // 32x32 BMP: 75% Scarlet (255, 36, 0) and 25% near-black
        int width = 32, height = 32;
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

        int totalPixels = width * height;
        for (int i = 0; i < totalPixels; i++)
        {
            int offset = 54 + (i * 4);
            if (i < totalPixels * 3 / 4)
            {
                bmp[offset] = 0;       // Blue
                bmp[offset + 1] = 36;  // Green
                bmp[offset + 2] = 255; // Red
                bmp[offset + 3] = 255;
            }
            else
            {
                bmp[offset] = 10;
                bmp[offset + 1] = 10;
                bmp[offset + 2] = 10;
                bmp[offset + 3] = 255;
            }
        }

        var result = await AlbumColorExtractor.ExtractFromBytesAsync(bmp);
        Assert.True(result.PrimaryR > 200, $"Expected high red, got {result.PrimaryR}");
        Assert.True(result.PrimaryG < 60, $"Expected low green, got {result.PrimaryG}");
        Assert.True(result.PrimaryB < 50, $"Expected low blue, got {result.PrimaryB}");
    }

    private static byte[] CreateSolidBmpBytes(int width, int height, byte r, byte g, byte b)
    {
        int rowStride = width * 4;
        int pixelDataSize = rowStride * height;
        int fileSize = 54 + pixelDataSize;
        byte[] bmp = new byte[fileSize];

        // File header (14 bytes)
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);

        // DIB header (40 bytes, BITMAPINFOHEADER)
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(width).CopyTo(bmp, 18);
        BitConverter.GetBytes(height).CopyTo(bmp, 22);
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)32).CopyTo(bmp, 28);
        BitConverter.GetBytes(0).CopyTo(bmp, 30);
        BitConverter.GetBytes(pixelDataSize).CopyTo(bmp, 34);

        // Pixel data (BGRA)
        for (int i = 54; i < fileSize; i += 4)
        {
            bmp[i] = b;
            bmp[i + 1] = g;
            bmp[i + 2] = r;
            bmp[i + 3] = 255;
        }

        return bmp;
    }
}
