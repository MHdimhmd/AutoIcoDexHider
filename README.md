# EyeRest

A tiny Windows tray app that fades your desktop icons away when you stop using the computer and brings them back the moment you return, with a translucent “Liquid Glass” control panel.

![EyeRest main screen, settings and dropdowns](docs/screens.png)

*Rendered preview. Fonts look slightly different on Windows.*

## Features

- **Idle hiding** with a delay from 1 second to 10 minutes
- **Smooth fade** in and out (150–1000 ms, ease in/out) that reverses if you move during it
- **Mouse Dead Zone** (Off, 2–50 px) to ignore jitter from a worn or faulty mouse
- **Taskbar control** through the Windows auto-hide setting, manually or together with the icons
- **Start with Windows**, pause from the tray, and settings that persist
- A single small executable with no third-party dependencies

## Requirements

- Windows 8 or later
- .NET Framework 4.x

## Build

Run `build.bat`. It uses the C# compiler that ships with .NET Framework, so Visual Studio is not needed. The script closes a running EyeRest, builds `EyeRest.exe` and starts it.

## Usage

Click the tray icon to open the panel. Drag the slider to set the idle delay, and click the gear for settings.

| Setting | What it does |
|---|---|
| On | Enables or pauses hiding |
| Startup | Starts EyeRest with Windows |
| Taskbar | Off turns on taskbar auto-hide |
| With icons | Auto-hides the taskbar while the icons are hidden |
| Zone | Mouse movement to ignore |
| Fade | Animation duration |

## Privacy and system changes

- No network access.
- When Dead Zone is on, EyeRest installs low-level mouse and keyboard hooks to detect activity. It does not record or store what you type.
- Settings are stored in `HKCU\Software\EyeRest`. Startup uses the current user’s `Run` key.
- Taskbar auto-hide is restored on exit. If you already use auto-hide, EyeRest leaves it alone.

## Known limitations

- With Dead Zone on, input inside windows running as administrator is not detected.
- Icon fading depends on how Windows draws the desktop and may behave differently between versions.
