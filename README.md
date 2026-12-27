# MonitorStick

No DDC/CI? **MonitorStick** is a native Windows desktop app (**C# + WPF, .NET 8**) for controlling brightness and warm night filter on multiple monitors directly through GPU gamma ramps (`SetDeviceGammaRamp` in `gdi32.dll`) — no DDC/CI or WMI required, so it works even over HDMI→VGA adapters.

## Features

- **System tray popup & context menu** right next to the clock.
- **Always-on-top floating widget** — toggle with the *Pin* button, drag anywhere, remembers its position on the nearest monitor.
- **Interactive sun-arc slider** — drag the sun from east to west to smoothly adjust brightness, warmth, and the tropical sky gradient (day → sunset → night).
- **Per-monitor control + *Lock together* sync** — newly connected monitors automatically align when sync is enabled.
- **3 quick presets:**
  - **Day:** `100 %` brightness / `0 %` warmth
  - **Evening:** `75 %` brightness / `40 %` warmth
  - **Night:** `60 %` brightness / `40 %` warmth
- **Automatic EN / CZ localization** — detects Windows UI language on first run (English by default, Czech on Czech Windows) with live switching in the tray menu (**Language → English / Čeština**), no restart required.
- **Reliable reapply after startup, wake & unlock** — listens to `PowerModeChanged` (`Resume`), `SessionSwitch` (`SessionUnlock`, `ConsoleConnect`, `RemoteConnect`), and `DisplaySettingsChanged`, with delayed reapply (`1.2 s` and `3.5 s`) so GPU drivers / Windows ICM don't overwrite your gamma ramp.
- **Persistent settings & safe restore** — debounced atomic saves to `%AppData%\MonitorStick\settings.json` and safe ramp restoration on clean exit.
- **Optional autostart with Windows** via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Brightness Range (`50–100 %`)

By default, Windows restricts `SetDeviceGammaRamp` to a minimum channel scale of `50 %` (`32768 / 65535`). MonitorStick respects this limit out of the box without modifying system `HKLM` registry keys.

*(Unlocking `15–50 %` via `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange=256` is noted in [SPEC.md](SPEC.md) as a deferred option.)*

## Architecture

```text
MonitorStick.sln
SPEC.md                         → V1 / V1.1 specification (Czech)
tasks/                          → Implementation plan and task checklist
src/MonitorStick/
  Core/                         → Pure domain logic (gamma ramp, presets, sync, localization)
  Interop/                      → Win32 P/Invoke wrappers (gdi32.dll, user32.dll)
  Services/                     → Display control, settings.json store, autostart
  UI/                           → System tray icon, ViewModel, WPF sun-arc panel
tests/MonitorStick.Tests/       → Unit tests (xUnit)
tools/GammaSpike/               → One-off hardware probe for SetDeviceGammaRamp & Fn keys
```

## Requirements & Build

- Windows 10 / 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
# Build (Release)
dotnet build MonitorStick.sln -c Release

# Run unit tests
dotnet test MonitorStick.sln -c Release --no-build

# Run the app
dotnet run --project src/MonitorStick/MonitorStick.csproj
```

After building, the executable is located at `src/MonitorStick/bin/Release/net8.0-windows/MonitorStick.exe`.

## License

Released under the [MIT License](LICENSE).
