# Implementační plán: Custom Presets (`custom-presets`) — V1

> Navazuje na schválenou specifikaci [SPEC-custom-presets.md](../spec/SPEC-custom-presets.md) a mapu [capability-map.md](../spec/capability-map.md).

## 1. Komponenty a jejich závislosti

| Komponenta | Odpovědnost | Závislosti |
|---|---|---|
| `Core/Preset.cs` | Rozšíření `Preset` o `UseLocalizedDefaultName`, konstanty (`MaxPresets = 6`, `MaxNameLength = 20`) a `PresetCatalog` (normalizace názvu, clamping uložených hodnot `15–100 %`, sanitizace seznamu, tvorba/přejmenování/aktualizace). | `MonitorAdjustment`, `GammaRampCalculator` |
| `Core/AppStrings.cs` | EN / CZ texty pro přidání (`+`), inline editor, kontextové menu presetu, obnovu výchozích a tooltip; `GetPresetName` respektuje `UseLocalizedDefaultName`. | `Preset` |
| `Services/AppSettings.cs` & `Services/SettingsStore.cs` | Volitelné pole `List<Preset>? Presets` v `settings.json` se zpětnou kompatibilitou (`null` → výchozí 3, `[]` → prázdný seznam) a sanitizací při načtení i uložení. | `Core/Preset.cs` |
| `UI/ControlPanelViewModel.cs` | `ObservableCollection<PresetItemViewModel>`, stav inline editoru (`Add` / `Rename`), operace přidání z aktuálního stavu, přejmenování, aktualizace z aktuálního stavu, smazání, obnova výchozích, notifikace `onPresetsChanged`. | `Core/`, `Services/` |
| `UI/ControlPanelWindow.xaml(.cs)` | Mřížka presetů (max. 2×3) + tlačítko `+` / empty-state reset, pravoklikové `ContextMenu` na pilulce, kompaktní inline editor (`Enter` uloží, `Esc` zruší, fokus do `TextBox`). | `UI/ControlPanelViewModel.cs` |
| `UI/TrayIconHost.cs` | Dynamická metoda `UpdatePresets(IReadOnlyList<Preset>)` přestavující položky presetů v pravoklikovém menu Tray ikony. | `Core/` |
| `App.xaml.cs` | Načtení efektivních presetů ze `SettingsStore`, předání do ViewModelu a `TrayIconHost`, ukládání a synchronizace při `onPresetsChanged`. | `Core/`, `Services/`, `UI/` |

```text
Core/ (Preset, PresetCatalog, AppStrings)
  ▲
  ├── Services/ (AppSettings, SettingsStore)
  │       ▲
  └── UI/ (ControlPanelViewModel, ControlPanelWindow, TrayIconHost) ◄── App.xaml.cs
```

## 2. Pořadí implementace (3 vrstvy)

1. **Vrstva 1 — Čisté jádro (`Core/`) + unit testy (TDD)**
   - Rozšířit `Preset`, přidat `PresetCatalog`, upravit `AppStrings` (EN/CZ).
   - Pokrýt unit testy v `tests/MonitorStick.Tests/`.
2. **Vrstva 2 — Persistence (`Services/`) + unit testy**
   - Přidat `Presets` do `AppSettings` a sanitizaci + zpětnou kompatibilitu do `SettingsStore`.
   - Pokrýt unit testy v `SettingsStoreTests`.
3. **Vrstva 3 — UI & integrace (`UI/`, `App.xaml.cs`) + ověření**
   - Rozšířit `ControlPanelViewModel` (+ unit testy), `ControlPanelWindow.xaml(.cs)`, `TrayIconHost` a `App.xaml.cs`.
   - Ověřit přes `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln --verbosity normal`.

## 3. Rizika a mitigace

| Riziko | Dopad | Mitigace |
|---|---|---|
| Starý `settings.json` neobsahuje pole `Presets`. | Uživatel by po upgradu přišel o výchozí presety. | `AppSettings.Presets` je `null` při absenci v JSON → aplikace použije `BuiltInPresets.All`; explicitní `[]` respektuje smazání všech presetů. |
| Zamčení hlubokého stmívání zpět na `50–100 %` by zničilo noční preset s jasem `30 %`. | Ztráta uložené hodnoty presetu. | `PresetCatalog` ukládá hodnoty v rozsahu `15–100 %`, ale aplikace a vyhodnocení `IsActive` vždy prochází přes `GammaRampCalculator.Clamp(..., isExtendedRange)`. |
| Přejmenovaný výchozí preset (`Id = "day"`) by se po přepnutí EN/CZ vrátil na „Den/Day“. | Ztráta uživatelského názvu. | Příznak `UseLocalizedDefaultName` se při přejmenování nastaví na `false` a `AppStrings.GetPresetName` pak vrací uživatelský `DisplayName`. |
| Nechtěné zavření ne-připnutého popupu při zadávání názvu presetu. | Špatné UX při vytváření presetu. | Použít inline editor uvnitř `ControlPanelWindow` místo modálního okna. |

