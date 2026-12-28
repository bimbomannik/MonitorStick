# Úkoly: Custom Presets (`custom-presets`) — V1

> Řazeno podle závislostí podle [plan.md](plan.md) a [SPEC-custom-presets.md](../spec/SPEC-custom-presets.md).

## Vrstva 1 — Čisté jádro (`Core/`)

- [x] **Task CP1:** Rozšířit `Preset` o `UseLocalizedDefaultName` a implementovat `PresetCatalog` (normalizace názvu, limit 6 presetů, clamping uložených hodnot `15–100 %`, sanitizace, tvorba/přejmenování/aktualizace) s unit testy.
  - Acceptance: `BuiltInPresets` mají `UseLocalizedDefaultName = true`; `PresetCatalog` odmítá prázdný název, ořezává délku na 20 znaků, limituje seznam na 6 položek, deduplikuje `Id` a při přejmenování vypíná `UseLocalizedDefaultName`.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Core/Preset.cs`, `tests/MonitorStick.Tests/PresetCatalogTests.cs`

- [x] **Task CP2:** Upravit `AppStrings.GetPresetName` pro `UseLocalizedDefaultName` a doplnit EN / CZ texty pro správu presetů s unit testy.
  - Acceptance: Všechny nové popisky, tooltipy a položky kontextového menu jsou definované pro `English` i `Czech`; přejmenovaný výchozí preset drží uživatelský název v obou jazycích.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Core/AppStrings.cs`, `tests/MonitorStick.Tests/LocalizationTests.cs`

## Vrstva 2 — Persistence (`Services/`)

- [x] **Task CP3:** Přidat `List<Preset>? Presets` do `AppSettings` a implementovat zpětně kompatibilní načítání, sanitizaci a ukládání v `SettingsStore` s unit testy.
  - Acceptance: Chybějící `Presets` v JSON zůstane `null` (zpětná kompatibilita), explicitní `[]` zůstane prázdné, vlastní presety projdou round-tripem a neplatné/nadlimitní záznamy se bezpečně sanitizují.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Services/AppSettings.cs`, `src/MonitorStick/Services/SettingsStore.cs`, `tests/MonitorStick.Tests/SettingsStoreTests.cs`

## Vrstva 3 — UI & integrace (`UI/`, `App.xaml.cs`)

- [x] **Task CP4:** Rozšířit `ControlPanelViewModel` o `ObservableCollection<PresetItemViewModel>`, inline editor (`Add` / `Rename`), operace přidání/úpravy/aktualizace/smazání/obnovení a unit testy.
  - Acceptance: ViewModel podporuje CRUD nad presety včetně blokace nad 6 kusů, výpočtu aktuálního stavu monitorů, správného `IsActive` v `Locked`/`Unlocked` režimu a živého překladu při změně jazyka.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/UI/ControlPanelViewModel.cs`, `tests/MonitorStick.Tests/ControlPanelViewModelTests.cs`

