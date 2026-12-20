namespace Ledge.App.Controls;

using System;
using System.Windows;
using System.Windows.Media;

public class AudioSpectrumControl : FrameworkElement
{
    private static readonly Brush DefaultBarBrush = new LinearGradientBrush(
        Color.FromArgb(245, 255, 255, 255), // Crystal white top
        Color.FromArgb(160, 203, 213, 225), // Translucent platinum silver (#CBD5E1)
        new Point(0, 0),
        new Point(0, 1));

    private readonly float[] _currentLevels = new float[16];

    public static readonly DependencyProperty BandsProperty =
        DependencyProperty.Register(
            nameof(Bands),
            typeof(float[]),
            typeof(AudioSpectrumControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnBandsChanged));

    public float[]? Bands
    {
        get => (float[]?)GetValue(BandsProperty);
        set => SetValue(BandsProperty, value);
    }

    public static readonly DependencyProperty BarCountProperty =
        DependencyProperty.Register(
            nameof(BarCount),
            typeof(int),
            typeof(AudioSpectrumControl),
            new FrameworkPropertyMetadata(16, FrameworkPropertyMetadataOptions.AffectsRender));

    public int BarCount
    {
        get => (int)GetValue(BarCountProperty);
        set => SetValue(BarCountProperty, value);
    }