## 4. Ověřovací checkpointy

- **Checkpoint 1 (po Vrstvě 1):** `dotnet test MonitorStick.sln` projde pro všechny testy `PresetCatalog` a `LocalizationTests`.
- **Checkpoint 2 (po Vrstvě 2):** `dotnet test MonitorStick.sln` projde včetně `SettingsStoreTests` (legacy `null`, prázdné `[]`, sanitizace).
- **Checkpoint 3 (po Vrstvě 3):** `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb; manuální ověření v běžící WPF aplikaci.

---

# Implementační plán: Extended Brightness Range (`15–100 %`) — Delta

> Navazuje na schválenou delta specifikaci [SPEC-extended-brightness-range.md](../SPEC-extended-brightness-range.md).

## 1. Komponenty a jejich závislosti

| Komponenta | Odpovědnost | Závislosti |
|---|---|---|
| `Core/GammaRangeState.cs` | Enum `GammaRangeState` (`Locked`, `PendingRestart`, `Unlocked`) + mapování na `MinBrightnessPercent` (`50` / `15`) a `MinChannelScale` (`0.50` / `0.08`). | Žádné |
| `Core/GammaRampCalculator.cs` | Přetížené `Clamp(adjustment, bool extendedRange = false)` a `Calculate(raw, bool extendedRange = false)` se zachováním výchozího `50–100 %`. | `GammaRangeState` |
| `Core/MonitorStateController.cs` | Vlastnost `IsExtendedRangeEnabled` a metoda `SetExtendedRangeEnabled(bool)` — při přepnutí zpět na `false` okamžitě ořízne hodnoty pod `50 %` na `50 %`. | `GammaRampCalculator` |
| `Core/AppStrings.cs` | Lokalizace EN / CZ pro přepínač *Deep dimming (15–100 %)*, stav *Vyžaduje restart Windows*, tlačítko *Restartovat nyní*, potvrzovací dialog, Tray menu a chybové/info hlášky. | Žádné |
| `Services/AppSettings.cs` | Nové volitelné pole `PendingGammaUnlockBootUtc` (`DateTimeOffset?`) pro bezblikové rozlišení `PendingRestart` vs. `Unlocked` i po restartu aplikace. | `Core/` |
| `Services/GammaRangeService.cs` | Čtení `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange` (`RegistryView.Registry64`), stavový automat (`Locked`/`PendingRestart`/`Unlocked`), jednorázové spuštění elevovaného `MonitorStick.exe --unlock-gamma-range` / `--lock-gamma-range` přes UAC (`runas`), obsluha elevovaných CLI argumentů a spuštění restartu (`shutdown /r /t 0`). Oddělená rozhraní pro unit testy. | `Core/` |
| `Services/MonitorDisplayService.cs` | Předání příznaku `extendedRange` do `GammaRampCalculator.Calculate`. | `Core/`, `Interop/` |
| `UI/ControlPanelViewModel.cs` | Dynamické `MinBrightnessPercent` (`50` / `15`) na `MonitorItemViewModel`, stavové vlastnosti řádky hlubokého stmívání (`GammaRangeState`, `IsExtendedRangeToggleChecked`, `IsPendingRestart`, texty), přepočet `SunProgress` podle aktuálního rozsahu. | `Core/`, `Services/` |
| `UI/ControlPanelWindow.xaml(.cs)` | Bindování `Slider.Minimum` na `MinBrightnessPercent`, nenápadná řádka/přepínač *Deep dimming (15–100 %)* pod kartami monitorů a stavový proužek *„Vyžaduje restart Windows“* s tlačítkem *„Restartovat nyní“*. | `UI/ControlPanelViewModel.cs` |
| `UI/TrayIconHost.cs` | Synchronizovaná položka v kontextovém menu Tray ikony pro odemčení / vrácení rozsahu a indikaci stavu *Vyžaduje restart*. | `Core/` |
| `App.xaml.cs` | Zpracování `--unlock-gamma-range` / `--lock-gamma-range` hned v `OnStartup` **před** single-instance mutexem; propojení `GammaRangeService` s `SettingsStore`, `MonitorStateController`, `MonitorDisplayService`, `ControlPanelViewModel` a `TrayIconHost`; potvrzovací dialog před restartem PC; mapování `OnSunArcChanged` v aktivním rozsahu. | `Core/`, `Services/`, `UI/` |

```text
Core/ (GammaRangeState, Calculator, StateController, AppStrings)
  ▲
  ├── Services/ (AppSettings, GammaRangeService, MonitorDisplayService)
  │       ▲
  └── UI/ (ControlPanelViewModel, ControlPanelWindow, TrayIconHost) ◄── App.xaml.cs