- [x] **Task CP5:** Implementovat UI v `ControlPanelWindow.xaml(.cs)` (mřížka max. 2×3, tlačítko `+`, pravoklikové `ContextMenu`, inline editor), dynamické `TrayIconHost.UpdatePresets` a propojení v `App.xaml.cs` + finální build a testy.
  - Acceptance: Všechny akce z `SPEC-custom-presets.md` fungují v panelu i Tray menu, ukládají se do `settings.json`, `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb.
  - Verify: `dotnet build MonitorStick.sln -c Release` ; `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/UI/ControlPanelWindow.xaml`, `src/MonitorStick/UI/ControlPanelWindow.xaml.cs`, `src/MonitorStick/UI/TrayIconHost.cs`, `src/MonitorStick/App.xaml.cs`

---

# Úkoly: Extended Brightness Range (`15–100 %`) — Delta

> Řazeno podle závislostí podle [plan.md](plan.md) a [SPEC-extended-brightness-range.md](../SPEC-extended-brightness-range.md).

## Vrstva 1 — Čisté jádro (`Core/`)

- [x] **Task D1:** Implementovat `GammaRangeState` a rozšířit `GammaRampCalculator` + `MonitorStateController` o podporu rozsahu `15–100 %` s unit testy.
  - Acceptance: `GammaRangeState` definuje `Locked`, `PendingRestart` a `Unlocked`; `GammaRampCalculator` podporuje `extendedRange` (`15–100 %`, `MinChannelScale = 0.08`, při `15 % / 100 %` platí `Red > Green > Blue > 0`, výchozí `false` zachovává `50–100 %` a `0.50`); `MonitorStateController.SetExtendedRangeEnabled(false)` okamžitě ořízne všechny monitory pod `50 %` zpět na `50 %` a vrátí změněné položky.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Core/GammaRangeState.cs`, `src/MonitorStick/Core/GammaRampCalculator.cs`, `src/MonitorStick/Core/MonitorStateController.cs`, `tests/MonitorStick.Tests/GammaRampCalculatorTests.cs`, `tests/MonitorStick.Tests/MonitorStateControllerTests.cs`

- [x] **Task D2:** Doplnit EN / CZ lokalizační texty pro hluboké stmívání, stav restartu, potvrzovací dialog a Tray menu do `AppStrings` s unit testy.
  - Acceptance: Všechny nové popisky, tooltipy, chybové/info hlášky i texty potvrzovacího dialogu restartu jsou definované pro `English` i `Czech` a pokryté v `LocalizationTests`.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Core/AppStrings.cs`, `tests/MonitorStick.Tests/LocalizationTests.cs`

## Vrstva 2 — Služby (`Services/`)

- [x] **Task D3:** Implementovat `GammaRangeService` (čtení `HKLM` přes `RegistryView.Registry64`, stavový automat s tolerancí ±120 s na boot čas, UAC spuštění `--unlock-gamma-range` / `--lock-gamma-range`, statický CLI handler, restart helper), rozšířit `AppSettings` a `MonitorDisplayService` s unit testy.
  - Acceptance: `GammaRangeService` správně vyhodnocuje `Locked`, `PendingRestart` a `Unlocked` (včetně již existujícího klíče před instalací), tiše ošetří zrušení UAC (`1223`), odmítne elevaci při `dotnet run`, `AppSettings` bezpečně serializuje `PendingGammaUnlockBootUtc` a `MonitorDisplayService` předává `extendedRange` do `GammaRampCalculator`.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Services/AppSettings.cs`, `src/MonitorStick/Services/GammaRangeService.cs`, `src/MonitorStick/Services/MonitorDisplayService.cs`, `tests/MonitorStick.Tests/GammaRangeServiceTests.cs`, `tests/MonitorStick.Tests/SettingsStoreTests.cs`

## Vrstva 3 — UI & integrace (`UI/`, `App.xaml.cs`)

- [x] **Task D4:** Rozšířit `ControlPanelViewModel`, `ControlPanelWindow.xaml(.cs)` a `TrayIconHost` o dynamické `MinBrightnessPercent`, přepínač *Deep dimming (15–100 %)*, stav *„Vyžaduje restart Windows“* s tlačítkem *„Restartovat nyní“* a položku v Tray menu s unit testy ViewModelu.
  - Acceptance: Posuvník jasu mění `Minimum` mezi `50` a `15` podle `GammaRangeState`; hlavní panel zobrazuje nenápadnou řádku/přepínač a ve stavu `PendingRestart` proužek s tlačítkem *„Restartovat nyní“*; Tray menu obsahuje synchronizovanou položku; přepínání EN/CZ aktualizuje všechny nové texty živě.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/UI/ControlPanelViewModel.cs`, `src/MonitorStick/UI/ControlPanelWindow.xaml`, `src/MonitorStick/UI/ControlPanelWindow.xaml.cs`, `src/MonitorStick/UI/TrayIconHost.cs`, `tests/MonitorStick.Tests/ControlPanelViewModelTests.cs`

- [x] **Task D5:** Propojit `GammaRangeService` a elevované CLI argumenty v `App.xaml.cs` (zpracování před single-instance mutexem, potvrzovací dialog před restartem PC, sluneční oblouk v aktivním rozsahu) + finální Release build, testy a aktualizace dokumentace.
  - Acceptance: Elevované spuštění `--unlock-gamma-range` / `--lock-gamma-range` proběhne bez kolize s mutexem a bez UI; kliknutí na *„Restartovat nyní“* vždy vyžaduje potvrzení (`MessageBoxResult.No` jako výchozí); sluneční oblouk plynule využívá `15–100 %` v odemčeném režimu; `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb; `SPEC-extended-brightness-range.md` označena `Status: implemented` a výsledek promítnut do `SPEC.md` a `README.md`.
  - Verify: `dotnet build MonitorStick.sln -c Release` ; `dotnet test MonitorStick.sln --verbosity normal` + manuální ověření na Windows.
  - Files: `src/MonitorStick/App.xaml.cs`, `SPEC.md`, `SPEC-extended-brightness-range.md`, `README.md`