    public static readonly DependencyProperty BarBrushProperty =
        DependencyProperty.Register(
            nameof(BarBrush),
            typeof(Brush),
            typeof(AudioSpectrumControl),
            new FrameworkPropertyMetadata(DefaultBarBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush BarBrush
    {
        get => (Brush)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public AudioSpectrumControl()
    {
        Loaded += (s, e) => UpdateRenderingState();
        Unloaded += (s, e) => StopRendering();
    }

    public static readonly DependencyProperty IsMusicActiveProperty =
        DependencyProperty.Register(
            nameof(IsMusicActive),
            typeof(bool),
            typeof(AudioSpectrumControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIsMusicActiveChanged));

    public bool IsMusicActive
    {
        get => (bool)GetValue(IsMusicActiveProperty);
        set => SetValue(IsMusicActiveProperty, value);
    }

    private static void OnIsMusicActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioSpectrumControl ctrl)
        {
            ctrl.UpdateRenderingState();
        }
    }

    private bool _isHookedToRendering;

    private void UpdateRenderingState()
    {
        bool shouldRender = IsMusicActive || HasActiveLevels();
        if (shouldRender && !_isHookedToRendering && IsLoaded)
        {
            _isHookedToRendering = true;
            CompositionTarget.Rendering += OnCompositionRendering;
        }
        else if (!shouldRender && _isHookedToRendering)
        {
            StopRendering();
        }
    }

    private void StopRendering()
    {
        if (_isHookedToRendering)
        {
            _isHookedToRendering = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
        }
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        bool anyAboveMin = false;
        for (int i = 0; i < _currentLevels.Length; i++)
        {
            if (_currentLevels[i] > 0.005f)
            {
                _currentLevels[i] *= 0.85f;
                if (_currentLevels[i] < 0.005f)
                {
                    _currentLevels[i] = 0f;
                }
                else
                {
                    anyAboveMin = true;
                }
            }
            else
            {
                _currentLevels[i] = 0f;
            }
        }

        InvalidateVisual();

        if (!IsMusicActive && !anyAboveMin)
        {
            StopRendering();
        }
    }

    private bool HasActiveLevels()
    {
        for (int i = 0; i < _currentLevels.Length; i++)
        {
            if (_currentLevels[i] > 0.005f) return true;
        }
        return false;
    }

    private static void OnBandsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioSpectrumControl ctrl && e.NewValue is float[] newBands)
        {
            ctrl.UpdateBands(newBands);
        }
    }

    public void UpdateBands(float[] newBands)
    {
        if (newBands == null || newBands.Length == 0)
        {
            for (int i = 0; i < _currentLevels.Length; i++)
            {
                _currentLevels[i] = 0f;
            }
            UpdateRenderingState();
            InvalidateVisual();
            return;
        }

        int count = Math.Min(newBands.Length, _currentLevels.Length);
        for (int i = 0; i < count; i++)
        {
            float raw = newBands[i];

            // Acoustic equalization weighting: low frequencies (kick drum) have naturally high power,
            // while mids/highs (snares, hi-hats, vocals) need acoustic lift to match perceptual loudness.
            float freqTilt = 1.0f + (float)Math.Pow(i / (float)Math.Max(1, count - 1), 1.2) * 2.2f;
            float weighted = raw * freqTilt;

            // Logarithmic/square-root perceptual dynamic expansion
            // Makes real beats punch sharply while keeping loud passages cleanly bounded in [0, 1]
            float target = (float)Math.Clamp(Math.Pow(weighted * 3.2f, 0.55), 0.0, 1.0);

            if (target >= _currentLevels[i])
            {
                // Immediate snappy rise (0-latency beat kick)
                _currentLevels[i] = target;
            }
            else
            {
                // Smooth acoustic gravity release (85% decay per frame towards 0)
                float decayed = _currentLevels[i] * 0.85f;
                _currentLevels[i] = decayed < 0.005f ? 0f : decayed;
            }
        }

        UpdateRenderingState();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));

        int bars = Math.Max(4, Math.Min(BarCount, 16));
        if (width < 60)
        {
            bars = Math.Min(bars, 8);
        }

        double totalGapRatio = 0.28;
        double totalBarSpace = width * (1.0 - totalGapRatio);
        double barWidth = Math.Max(3.2, totalBarSpace / bars);
        double gap = (width - (bars * barWidth)) / Math.Max(1, bars - 1);
        gap = Math.Max(2.0, gap);

        double actualTotalWidth = (bars * barWidth) + ((bars - 1) * gap);
        double startX = Math.Max(0.0, (width - actualTotalWidth) / 2.0);
        double radius = barWidth / 2.0;

        Brush brush = CreateLuminousBrush(BarBrush);
        double maxBarHeight = height * 0.95;

        for (int i = 0; i < bars; i++)
        {
            // Cleanly interpolate / downsample across all 16 frequency bands
            float sampleIndex = (float)i / Math.Max(1, bars - 1) * (_currentLevels.Length - 1);
            int idx0 = (int)Math.Floor(sampleIndex);
            int idx1 = Math.Min(_currentLevels.Length - 1, idx0 + 1);
            float frac = sampleIndex - idx0;
            float val = (_currentLevels[idx0] * (1f - frac)) + (_currentLevels[idx1] * frac);

            if (val <= 0.005f)
            {
                continue; // Smoothly drops to 0 baseline without residual resting capsules
            }

            double minBarHeight = Math.Min(barWidth * 1.0, 4.0);
            double barHeight = Math.Clamp(val * maxBarHeight, minBarHeight, maxBarHeight);
            double x = startX + (i * (barWidth + gap));
            // Vertically centered expansion (Apple Dynamic Island style)
            double y = (height - barHeight) / 2.0;

            var barRect = new Rect(x, y, barWidth, barHeight);
            dc.DrawRoundedRectangle(brush, null, barRect, radius, radius);
        }

        dc.Pop();
    }

    private static Brush CreateLuminousBrush(Brush? sourceBrush)
    {
        if (sourceBrush is SolidColorBrush scb)
        {
            var col = scb.Color;
            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0.0)); // Crisp white specular cap
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(235, col.R, col.G, col.B), 0.4)); // Dominant track accent
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(170, (byte)(col.R * 0.8), (byte)(col.G * 0.8), (byte)(col.B * 0.8)), 1.0));
            grad.Freeze();
            return grad;
        }

        return sourceBrush ?? DefaultBarBrush;
    }
}
