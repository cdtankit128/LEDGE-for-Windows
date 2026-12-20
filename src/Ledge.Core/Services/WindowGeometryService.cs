namespace Ledge.Core.Services;

public enum WidgetVisualState
{
    Collapsed,
    Expanding,
    Expanded,
    Collapsing
}

public sealed class WindowGeometryService
{
    public const double BaseTopOffsetDip = 38.0; // ~1 cm at 96 DPI (96 / 2.54 ~= 37.8)
    public const double DefaultCollapsedWidth = 220.0;
    public const double DefaultCollapsedHeight = 42.0;
    public const double DefaultExpandedWidth = 510.0;
    public const double DefaultExpandedHeight = 180.0;

    public const int ExpandDebounceMs = 150;
    public const int CollapseHysteresisMs = 350;

    public static double CalculateTopPosition(double topOffsetDelta = 0.0, double baseTopOffset = BaseTopOffsetDip)
    {
        return baseTopOffset + topOffsetDelta;
    }

    public static double CalculateLeftPosition(double screenWidth, double windowWidth, double horizontalOffset = 0.0)
    {
        return ((screenWidth - windowWidth) / 2.0) + horizontalOffset;
    }

    public static double DipToPixels(double dip, double dpi = 96.0)
    {
        return dip * (dpi / 96.0);
    }

    public static double DipToCentimeters(double dip, double dpi = 96.0)
    {
        // 1 inch = 2.54 cm. Physical inches = pixels / dpi = (dip * (dpi / 96)) / dpi = dip / 96 inches.
        // Therefore, DIP to physical cm is (dip / 96.0) * 2.54 regardless of DPI scaling!
        return (dip / 96.0) * 2.54;
    }

    public static (double Left, double Top, double Width, double Height) CalculateWindowBounds(
        double screenWidth,
        double screenHeight,
        bool isExpanded,
        double topOffsetDelta = 0.0,
        double horizontalOffset = 0.0,
        double? customCollapsedWidth = null,
        double? customCollapsedHeight = null,
        double? customExpandedWidth = null,
        double? customExpandedHeight = null)
    {
        double width = isExpanded
            ? (customExpandedWidth ?? DefaultExpandedWidth)
            : (customCollapsedWidth ?? DefaultCollapsedWidth);

        double height = isExpanded
            ? (customExpandedHeight ?? DefaultExpandedHeight)
            : (customCollapsedHeight ?? DefaultCollapsedHeight);

        double top = CalculateTopPosition(topOffsetDelta);
        double left = CalculateLeftPosition(screenWidth, width, horizontalOffset);

        return (left, top, width, height);
    }

    /// <summary>
    /// Interaction state machine managing 150ms expand debounce, 350ms collapse hysteresis, and pin lock.
    /// </summary>
    public sealed class HoverStateMachine
    {
        public bool IsHovered { get; private set; }
        public bool IsPinned { get; set; }
        public bool IsExpanded { get; private set; }

        private DateTime? _hoverStartTime;
        private DateTime? _leaveStartTime;

        public event Action<bool>? ExpansionChanged;

        public void OnMouseEnter(DateTime timestamp)
        {
            IsHovered = true;
            _leaveStartTime = null;

            if (!IsExpanded)
            {
                _hoverStartTime ??= timestamp;
            }
        }

        public void OnMouseLeave(DateTime timestamp)
        {
            IsHovered = false;
            _hoverStartTime = null;

            if (IsExpanded && !IsPinned)
            {
                _leaveStartTime ??= timestamp;
            }
        }

        public void OnClick()
        {
            // Instant 0ms expand on click
            if (!IsExpanded)
            {
                IsExpanded = true;
                _hoverStartTime = null;
                _leaveStartTime = null;
                ExpansionChanged?.Invoke(true);
            }
        }

        public void Update(DateTime currentTimestamp)
        {
            // Check expand debounce (150ms)
            if (IsHovered && !IsExpanded && _hoverStartTime.HasValue)
            {
                if ((currentTimestamp - _hoverStartTime.Value).TotalMilliseconds >= ExpandDebounceMs)
                {
                    IsExpanded = true;
                    _hoverStartTime = null;
                    ExpansionChanged?.Invoke(true);
                }
            }

            // Check collapse hysteresis (350ms)
            if (!IsHovered && IsExpanded && !IsPinned && _leaveStartTime.HasValue)
            {
                if ((currentTimestamp - _leaveStartTime.Value).TotalMilliseconds >= CollapseHysteresisMs)
                {
                    IsExpanded = false;
                    _leaveStartTime = null;
                    ExpansionChanged?.Invoke(false);
                }
            }
        }

        public void ForceCollapse()
        {
            IsExpanded = false;
            _hoverStartTime = null;
            _leaveStartTime = null;
            ExpansionChanged?.Invoke(false);
        }
    }

    public sealed record ScreenInfo(int Index, double Left, double Top, double Width, double Height, bool IsPrimary);

    public static IReadOnlyList<ScreenInfo> GetScreens()
    {
        var screens = new System.Collections.Generic.List<ScreenInfo>();
        try
        {
            EnumDisplayMonitors(System.IntPtr.Zero, System.IntPtr.Zero, (System.IntPtr hMonitor, System.IntPtr hdcMonitor, ref FullScreenDetector.RECT lprcMonitor, System.IntPtr dwData) =>
            {
                var mi = new MonitorInfoEx { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MonitorInfoEx>() };
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    bool isPrimary = (mi.dwFlags & 1) != 0;
                    screens.Add(new ScreenInfo(
                        screens.Count,
                        mi.rcMonitor.Left,
                        mi.rcMonitor.Top,
                        mi.rcMonitor.Right - mi.rcMonitor.Left,
                        mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                        isPrimary));
                }
                return true;
            }, System.IntPtr.Zero);
        }
        catch
        {
        }

        if (screens.Count == 0)
        {
            screens.Add(new ScreenInfo(0, 0, 0, 1920, 1080, true));
        }

        return screens;
    }

    public static (double Left, double Top) CalculateWindowPositionOnScreen(
        ScreenInfo screen,
        double windowWidth,
        double topOffsetDelta = 0.0,
        double horizontalOffset = 0.0,
        double baseTopOffset = BaseTopOffsetDip)
    {
        double left = screen.Left + ((screen.Width - windowWidth) / 2.0) + horizontalOffset;
        double top = screen.Top + baseTopOffset + topOffsetDelta;
        return (left, top);
    }

    private delegate bool MonitorEnumProc(System.IntPtr hMonitor, System.IntPtr hdcMonitor, ref FullScreenDetector.RECT lprcMonitor, System.IntPtr dwData);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(System.IntPtr hdc, System.IntPtr lprcClip, MonitorEnumProc lpfnEnum, System.IntPtr dwData);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Auto)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public FullScreenDetector.RECT rcMonitor;
        public FullScreenDetector.RECT rcWork;
        public uint dwFlags;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
    private static extern bool GetMonitorInfo(System.IntPtr hMonitor, ref MonitorInfoEx lpmi);
}