---

# Úkoly: MonitorStick — V1 (dokončeno)

> Řazeno podle závislostí podle [plan.md](plan.md) a [SPEC.md](../SPEC.md).

## Milník 0 — Hardwarový Spike

- [x] **Task 1:** Založit `MonitorStick.sln` a `tools/GammaSpike` pro ověření `SetDeviceGammaRamp` na `\\.\DISPLAY1` a `\\.\DISPLAY4` + test propouštění kláves `Fn+jas`.
  - Acceptance: Konzolový nástroj vypíše detekované monitory, umožní bezpečně vyzkoušet snížení jasu i teplý filtr přes `SetDeviceGammaRamp` na obou monitorech, vrátí původní rampy a vypíše případné události kláves jasu.
  - Verify: `dotnet run --project tools/GammaSpike/GammaSpike.csproj` + vizuální potvrzení uživatele na obou monitorech.
  - Poznámka: Oba monitory (`\\.\DISPLAY1` Intel UHD i `\\.\DISPLAY4` NVIDIA RTX 3060) přijaly `SetDeviceGammaRamp` od `50 %` jasu výše (`R/G/B[255] >= 32768`, včetně `65 % / 50 %` filtr). Uživatel zvolil vyzkoušet V1 nejprve bez odemykání registru (`50–100 %`).
  - Files: `MonitorStick.sln`, `tools/GammaSpike/GammaSpike.csproj`, `tools/GammaSpike/Program.cs`

## Milník 1 — Čisté jádro (`Core/`) + xUnit testy (TDD)

- [x] **Task 2:** Založit `src/MonitorStick` (WPF `net8.0-windows`) a `tests/MonitorStick.Tests` (xUnit) a implementovat `MonitorAdjustment` a `GammaRampCalculator` s unit testy.
  - Acceptance: `GammaRampCalculator` vrací ploché 768prvkové (`3×256`) R/G/B rampy v rozsahu `0–65535`, vynucuje spodní limit jasu `50 %` i horní `100 %` a per-channel limit `0.50` (`32768`), je neutrální při `100 % / 0 %` a při `warmth > 0` platí `Red >= Green > Blue` pro kladné indexy.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `MonitorStick.sln`, `src/MonitorStick/MonitorStick.csproj`, `src/MonitorStick/Core/MonitorAdjustment.cs`, `src/MonitorStick/Core/GammaRampCalculator.cs`, `tests/MonitorStick.Tests/MonitorStick.Tests.csproj`, `tests/MonitorStick.Tests/GammaRampCalculatorTests.cs`

