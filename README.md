# MonitorStick

**Dim any Windows monitor without DDC/CI. Go darker than Windows allows, with a real blue-light filter.**

[![Download Latest](https://img.shields.io/badge/Download-Latest%20Release%20(.exe)-F5B958?style=for-the-badge)](https://github.com/bimbomannik/MonitorStick/releases/latest)
![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-33251E?style=for-the-badge)
![Portable](https://img.shields.io/badge/Portable-No%20.NET%20Required-33251E?style=for-the-badge)
![License: MIT](https://img.shields.io/badge/License-MIT-33251E?style=for-the-badge)

![MonitorStick demo](docs/media/hero-demo.gif)

| What you get | How it works |
|---|---|
| **Works without DDC/CI or WMI** | Dims HDMI-to-VGA monitors, docks, laptops, and older panels via GPU gamma ramps (`SetDeviceGammaRamp`). Also lets PWM-sensitive users keep hardware backlight at 100% flicker-free and dim through the GPU. |
| **Deep night dimming (`15–100%`)** | One-click unlock for Windows' built-in 50% gamma floor (`GdiIcmGammaRange=256`). Runs as a normal non-admin app and reverts to `50–100%` anytime. |
| **Separate blue-light filter (`0–100%`)** | Independent warmth slider (separate from brightness) that shifts to a warm amber tint and cuts blue light by up to 72% with zero transparent overlay windows. |

## Why MonitorStick?

| | DDC/CI dimmers | Screen overlay apps | **MonitorStick** |
|---|---|---|---|
| Works without DDC/CI (HDMI→VGA, docks, old panels) | No | Yes | **Yes** |
| Goes below Windows' 50% gamma limit | Depends on monitor | Washed-out gray | **Yes (`15–100%`)** |
| Zero transparent overlay windows | Yes | No | **Yes** |
| Independent blue-light filter slider | Rarely | Sometimes | **Yes (`0–100%`)** |

## Quick Start

1. Download `MonitorStick-vX.Y.Z-win-x64.zip` from [GitHub Releases](https://github.com/bimbomannik/MonitorStick/releases/latest).
2. Extract `MonitorStick.exe` to a permanent folder (for example `%LocalAppData%\Programs\MonitorStick` if you plan to use Autostart).
3. Run `MonitorStick.exe`. It sits cleanly in the system tray next to the clock.

<details>
<summary>Windows SmartScreen &amp; SHA256 verification</summary>

Because the binary is not signed with a paid code-signing certificate, Windows may show a SmartScreen prompt on first launch. Click **More info → Run anyway** if you trust the release. Every release is built directly by GitHub Actions from this public repo, and you can verify the binary against `SHA256SUMS.txt`:

```powershell
Get-FileHash .\MonitorStick.exe -Algorithm SHA256
```

You can also compile it yourself using [Build from Source](#build-from-source).

</details>

**Uninstall:** Turn off Autostart (if enabled), optionally switch *Deep dimming* off to restore Windows' default `50–100%` limit, quit from the tray menu, and delete `MonitorStick.exe` (plus `%AppData%\MonitorStick` if you want to remove saved settings).

## How Deep Dimming (`15–100%`) Works

Out of the box, Windows caps `SetDeviceGammaRamp` at `50%` per channel (`32768 / 65535`). MonitorStick respects that limit by default and touches no `HKLM` registry keys until you ask.

When you want darker night levels, flip **Deep dimming (15–100 %)** in the panel or tray menu:

1. MonitorStick launches a short one-time UAC helper (`MonitorStick.exe --unlock-gamma-range`) to set `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange = 256`. The main app never runs permanently as administrator.
2. Windows reads this key on boot, so the panel shows a **Restart Windows to apply** banner with a confirmed **Restart now** button.
3. After rebooting, the brightness sliders and sun-arc automatically expand to `15–100%`, and the blue-light filter reaches full strength (up to 72% blue reduction).
4. Want the Windows default back? Flip the toggle off. MonitorStick deletes the key via UAC and safely clamps brightness back to `50–100%`.

<!--
VISUAL SLOT 2 (Optional - Deep Dimming toggle):
Drop docs/media/deep-dimming-toggle.png (screenshot of the toggle + "Restart Windows to apply" banner) and uncomment:

![Deep dimming unlock toggle](docs/media/deep-dimming-toggle.png)
-->

## Features

- **System tray popup & pinned widget:** Click the tray icon for quick adjustments, or click *Pin* for an always-on-top floating widget that remembers its monitor and position.
- **Interactive sun-arc control:** Drag the sun from east to west to smoothly shift brightness, warmth, and the sky gradient. Automatically spans `15–100%` once unlocked.
- **Per-monitor sliders + *Sync monitors* toggle:** Control each screen individually or sync them together. Newly connected monitors align automatically when sync is on.
- **3 quick presets:** **Day** (`100%` brightness / `0%` warmth), **Evening** (`75%` / `40%`), **Night** (`60%` / `40%`).
- **Stays applied after wake and unlock:** Reapplies your settings automatically after sleep resume, session unlock, and display changes (with delayed retries at `1.2 s` and `3.5 s` so GPU drivers do not overwrite your gamma ramp).
- **Safe exit & atomic settings:** Saves settings to `%AppData%\MonitorStick\settings.json` and restores your original gamma ramps cleanly on quit.
- **Live EN / CZ localization:** Auto-detects Czech or defaults to English, with instant switching in the tray menu (**Language → English / Čeština**).
- **Optional Windows autostart:** Toggle in the footer (uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).

## Known Limitations

- **Windows 10 / 11 (x64) only:** Uses Win32 `gdi32.dll` and `user32.dll` APIs.
- **Default floor is `50%`:** Going down to `15%` and full blue-light attenuation requires one-time UAC approval and a Windows restart.
- **HDR, Night Light, and f.lux:** Active HDR, Windows Night Light, or other gamma tools may conflict with or overwrite GPU gamma ramps.

## Build from Source

Requires Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
# Build (Release)
dotnet build MonitorStick.sln -c Release

# Run unit tests
dotnet test MonitorStick.sln -c Release --no-build

# Run the app
dotnet run --project src/MonitorStick/MonitorStick.csproj
```

The built executable is at `src/MonitorStick/bin/Release/net8.0-windows/MonitorStick.exe`.

<details>
<summary>Project structure</summary>

```text
MonitorStick.sln
SPEC.md                            V1.2 specification (Czech)
SPEC-extended-brightness-range.md  Delta spec for 15–100% unlock (implemented)
tasks/                             Implementation plan and task checklist
src/MonitorStick/
  Core/                            Pure domain logic (gamma ramp, range state, presets, sync, localization)
  Interop/                         Win32 P/Invoke wrappers (gdi32.dll, user32.dll)
  Services/                        Display control, HKLM gamma range helper, settings store, autostart
  UI/                              System tray icon, ViewModel, WPF sun-arc panel
tests/MonitorStick.Tests/          Unit tests (xUnit)
tools/GammaSpike/                  One-off hardware probe for SetDeviceGammaRamp and Fn keys
```

</details>

## License

Released under the [MIT License](LICENSE).
