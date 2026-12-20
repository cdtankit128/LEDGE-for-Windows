# Ledge — Dynamic Desktop Overlay

A personal, native Windows desktop utility application built in C# (.NET 8 WPF) that floats as an ambient glassmorphic patch at the top of your screen, reacting dynamically to your music, displaying live time and date, and offering seamless Windows media transport controls.

---

## Key Features

1. **Floating Glassmorphic Ledge**:
   - Floats **~1 cm (38 DIP)** below the top edge of your primary monitor.
   - Symmetrically centered horizontally with multi-monitor and Per-Monitor V2 DPI awareness.
   - Glassmorphic aesthetic combining Windows DWM Acrylic/Blur-behind composition, dark tint, and specular rim highlights.
   - Extended window styles: Non-intrusive (excluded from Alt+Tab, won't steal window focus when clicked, click-through canvas).

2. **Smooth Morphing & Expansion**:
   - **Collapsed State (240x44 DIP)**: Shows compact time, date, and mini audio vibration indicators.
   - **Expanded State (480x150 DIP)**: Unfolds with full date/time, 16-band audio visualizer, album art, track title/artist, and media playback controls.
   - **Interaction**:
     - Hover with **150ms debounce** to avoid accidental cursor swipes.
     - **Instant 0ms expand on click**.
     - **350ms collapse hysteresis** so moving the mouse slightly off doesn't abruptly close it.
     - **Pin lock** button to keep it expanded whenever desired.

3. **Music-Calibrated Audio Vibrations**:
   - Low-latency **WASAPI Loopback capture** samples live Windows audio output in real-time.
   - 1024-point Hann-window FFT extracts 16 frequency bands with attack/decay ballistics.
   - **Ambient Bass Vibration Glow**: Modulates the widget's drop shadow blur and opacity dynamically to the bass beat.
   - **16-Bar Visualizer**: Renders smooth, responsive audio spectrum bars.

4. **Windows System Media Transport Controls (SMTC)**:
   - Synchronizes automatically with whatever media player you use (Spotify, YouTube/browsers, VLC, Windows Media Player).
   - Shows live Track Title, Artist, and Album Artwork.
   - Responsive Play / Pause, Previous, and Next buttons.

5. **100% Customizable & Automatic Windows Startup**:
   - Built-in Settings window (accessible via the ⚙ button or tray) allowing live fine-tuning of:
     - Top offset delta (fine-tune the ~1 cm distance).
     - Horizontal offset.
     - Collapsed & Expanded widths/heights.
     - Audio sensitivity.
     - Acrylic blur toggle.
     - **Run automatically on Windows Startup** (configures the Windows user registry Run key).
   - Atomic JSON persistence in `%APPDATA%\ledge\settings.json` with corrupt-file auto-recovery.

---

## Directory Structure

```
ledge\
├── Ledge.sln                          # Master Visual Studio Solution
├── src/
│   ├── Ledge.Core/                    # Pure domain logic, contracts & services
│   │   ├── Abstractions/             # ISettingsService, IMediaService, IAudioReactiveService, etc.
│   │   ├── Models/                   # AppSettings, MediaTrackInfo, AudioVisualizationFrame
│   │   └── Services/                 # JsonSettingsService, WasapiAudioReactiveService,
│   │                                 # WinRtMediaService, WindowsStartupService, ClockService, etc.
│   └── Ledge.App/                     # Native Windows WPF application
│       ├── App.xaml / App.xaml.cs     # Single-instance mutex, DI lifecycle, background startup
│       ├── Interop/                   # Native DWM acrylic, window styles (WS_EX_TOOLWINDOW)
│       ├── Controls/                  # 16-bar hardware-rendered AudioSpectrumControl
│       ├── ViewModels/                # MainViewModel, SettingsViewModel
│       └── Views/                     # MainWindow (glass patch), SettingsWindow
└── tests/
    ├── Ledge.Tests/                   # 108 comprehensive unit & integration tests
    └── Ledge.E2ETests/                # 84 certified E2E tests across Tiers 1–4
```

---

## How to Run

### Option 1: Direct Executable (Recommended)
You can launch the compiled Release build directly from:
```cmd
.\src\Ledge.App\bin\Release\net8.0-windows10.0.19041.0\Ledge.exe
```

### Option 2: Command Line
From the project directory:
```powershell
dotnet run --project src\Ledge.App -c Release
```

### Running Tests
To run the automated test suite (192 total tests):
```powershell
dotnet test
```
