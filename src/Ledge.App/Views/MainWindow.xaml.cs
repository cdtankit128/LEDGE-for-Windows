namespace Ledge.App.Views;

using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Ledge.App.Interop;
using Ledge.App.Services;
using Ledge.App.ViewModels;
using Ledge.Core.Services;
using Microsoft.Win32;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly SystemTrayService _trayService;
    private IslandVisualState _currentVisualState = IslandVisualState.IdleDot;
    private SettingsWindow? _settingsDialog;
    private readonly DispatcherTimer _clickTimer = new();
    private int _clickCount = 0;
    private IntPtr _hwnd = IntPtr.Zero;

    private const int WM_CLIPBOARDUPDATE = 0x031D;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _clickTimer.Interval = TimeSpan.FromMilliseconds(260);
        _clickTimer.Tick += ClickTimer_Tick;

        _hotkeyService = new GlobalHotkeyService();
        _trayService = new SystemTrayService();

        _hotkeyService.ToggleExpandRequested += () => _viewModel.ToggleExpand();
        _hotkeyService.TogglePinRequested += () => _viewModel.TogglePin();
        _hotkeyService.OpenSettingsRequested += ShowSettings;

        _trayService.ToggleExpandRequested += () => _viewModel.ToggleExpand();
        _trayService.TogglePinRequested += () => _viewModel.TogglePin();
        _trayService.OpenSettingsRequested += ShowSettings;
        _trayService.ReconnectAudioRequested += () => _viewModel.RestartAudio();
        _trayService.ExitRequested += () => Application.Current.Shutdown();

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.RequestOpenSettings += ShowSettings;
        _viewModel.RequestEnsureTopmost += ViewModel_RequestEnsureTopmost;

        Loaded += MainWindow_Loaded;
        SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.EnableToolWindowAndNoActivate(_hwnd);

        var source = HwndSource.FromHwnd(_hwnd);
        source?.AddHook(WndProc);

        _hotkeyService.Register(_hwnd);
        _trayService.Initialize(_hwnd);
        AddClipboardFormatListener(_hwnd);

        UpdateWindowPosition();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_CLIPBOARDUPDATE)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string text = Clipboard.GetText();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        _viewModel.AddClipboardText(text);
                    }
                }
            }
            catch
            {
            }
            handled = true;
        }
        else if (msg == NativeMethods.WM_NCHITTEST)
        {
            int x = unchecked((short)(long)lParam);
            int y = unchecked((short)((long)lParam >> 16));
            Point screenPt = new Point(x, y);

            try
            {
                Point windowPt = PointFromScreen(screenPt);
                if (IsPointInsideInteractivePill(windowPt))
                {
                    handled = true;
                    return new IntPtr(NativeMethods.HTCLIENT);
                }
                else
                {
                    handled = true;
                    return new IntPtr(NativeMethods.HTTRANSPARENT);
                }
            }
            catch
            {
                return IntPtr.Zero;
            }
        }
        else if (msg == NativeMethods.WM_HOTKEY)
        {
            _hotkeyService.HandleHotkeyMessage(wParam.ToInt32());
            handled = true;
        }
        else if (msg == SystemTrayService.WM_TRAYICON)
        {
            _trayService.HandleTrayMessage(lParam.ToInt32());
            handled = true;
        }
        else if (msg == NativeMethods.WM_DPICHANGED || msg == NativeMethods.WM_DISPLAYCHANGE)
        {
            UpdateWindowPosition();
        }

        return IntPtr.Zero;
    }

    private bool IsPointInsideInteractivePill(Point windowPt)
    {
        if (PillBorder == null || !PillBorder.IsVisible) return false;
        try
        {
            var transform = PillBorder.TransformToAncestor(this);
            var bounds = transform.TransformBounds(new Rect(0, 0, PillBorder.ActualWidth, PillBorder.ActualHeight));
            bounds.Inflate(4, 4);
            return bounds.Contains(windowPt);
        }
        catch
        {
            return false;
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateWindowPosition();
        UpdatePlayPauseDisplay();
        TransitionToState(_viewModel.CurrentState, instant: true);
    }

    private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(UpdateWindowPosition);
    }

    public void UpdateWindowPosition()
    {
        double screenWidth = SystemParameters.PrimaryScreenWidth;

        // Base top offset = 38 DIPs (~1 cm) + user delta
        double top = WindowGeometryService.CalculateTopPosition(_viewModel.Settings.TopOffsetDelta);
        double left = WindowGeometryService.CalculateLeftPosition(screenWidth, Width, _viewModel.Settings.HorizontalOffset);

        Top = top;
        Left = left;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(_viewModel.CurrentState))
        {
            TransitionToState(_viewModel.CurrentState, instant: false);
        }
        else if (e.PropertyName == nameof(_viewModel.IsPlaying))
        {
            UpdatePlayPauseDisplay();
        }
        else if (e.PropertyName == nameof(_viewModel.IsHiddenByFullScreen))
        {
            UpdateFullScreenVisibility();
        }
        else if (e.PropertyName == nameof(_viewModel.IsShowingContextualNotification))
        {
            TransitionToState(_viewModel.CurrentState, instant: false);
        }
        else if (e.PropertyName == nameof(_viewModel.Settings))
        {
            UpdateWindowPosition();
            if (_viewModel.CurrentState == IslandVisualState.Expanded)
            {
                PillBorder.Width = _viewModel.Settings.ExpandedWidth;
                PillBorder.Height = _viewModel.Settings.ExpandedHeight;
            }
        }
    }

    private void UpdatePlayPauseDisplay()
    {
        PlayPauseIcon.Text = _viewModel.IsPlaying ? "⏸" : "▶";
    }

    private void UpdateFullScreenVisibility()
    {
        if (_viewModel.IsHiddenByFullScreen)
        {
            // Smooth quick fade out when entering full screen
            var fadeOut = new DoubleAnimation(RootCanvas.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(100)));
            RootCanvas.BeginAnimation(OpacityProperty, fadeOut);
            RootCanvas.IsHitTestVisible = false;
        }
        else
        {
            // Instant zero-latency restore when exiting full screen!
            RootCanvas.BeginAnimation(OpacityProperty, null);
            RootCanvas.Opacity = 1.0;
            RootCanvas.IsHitTestVisible = true;
        }
    }

    private void TransitionToState(IslandVisualState newState, bool instant)
    {
        _currentVisualState = newState;

        double targetWidth;
        double targetHeight;
        CornerRadius targetRadius;

        switch (newState)
        {
            case IslandVisualState.IdleDot:
                targetWidth = 32.0;
                targetHeight = 22.0;
                targetRadius = new CornerRadius(11.0);
                break;

            case IslandVisualState.IdleClock:
                targetWidth = 96.0;
                targetHeight = 26.0;
                targetRadius = new CornerRadius(13.0);
                break;

            case IslandVisualState.AudioPlaying:
                targetWidth = 140.0;
                targetHeight = 36.0;
                targetRadius = new CornerRadius(18.0);
                break;

            case IslandVisualState.Expanded:
            default:
                targetWidth = _viewModel.Settings.ExpandedWidth;
                targetHeight = _viewModel.Settings.ExpandedHeight;
                targetRadius = new CornerRadius(34.0);
                break;
        }

        if (_viewModel.IsShowingContextualNotification)
        {
            targetWidth = 195.0;
            targetHeight = 36.0;
            targetRadius = new CornerRadius(18.0);
        }

        if (instant)
        {
            PillBorder.Width = targetWidth;
            PillBorder.Height = targetHeight;
            PillBorder.CornerRadius = targetRadius;

            DotGrid.Visibility = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleDot ? Visibility.Visible : Visibility.Collapsed;
            DotGrid.Opacity = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleDot ? 1.0 : 0.0;

            ClockGrid.Visibility = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleClock ? Visibility.Visible : Visibility.Collapsed;
            ClockGrid.Opacity = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleClock ? 1.0 : 0.0;

            AudioNotchGrid.Visibility = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.AudioPlaying ? Visibility.Visible : Visibility.Collapsed;
            AudioNotchGrid.Opacity = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.AudioPlaying ? 1.0 : 0.0;

            ExpandedGrid.Visibility = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.Expanded ? Visibility.Visible : Visibility.Collapsed;
            ExpandedGrid.Opacity = !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.Expanded ? 1.0 : 0.0;

            ContextualNotificationGrid.Visibility = _viewModel.IsShowingContextualNotification ? Visibility.Visible : Visibility.Collapsed;
            ContextualNotificationGrid.Opacity = _viewModel.IsShowingContextualNotification ? 1.0 : 0.0;
            return;
        }

        var duration = new Duration(TimeSpan.FromMilliseconds(220));
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };

        var widthAnim = new DoubleAnimation(PillBorder.ActualWidth, targetWidth, duration) { EasingFunction = easing };
        var heightAnim = new DoubleAnimation(PillBorder.ActualHeight, targetHeight, duration) { EasingFunction = easing };

        PillBorder.CornerRadius = targetRadius;
        PillBorder.BeginAnimation(WidthProperty, widthAnim);
        PillBorder.BeginAnimation(HeightProperty, heightAnim);

        AnimateLayer(DotGrid, !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleDot);
        AnimateLayer(ClockGrid, !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.IdleClock);
        AnimateLayer(AudioNotchGrid, !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.AudioPlaying);
        AnimateLayer(ExpandedGrid, !_viewModel.IsShowingContextualNotification && newState == IslandVisualState.Expanded);
        AnimateLayer(ContextualNotificationGrid, _viewModel.IsShowingContextualNotification);
    }

    private static void AnimateLayer(FrameworkElement element, bool show)
    {
        if (show)
        {
            element.Visibility = Visibility.Visible;
            var fadeIn = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160)));
            element.BeginAnimation(OpacityProperty, fadeIn);
        }
        else
        {
            var fadeOut = new DoubleAnimation(element.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(120)));
            fadeOut.Completed += (s, e) =>
            {
                if (element.Opacity <= 0.05)
                {
                    element.Visibility = Visibility.Collapsed;
                }
            };
            element.BeginAnimation(OpacityProperty, fadeOut);
        }
    }

    private void PillBorder_MouseEnter(object sender, MouseEventArgs e)
    {
        _viewModel.OnMouseEnter();
    }

    private void PillBorder_MouseLeave(object sender, MouseEventArgs e)
    {
        _viewModel.OnMouseLeave();
    }

    private void ClickTimer_Tick(object? sender, EventArgs e)
    {
        _clickTimer.Stop();
        int count = _clickCount;
        _clickCount = 0;

        if (count == 1)
        {
            // Single-click on notch: Opens expanded music/control panel
            _viewModel.HandleNotchSingleClick();
        }
        else if (count >= 2)
        {
            // Double-click on notch: Locks the compact notch in place
            _viewModel.HandleNotchDoubleClick();
        }
    }

    private void PillBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.IsShowingContextualNotification)
        {
            _viewModel.DismissContextualNotification();
            return;
        }

        var state = _viewModel.CurrentState;
        if (state == IslandVisualState.IdleDot || state == IslandVisualState.IdleClock)
        {
            _clickTimer.Stop();
            _clickCount = 0;
            // Single-click on dot: Opens compact notch immediately
            _viewModel.HandleDotClick();
        }
        else if (state == IslandVisualState.Expanded)
        {
            _clickTimer.Stop();
            _clickCount = 0;
            // Clicking notch / pill border collapses back to notch
            _viewModel.CollapseToNotch();
        }
        else if (state == IslandVisualState.AudioPlaying)
        {
            _clickCount++;
            if (_clickCount >= 3)
            {
                _clickTimer.Stop();
                _clickCount = 0;
                // Triple-click on notch: Switches to dot mode inside apps, blocked on desktop with audio
                _viewModel.HandleNotchTripleClick();
            }
            else
            {
                _clickTimer.Stop();
                _clickTimer.Start();
            }
        }
    }

    private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.TogglePlayPauseAsync();
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SkipNextAsync();
    }

    private async void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SkipPreviousAsync();
    }

    private void SeekSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.IsUserDraggingSeek = true;
    }

    private async void SeekSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.IsUserDraggingSeek = false;
        if (sender is Slider slider)
        {
            await _viewModel.SeekToPercentAsync(slider.Value);
        }
    }

    private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
    }

    private void VolDownButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.DecreaseAppVolume();
    }

    private void VolUpButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.IncreaseAppVolume();
    }

    private void MicMuteButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ToggleMicrophoneMute();
    }

    private void ClipboardDrawerButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ToggleClipboardFlyout();
    }

    private void ClearClipboard_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearClipboard();
    }

    private void ClipboardItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string item)
        {
            _viewModel.CopyClipboardItem(item);
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.TogglePin();
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ShowSettings();
    }

    private void ShowSettings()
    {
        if (_settingsDialog != null && _settingsDialog.IsLoaded)
        {
            _settingsDialog.Activate();
            return;
        }

        _settingsDialog = new SettingsWindow();
        _settingsDialog.Owner = this;
        _settingsDialog.Show();
    }

    private void ViewModel_RequestEnsureTopmost()
    {
        Dispatcher.InvokeAsync(() =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.BringToTop(hwnd);
            }
        });
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    protected override void OnClosed(EventArgs e)
    {
        if (_hwnd != IntPtr.Zero)
        {
            RemoveClipboardFormatListener(_hwnd);
        }
        _hotkeyService.Dispose();
        _trayService.Dispose();
        SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
        _viewModel.RequestEnsureTopmost -= ViewModel_RequestEnsureTopmost;
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
