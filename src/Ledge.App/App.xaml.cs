namespace Ledge.App;

using System;
using System.IO;
using System.Threading;
using System.Windows;
using Ledge.App.ViewModels;
using Ledge.App.Views;
using Ledge.Core.Abstractions;
using Ledge.Core.Services;

public partial class App : Application
{
    private const string MutexName = "Ledge-Desktop-SingleInstance-Mutex";
    private static Mutex? _instanceMutex;
    private static bool _hasMutex;

    private ISettingsService? _settingsService;
    private IStartupService? _startupService;
    private IClockService? _clockService;
    private IMediaService? _mediaService;
    private IAudioReactiveService? _audioService;
    private FullScreenDetector? _fullScreenDetector;
    private TaskbarGlassService? _taskbarGlassService;

    public static MainViewModel? MainViewModel { get; private set; }
    public static SettingsViewModel? SettingsViewModel { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log");
        DispatcherUnhandledException += (s, args) =>
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] Dispatcher Unhandled Exception: {args.Exception}\n");
        };
        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] AppDomain Unhandled Exception: {args.ExceptionObject}\n");
        };
        SessionEnding += (s, args) =>
        {
            try
            {
                _settingsService?.SaveAsync().GetAwaiter().GetResult();
            }
            catch
            {
            }
        };

        try
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] Starting up...\n");

            // Enforce single running instance cleanly with AbandonedMutex resilience
            _instanceMutex = new Mutex(false, MutexName);
            try
            {
                _hasMutex = _instanceMutex.WaitOne(TimeSpan.Zero, false);
            }
            catch (AbandonedMutexException)
            {
                _hasMutex = true;
            }

            File.AppendAllText(logPath, $"[{DateTime.Now}] HasMutex: {_hasMutex}\n");
            if (!_hasMutex)
            {
                File.AppendAllText(logPath, $"[{DateTime.Now}] Exiting: mutex already held.\n");
                Shutdown();
                return;
            }

            base.OnStartup(e);

            // 1. Settings
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string settingsPath = Path.Combine(appData, "ledge", "settings.json");
            _settingsService = new JsonSettingsService(settingsPath);
            File.AppendAllText(logPath, $"[{DateTime.Now}] Settings loaded.\n");

            // 2. Windows Startup
            _startupService = new WindowsStartupService();
            if (_startupService.CanConfigure && !_startupService.IsStartupEnabled())
            {
                _startupService.SetStartupEnabled(true, "--startup");
            }
            bool isStartupLaunch = WindowsStartupService.IsStartupLaunch(e.Args);
            File.AppendAllText(logPath, $"[{DateTime.Now}] Windows Startup initialized (isStartupLaunch={isStartupLaunch}).\n");

            // 3. Live Clock
            _clockService = new ClockService();

            // 4. Windows Media Transport (SMTC)
            _mediaService = new WinRtMediaService();

            // 5. WASAPI Audio Loopback
            _audioService = new WasapiAudioReactiveService();
            _audioService.Start();
            File.AppendAllText(logPath, $"[{DateTime.Now}] Audio & Media started.\n");

            // 6. Fullscreen & Taskbar Services
            _fullScreenDetector = new FullScreenDetector();
            _taskbarGlassService = new TaskbarGlassService();
            File.AppendAllText(logPath, $"[{DateTime.Now}] Fullscreen & Services initialized.\n");

            // 7. ViewModels
            MainViewModel = new MainViewModel(_clockService, _mediaService, _audioService, _settingsService, _startupService, _fullScreenDetector);
            SettingsViewModel = new SettingsViewModel(_settingsService, _startupService, _taskbarGlassService);
            File.AppendAllText(logPath, $"[{DateTime.Now}] ViewModels created.\n");

            // 8. Show MainWindow
            try
            {
                File.AppendAllText(logPath, $"[{DateTime.Now}] Creating MainWindow...\n");
                var mainWindow = new MainWindow(MainViewModel);
                MainWindow = mainWindow;
                mainWindow.Show();
                File.AppendAllText(logPath, $"[{DateTime.Now}] MainWindow shown successfully.\n");
            }
            catch (Exception windowEx)
            {
                File.AppendAllText(logPath, $"[{DateTime.Now}] MainWindow creation error: {windowEx}\n");
                throw;
            }
        }
        catch (Exception ex)
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] CRASH: {ex}\n");
            MessageBox.Show($"Failed to initialize Ledge: {ex.Message}", "Ledge Initialization Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log");
        File.AppendAllText(logPath, $"[{DateTime.Now}] OnExit called! ExitCode: {e.ApplicationExitCode}, Stack:\n{Environment.StackTrace}\n");

        try
        {
            _taskbarGlassService?.Dispose();
            _fullScreenDetector?.Dispose();
            _audioService?.Dispose();
            _mediaService?.Dispose();
            _clockService?.Dispose();
            _settingsService?.SaveAsync().GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore during termination
        }

        if (_hasMutex && _instanceMutex != null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released
            }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        base.OnExit(e);
    }
}