```

## 2. Pořadí implementace (3 vrstvy)

1. **Vrstva 1 — Čisté jádro (`Core/`) + unit testy (TDD)**
   - Přidat `GammaRangeState`, rozšířit `GammaRampCalculator` a `MonitorStateController`, doplnit EN/CZ texty do `AppStrings`.
   - Pokrýt unit testy v `tests/MonitorStick.Tests/`.
2. **Vrstva 2 — Služby (`Services/`) + elevovaný helper + unit testy**
   - Rozšířit `AppSettings` o `PendingGammaUnlockBootUtc` a `MonitorDisplayService` o `extendedRange`.
   - Implementovat `GammaRangeService` (čtení bez admin práv, stavový automat s tolerancí ±120 s na `BootTimeUtc`, UAC launcher, statický handler CLI argumentů `--unlock-gamma-range` / `--lock-gamma-range`, helper pro restart OS).
   - Pokrýt unit testy stavového automatu, `SettingsStore` a zpracování zrušeného UAC.
3. **Vrstva 3 — UI & integrace (`UI/`, `App.xaml.cs`) + ověření**
   - Rozšířit `ControlPanelViewModel`, `ControlPanelWindow.xaml(.cs)`, `TrayIconHost` a `App.xaml.cs`.
   - Doplnit unit testy ViewModelu, provést Release build, `dotnet test` a manuální kontrolu na Windows.

## 3. Rizika a mitigace

| Riziko | Dopad | Mitigace |
|---|---|---|
| Single-instance mutex zablokuje pomocný elevovaný běh `MonitorStick.exe --unlock-gamma-range`. | Elevovaný proces se hned ukončí bez zápisu do registru. | Vyhodnotit CLI přepínače hned na prvním řádku `App.OnStartup` ještě před vytvořením `Mutex` a inicializací WPF/Tray. |
| Zápis do nesprávného (32bit WOW64) pohledu registru. | Windows ICM klíč ignoruje. | Vždy explicitně používat `RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)`. |
| Drobný NTP posun času rozbije přesné porovnání `BootTimeUtc`. | Aplikace by chybně hlásila `Unlocked` před restartem. | Porovnávat `PendingGammaUnlockBootUtc` vůči aktuálnímu času startu OS s tolerancí `±120 s`. |
| Uživatel spustí akci při běhu přes `dotnet run`. | Spustila by se elevovaně `dotnet.exe` s neznámým přepínačem. | Ověřit cestu k procesu stejně jako v `AutostartService` a zobrazit srozumitelnou lokalizovanou hlášku. |
| Uživatel klikne v UAC dialogu na *Ne / Zrušit*. | Výjimka `Win32Exception` (`NativeErrorCode == 1223`). | Zachytit a vrátit výsledek `Cancelled`; UI tiše vrátí přepínač do původního stavu. |
| Nechtěný okamžitý restart PC. | Ztráta neuložené práce uživatele. | Tlačítko *„Restartovat nyní“* vždy zobrazí potvrzovací `MessageBox` s výchozí volbou *Ne* (`MessageBoxResult.No`). |

## 4. Paralelní vs. sekvenční práce

- Vrstvy půjdou **sekvenčně** (`Core/` → `Services/` → `UI/` + `App.xaml.cs`), protože každá vyšší vrstva staví na typech a testech vrstvy pod ní.
- V rámci Vrstvy 1 lze `GammaRangeState`/`GammaRampCalculator` a `AppStrings` implementovat nezávisle, ale spojíme je do jednoho čistého TDD kroku.

## 5. Ověřovací checkpointy

- **Checkpoint 1 (po Vrstvě 1):** `dotnet test MonitorStick.sln` projde pro všechny nové testy v `Core/` (`15–100 %`, `0.08` channel floor, `MonitorStateController` clamp při návratu na `Locked`, `AppStrings` EN/CZ).
- **Checkpoint 2 (po Vrstvě 2):** `dotnet test MonitorStick.sln` projde včetně testů `GammaRangeService` (přechody stavů, tolerance boot času, zrušení UAC) a `SettingsStore`.
- **Checkpoint 3 (po Vrstvě 3):** `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb; manuální ověření UAC zápisu/smazání klíče, zobrazení *„Vyžaduje restart Windows“*, potvrzovacího dialogu a stmívání na `15 %`.

---

# Implementační plán: MonitorStick — V1 (dokončeno)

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
