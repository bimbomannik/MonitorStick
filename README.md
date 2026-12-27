# MonitorStick

Nativní Windows aplikace v **C# + WPF (.NET 8)** pro ovládání jasu a teplého nočního filtru více monitorů přímo přes gamma rampu grafické karty (`SetDeviceGammaRamp` v `gdi32.dll`) — bez potřeby DDC/CI nebo WMI (funguje i přes převodníky HDMI→VGA).

## Funkce

- **Ikona v System Tray** u hodin s rychlým vyskakovacím panelem a kontextovým menu.
- **Plovoucí widget Always-on-top** — přepnutí tlačítkem *Připnout*, přetahovatelný, pamatuje si svou pozici.
- **Tropický posuvník slunce** — tažením slunce z východu na západ plynule mění jas, teplý filtr i barvu oblohy (den → západ → noc).
- **Nezávislé ovládání monitorů + „Zamknout k sobě“** (sync režim, který se automaticky srovná i při připojení dalšího monitoru).
- **3 rychlé presety:**
  - **Den:** `100 %` jas / `0 %` filtr
  - **Večer:** `75 %` jas / `40 %` filtr
  - **Noc:** `60 %` jas / `40 %` filtr
- **Spolehlivé obnovení po startu, probuzení ze spánku (`Resume`) i odemčení obrazovky (`SessionUnlock`)** — včetně opožděné reaplikace (`1,2 s` a `3,5 s`), aby nastavení nepřepsal ovladač grafiky.
- **Ukládání nastavení** do `%AppData%\MonitorStick\settings.json` (debouncovaný atomický zápis) a bezpečný reset monitorů při úplném ukončení aplikace.
- **Volitelný autostart s Windows** přes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Limit rozsahu jasu (`50–100 %`)

Ve výchozím nastavení Windows omezuje `SetDeviceGammaRamp` minimální hodnotu kanálu na `50 %` (`32768 / 65535`). Aplikace tento limit respektuje i bez úprav systémového registru `HKLM`.

*(Odemčení nižšího rozsahu `15–50 %` přes `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange=256` je popsáno ve [SPEC.md](SPEC.md) jako budoucí rozšíření.)*

## Architektura projektu

```text
MonitorStick.sln
SPEC.md                         → Specifikace V1
tasks/                          → Implementační plán a seznam úkolů
src/MonitorStick/
  Core/                         → Čistá doménová logika (gamma rampa, presety, sync)
  Interop/                      → Win32 P/Invoke wrappery (gdi32.dll, user32.dll)
  Services/                     → Správa monitorů, settings.json, autostart
  UI/                           → Tray ikona, ViewModel, WPF panel se slunečním obloukem
tests/MonitorStick.Tests/       → Jednotkové testy (xUnit)
tools/GammaSpike/               → Jednorázový ověřovací nástroj pro hardware test
```

## Požadavky a spuštění

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
# Sestavení (Release)
dotnet build MonitorStick.sln -c Release

# Spuštění unit testů
dotnet test MonitorStick.sln -c Release --no-build

# Spuštění aplikace
dotnet run --project src/MonitorStick/MonitorStick.csproj
```

Hotový spustitelný soubor po sestavení najdete v `src/MonitorStick/bin/Release/net8.0-windows/MonitorStick.exe`.