- [x] **Task 3:** Implementovat `Preset` (Den/Večer/Noc) a `MonitorStateController` (nezávislé řízení monitorů + sync „Zamknout k sobě“) s unit testy.
  - Acceptance: Všechny 3 presety (`Den 100/0`, `Večer 75/40`, `Noc 60/40`) aplikují správné hodnoty; v nezávislém režimu mění úprava jen cílový monitor; v sync režimu („Zamknout k sobě“) mění oba monitory současně a vždy respektuje limit `50–100 %`.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Core/Preset.cs`, `src/MonitorStick/Core/MonitorStateController.cs`, `tests/MonitorStick.Tests/MonitorStateControllerTests.cs`

## Milník 2 — Win32 Interop & Služby (`Interop/`, `Services/`)

- [x] **Task 4:** Implementovat Win32 `Interop/` (`Gdi32`, `User32`) a `MonitorDisplayService` (výčet monitorů, uložení původních ramp, aplikace a `RestoreAll()`).
  - Acceptance: Služba spolehlivě najde připojené monitory (`\\.\DISPLAY1`, `\\.\DISPLAY4`), před první změnou si zazálohuje původní gamma rampy, aplikuje vypočtené rampy přes `SetDeviceGammaRamp` (a korektně uvolňuje DC přes `DeleteDC`) a `RestoreAll()` vrátí výchozí stav.
  - Verify: `dotnet build MonitorStick.sln` + `dotnet test MonitorStick.sln`
  - Files: `src/MonitorStick/Interop/Gdi32.cs`, `src/MonitorStick/Interop/User32.cs`, `src/MonitorStick/Services/MonitorDisplayService.cs`

- [x] **Task 5:** Implementovat `SettingsStore` (`%AppData%\MonitorStick\settings.json`, včetně unit testů) a `AutostartService` (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
  - Acceptance: `SettingsStore` bezpečně ukládá a načítá nastavení (včetně výchozího fallbacku při chybějícím nebo poškozeném JSON); `AutostartService` umí autostart zapnout, vypnout a zjistit jeho aktuální stav bez zásahu mimo `HKCU\...\Run`.
  - Verify: `dotnet test MonitorStick.sln --verbosity normal`
  - Files: `src/MonitorStick/Services/AppSettings.cs`, `src/MonitorStick/Services/SettingsStore.cs`, `src/MonitorStick/Services/AutostartService.cs`, `tests/MonitorStick.Tests/SettingsStoreTests.cs`

## Milník 3 — WPF UI (`UI/`) a finální ověření

- [x] **Task 6:** Implementovat WPF `App` se System Tray ikonou (`NotifyIcon`), kontextovým menu a bezpečným resetem při ukončení nebo pádu.
  - Acceptance: Aplikace běží v System Tray bez nutnosti mít otevřené hlavní okno, nabízí kontextové menu (Otevřít panel, presety, Ukončit), načítá `settings.json` při startu, reaguje na `SystemEvents.DisplaySettingsChanged` a při `Exit`, `SessionEnding` i `UnhandledException` volá `RestoreAll()`.
  - Verify: `dotnet build MonitorStick.sln` + manuální spuštění a kontrola ikony i resetu rampy po ukončení.
  - Files: `src/MonitorStick/App.xaml`, `src/MonitorStick/App.xaml.cs`, `src/MonitorStick/UI/TrayIconHost.cs`

- [x] **Task 7:** Implementovat `ControlPanelWindow` (posuvníky jasu 50–100 % a teplého filtru 0–100 %, sync, presety, autostart, přepínač Always-on-top plovoucího widgetu) + finální ověření proti `SPEC.md`.
  - Acceptance: Všechny ovládací prvky pracují v češtině podle `SPEC.md`, panel se umí přepínat mezi vyskakovacím oknem u hodin a Always-on-top widgetem, nastavení přežije restart aplikace a všechny body Success Criteria ze `SPEC.md` jsou splněny.
  - Verify: `dotnet build MonitorStick.sln -c Release` && `dotnet test MonitorStick.sln --verbosity normal` + kompletní manuální checklist.
  - Files: `src/MonitorStick/UI/ControlPanelWindow.xaml`, `src/MonitorStick/UI/ControlPanelWindow.xaml.cs`, `src/MonitorStick/UI/ControlPanelViewModel.cs`
