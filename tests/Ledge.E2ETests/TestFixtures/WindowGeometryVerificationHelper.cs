using Ledge.Core.Services;

namespace Ledge.E2ETests.TestFixtures;

public static class WindowGeometryVerificationHelper
{
    public const double Standard96Dpi = 96.0;
    public const double BaseTopOffsetDip = 38.0; // ~1 cm
    public const double CollapsedWidth = 220.0;
    public const double CollapsedHeight = 42.0;
    public const double ExpandedWidth = 510.0;
    public const double ExpandedHeight = 180.0;

    public const int DebounceMs = 150;
    public const int HysteresisMs = 350;

    public static double CalculatePhysicalOffsetCm(double dip, double dpi = Standard96Dpi)
    {
        // 1 DIP = 1/96 inch. 1 inch = 2.54 cm.
        return (dip / 96.0) * 2.54;
    }

    public static double CalculateLeft(double screenWidth, double elementWidth, double horizontalOffset = 0.0)
    {
        return ((screenWidth - elementWidth) / 2.0) + horizontalOffset;
    }

    public static double CalculateTop(double topOffsetDelta = 0.0, double baseTopOffset = BaseTopOffsetDip)
    {
        return baseTopOffset + topOffsetDelta;
    }

    public static double DipToPhysicalPixels(double dip, double dpiScale)
    {
        return dip * dpiScale;
    }

    public static (double X, double Y, double Width, double Height) CalculateBounds(
        double screenX,
        double screenWidth,
        double screenHeight,
        bool isExpanded,
        double topOffsetDelta = 0.0,
        double horizontalOffset = 0.0)
    {
        double width = isExpanded ? ExpandedWidth : CollapsedWidth;
        double height = isExpanded ? ExpandedHeight : CollapsedHeight;
        double x = screenX + CalculateLeft(screenWidth, width, horizontalOffset);
        double y = CalculateTop(topOffsetDelta);

        return (x, y, width, height);
    }

    public static WindowGeometryService.HoverStateMachine CreateStateMachine()
    {
        return new WindowGeometryService.HoverStateMachine();
    }
}
