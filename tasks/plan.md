# Implementační plán: MonitorStick — V1

> Navazuje na schválenou specifikaci [SPEC.md](../SPEC.md). Rozpis konkrétních úkolů je v [todo.md](todo.md).

## 1. Architektura a komponenty (se závislostmi)

| Komponenta | Odpovědnost | Závislosti |
|---|---|---|
| `tools/GammaSpike/` | Jednorázový konzolový nástroj pro hardwarový test `SetDeviceGammaRamp` na `\\.\DISPLAY1` a `\\.\DISPLAY4` a ověření propouštění kláves `Fn+jas`. | Win32 `gdi32.dll` / `user32.dll` |
| `src/MonitorStick/Core/` | Čistá doménová logika: `MonitorAdjustment`, `GammaRampCalculator` (256prvková R/G/B rampa, clamping `15–100 %`, teplý filtr `0–100 %`), `Preset` (Den/Večer/Noc), `MonitorStateController` (nezávislé řízení + sync „Zamknout k sobě“). | Žádné (bez Win32 a WPF) |
| `src/MonitorStick/Interop/` | Tenké Win32 P/Invoke wrappery (`Gdi32`, `User32`) pro práci s DC, gamma rampou, výčtem monitorů a klávesami. | Win32 API |
| `src/MonitorStick/Services/` | `MonitorDisplayService` (výčet monitorů, uložení původních ramp, aplikace a bezpečný `RestoreAll()`), `SettingsStore` (`%AppData%\MonitorStick\settings.json`), `AutostartService` (`HKCU\...\Run`), volitelně `BrightnessHotkeyService` (podle výsledku Milníku 0). | `Core/`, `Interop/` |
| `src/MonitorStick/UI/` | `App` (System Tray `NotifyIcon`, kontextové menu, lifecycle a reset při ukončení/pádu) a `ControlPanelWindow` (vyskakovací panel u hodin + přepínač na Always-on-top plovoucí widget). | `Core/`, `Services/` |
| `tests/MonitorStick.Tests/` | Automatické `xUnit` testy pro `Core/` a `SettingsStore`. | `Core/`, `Services/` (`SettingsStore`) |

```text
Core/  ◄── Services/ ◄── UI/
  ▲           ▲
  │           │
Tests/     Interop/
```

## 2. Pořadí implementace (4 milníky)

1. **Milník 0 — Hardwarový Spike (`tools/GammaSpike`)** *(sekvenční brána)*
   - Založit `MonitorStick.sln` a jednorázový konzolový nástroj `tools/GammaSpike`.
   - Ověřit, že `SetDeviceGammaRamp` vrací úspěch a viditelně mění jas i teplotu barev na `\\.\DISPLAY1` i `\\.\DISPLAY4`.
   - Ověřit, zda Windows propouští klávesové zkratky jasu (`Fn+jas`) mimo BIOS/EC.
2. **Milník 1 — Čisté jádro (`Core/`) + xUnit testy (TDD)**
   - Založit projekty `src/MonitorStick` (WPF, `net8.0-windows`) a `tests/MonitorStick.Tests` (xUnit).
   - Navrhnout a otestovat `MonitorAdjustment`, `GammaRampCalculator`, `Preset` a `MonitorStateController`.
3. **Milník 2 — Win32 Interop & Služby (`Interop/`, `Services/`)**
   - Implementovat tenké P/Invoke wrappery (`Gdi32`, `User32`) a `MonitorDisplayService` s uložením původních ramp a metodou `RestoreAll()`.
   - Implementovat `SettingsStore` (včetně unit testů serializace a fallbacku) a `AutostartService`.
   - Podle výsledku Milníku 0 případně navázat nebo odložit `BrightnessHotkeyService`.
4. **Milník 3 — WPF UI (`UI/`) a finální ověření**
   - Implementovat `App` se System Tray ikonou (`NotifyIcon`), kontextovým menu a bezpečným resetem při `Exit`, `SessionEnding` a `UnhandledException`.
   - Implementovat `ControlPanelWindow` (posuvníky jasu a teplého filtru pro oba monitory, sync, 3 presety, autostart, přepínač Always-on-top widgetu) a reakci na `SystemEvents.DisplaySettingsChanged`.
   - Spustit Release build, všechny testy a projít manuální checklist ze `SPEC.md`.

## 3. Rizika a mitigace

| Riziko | Dopad | Mitigace |
|---|---|---|
| Ovladač grafiky, Windows Noční osvětlení nebo ACM ignoruje či přepisuje `SetDeviceGammaRamp`. | Stmívání nebude fungovat na jednom nebo obou monitorech. | Ověřit hned v **Milníku 0** před psaním WPF aplikace a služeb. |
| Pád nebo násilné ukončení aplikace zanechá monitor tmavý. | Špatná čitelnost obrazovky po zavření programu. | Spodní bezpečnostní limit `15 %` přímo v jádru (`GammaRampCalculator`) + `RestoreAll()` v `Exit`, `SessionEnding` a `UnhandledException`. |
| Klávesy `Fn+jas` zachytává BIOS/EC a nedorazí do Windows. | Nepůjde napojit nativní klávesy notebooku. | Otestovat v **Milníku 0**; při blokaci se zeptáme uživatele, zda chce vlastní globální zkratky (fallback) nebo jen ovládání myší. |
| Odpojení nebo připojení externího monitoru za běhu. | Neplatný seznam monitorů nebo chybějící reset nově připojeného displeje. | Reagovat na událost `SystemEvents.DisplaySettingsChanged` a bezpečně obnovit seznam monitorů i gamma rampy. |

## 4. Paralelní vs. sekvenční práce

- **Milník 0** je povinně první a sekvenční brána — bez potvrzené funkčnosti gamma rampy nemá smysl stavět zbytek aplikace.
- Po Milníku 0 by bylo technicky možné psát `Core/` a `SettingsStore`/`AutostartService` paralelně, ale kvůli přehlednosti a postupnému učení půjdeme **sekvenčně úkol po úkolu**.
- **`UI/`** (Milník 3) vyžaduje hotové `Core/` i `Services/`.

## 5. Ověřovací checkpointy

- **Checkpoint 0 (po Milníku 0):** Živý test `tools/GammaSpike` potvrdí funkčnost `SetDeviceGammaRamp` na `\\.\DISPLAY1` i `\\.\DISPLAY4` a zaznamená chování kláves `Fn+jas`.
- **Checkpoint 1 (po Milníku 1):** `dotnet test MonitorStick.sln` projde pro všechny testy v `Core/`.
- **Checkpoint 2 (po Milníku 2):** `dotnet build MonitorStick.sln` a `dotnet test MonitorStick.sln` projdou včetně testů `SettingsStore`; ruční ověření reálného zápisu a resetu gamma rampy.
- **Checkpoint 3 (po Milníku 3):** `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb; manuálně ověřena všechna Success Criteria ze `SPEC.md`.
