# Spec: Custom Presets (`custom-presets`) — V1

> Modul ze schválené mapy [capability-map.md](capability-map.md). Navazuje na hlavní specifikaci [SPEC.md](../SPEC.md) (V1.2).

## Objective

Umožnit uživateli **MonitorStick** vytvářet, upravovat, aktualizovat a mazat vlastní presety jasu a teplého filtru (včetně úpravy či smazání původních presetů *Den / Večer / Noc* s možností obnovení výchozích) a ukládat je v `settings.json`.

**Uživatelské požadavky:**
- Každý preset ukládá **jednu hodnotu jasu a teplého filtru** aplikovanou na všechny monitory stejně (stejný model jako stávající *Den / Večer / Noc*).
- Všech až **6 presetů** (max. 2 řádky po 3 pilulkách v `UniformGrid`) lze upravit, přejmenovat, přepsat aktuálními hodnotami nebo smazat, včetně původních 3 presetů.
- Přidání nového presetu probíhá z aktuálního stavu monitorů přes kompaktní tlačítko **`+`** a lehký **inline editor** přímo pod mřížkou presetů (bez modálního dialogu, který by rozbíjel fokus popupu/widgetu).
- Kdykoli lze jedním kliknutím zvolit **„Obnovit výchozí presety“** (*Restore default presets*), které vrátí `Den (100 % / 0 %)`, `Večer (75 % / 40 %)` a `Noc (60 % / 40 %)`.
- Změny presetů se okamžitě projeví v hlavním panelu, v kontextovém menu System Tray (`TrayIconHost`) i v `%AppData%\MonitorStick\settings.json`.

## Tech Stack

Dědí se z [SPEC.md](../SPEC.md):
- C#, `.NET 8` (`net8.0-windows`), WPF + `UseWindowsForms` (pouze `NotifyIcon`), bez externích NuGet závislostí.
- Serializace přes `System.Text.Json`, testy v `xUnit`.

## Commands

```powershell
# Sestavení celého solution
dotnet build MonitorStick.sln -c Release

# Spuštění unit testů
dotnet test MonitorStick.sln --verbosity normal

# Spuštění WPF aplikace
dotnet run --project src/MonitorStick/MonitorStick.csproj
```

## Project Structure

Dotčené oblasti v existující struktuře:
```text
spec/
  capability-map.md                   → Schválená mapa modulů
  SPEC-custom-presets.md              → Tato specifikace
src/MonitorStick/
  Core/Preset.cs                      → Model Preset, konstanty (MaxPresets = 6, MaxNameLength = 20), validace/normalizace
  Core/AppStrings.cs                  → EN/CZ texty pro správu presetů a lokalizaci neupravených výchozích názvů
  Services/AppSettings.cs             → Volitelná kolekce uživatelských presetů v settings.json
  Services/SettingsStore.cs           → Zpětně kompatibilní načítání, sanitizace a ukládání presetů
  UI/ControlPanelViewModel.cs         → ObservableCollection presetů, přidání/úprava/aktualizace/smazání/reset, inline editor stav
  UI/ControlPanelWindow.xaml(.cs)     → Mřížka max. 6 presetů + tlačítko „+“, kontextové menu na pilulce, inline editor
  UI/TrayIconHost.cs                  → Dynamická aktualizace položek presetů v Tray menu
  App.xaml.cs                         → Propojení změn presetů mezi ViewModelem, SettingsStore a TrayIconHost
tests/MonitorStick.Tests/             → Unit testy pro Core, SettingsStore, ViewModel a AppStrings
```

## Functional Design

### 1. Datový model a pravidla (`Core/Preset.cs`)
- `Preset(string Id, string DisplayName, MonitorAdjustment Adjustment, bool UseLocalizedDefaultName = false)`:
  - Výchozí 3 presety mají `Id` = `"day" | "evening" | "night"` a `UseLocalizedDefaultName = true`, takže při přepnutí EN ↔ CZ se jejich název dál lokalizuje.
  - Jakmile uživatel preset přejmenuje (nebo vytvoří vlastní s novým unikátním `Id`), `UseLocalizedDefaultName = false` a zobrazuje se vždy jeho vlastní `DisplayName`.
- **Limity a validace:**
  - `MaxPresets = 6`, povolený počet `0..6`.
  - Název presetu: oříznutý (`Trim()`), neprázdný, maximálně `20` znaků (`MaxNameLength = 20`).
  - Hodnoty v uloženém presetu: jas v rozsahu `15–100 %` (aby zamčení rozsahu zpět na `50–100 %` nezničilo dříve uložený noční preset pod `50 %`), teplý filtr `0–100 %`.
  - Při **aplikaci** presetu na monitory a při vyhodnocování `IsActive` se vždy aplikuje aktuálně aktivní rozsah `GammaRampCalculator.Clamp(preset.Adjustment, isExtendedRange)`.

### 2. Uživatelské ovládání v panelu (`ControlPanelWindow`)
- **Mřížka presetů:** `UniformGrid` se 3 sloupci (1 řádek pro 1–3 položky, 2 řádky pro 4–6 položek).
- **Tlačítko `+`:** Zobrazuje se za presety, pokud je počet presetů `< 6`. Po kliknutí otevře kompaktní **inline editor** přímo pod mřížkou:
  - Předvyplní se aktuální stav monitorů (synchronizovaná hodnota, nebo průměr připojených monitorů při vypnutém syncu) a zobrazí se jako náhled `XX % / YY %`.
  - Textové pole pro název dostane fokus; potvrzení klávesou `Enter` nebo tlačítkem **Uložit** (*Save*), zrušení `Esc` nebo **Zrušit** (*Cancel*).
- **Úprava a mazání (pravý klik na pilulku presetu):**
  - **Přejmenovat** (*Rename*) → otevře inline editor předvyplněný aktuálním názvem a hodnotami presetu (včetně volby aktualizovat hodnoty na současný stav).
  - **Aktualizovat z aktuálního stavu** (*Update to current*) → jedním klikem přepíše jas a filtr daného presetu aktuálním stavem monitorů.
  - **Smazat** (*Delete*) → odstraní preset ze seznamu.
  - Oddělovač + **Obnovit výchozí presety** (*Restore defaults*) → obnoví výchozí 3 presety (`Den / Večer / Noc`).
- **Prázdný seznam (`0` presetů):** V oblasti presetů zůstane tlačítko `+` a nenápadné tlačítko **Obnovit výchozí** (*Restore defaults*), aby uživatel nikdy nezůstal zablokovaný.
- **Tooltip pilulky:** Zobrazí uložené hodnoty (např. `75 % / 40 %`) a krátkou nápovědu (*„Pravý klik pro úpravu“* / *„Right-click to edit“*).

### 3. Ukládání (`settings.json`) a zpětná kompatibilita
- `AppSettings` získá volitelnou vlastnost `List<Preset>? Presets { get; set; }`.
- Pokud v existujícím `settings.json` pole `Presets` chybí (`null`), aplikace použije `BuiltInPresets.All`.
- Pokud je `Presets` uloženo jako prázdné pole `[]`, aplikace respektuje, že uživatel všechny presety smazal.
- `SettingsStore` při načítání i ukládání sanitizuje seznam (odstraní položky s prázdným `Id`/názvem, deduplikuje `Id`, ořízne názvy na 20 znaků, omezí počet na 6, ořízne hodnoty na `15–100 %` / `0–100 %`).

### 4. Tray menu a lokalizace
- `TrayIconHost.UpdatePresets(IReadOnlyList<Preset> presets)` dynamicky přestaví položky presetů v pravoklikovém menu Tray ikony při každé změně presetů.
- Všechny nové popisky, tooltipy a položky menu jsou kompletně v **EN** i **CZ** v `AppStrings`.

## Code Style

Dědí se z [SPEC.md](../SPEC.md#code-style) — čistá doménová logika a validace v `Core/`, oddělení od Win32/UI, neměnné `record` typy.

```csharp
public static class PresetCatalog
{
    public const int MaxPresets = 6;
    public const int MaxNameLength = 20;

    public static string? NormalizeName(string? rawName)
    {
        string trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        return trimmed.Length <= MaxNameLength ? trimmed : trimmed[..MaxNameLength];
    }
}
```

## Testing Strategy

- **Unit testy (`xUnit` v `tests/MonitorStick.Tests/`):**
  - `PresetCatalog` / `Preset`: normalizace názvů (prázdný/whitespace odmítnut, délka oříznuta na 20), limit max. 6 presetů, clamping hodnot `15–100 %` a `0–100 %`, přepnutí `UseLocalizedDefaultName` po přejmenování.
  - `SettingsStoreTests`: zpětná kompatibilita při chybějícím `Presets` (`null` → defaulty), zachování prázdného seznamu `[]`, round-trip vlastních presetů, sanitizace poškozených/nadlimitních položek (> 6, duplicitní ID, prázdný název).
  - `ControlPanelViewModelTests`: přidání presetu z aktuálního stavu, blokace přidání nad 6, přejmenování, aktualizace hodnot z aktuálního stavu, smazání, obnova výchozích presetů, správné vyhodnocení `IsActive` i v `Locked` vs. `Unlocked` režimu.
  - `LocalizationTests`: ověření neprázdnosti všech nových EN a CZ řetězců a správné chování `GetPresetName` pro výchozí vs. přejmenovaný preset.
- **Manuální ověření na Windows:**
  - Přidání vlastního presetu přes `+`, aplikace na oba monitory, přejmenování/aktualizace/smazání přes pravý klik, obnova výchozích, kontrola zobrazení v Tray menu, restart aplikace a ověření zachování v `settings.json`.

## Boundaries

Dědí se z [SPEC.md](../SPEC.md#boundaries), s těmito upřesněními:
- **Always:**
  - Při aplikaci presetu vždy prosazovat aktivní bezpečnostní limit jasu (`50–100 %` nebo `15–100 %`) přes `GammaRampCalculator.Clamp`.
  - Zachovat 100% zpětnou kompatibilitu se stávajícími soubory `settings.json` bez pole `Presets`.
  - Před dokončením spustit `dotnet test MonitorStick.sln` a `dotnet build MonitorStick.sln -c Release`.
- **Ask first:**
  - Přidání externího NuGet balíčku.
  - Změna maximálního počtu presetů nebo struktury `settings.json` způsobem nekompatibilním s V1.2.
- **Never:**
  - Neotevírat modální `MessageBox`/dialogy pro přidání/přejmenování presetu, které by při ne-připnutém popupu způsobily jeho nechtěné zavření.

## Success Criteria

- [ ] Uživatel může tlačítkem `+` uložit aktuální nastavení jasu a teplého filtru pod vlastním názvem jako nový preset (až do celkového počtu 6 presetů).
- [ ] Všechny presety (včetně původních *Den / Večer / Noc*) lze přes pravý klik přejmenovat, aktualizovat z aktuálního stavu nebo smazat.
- [ ] Funkce **Obnovit výchozí presety** spolehlivě vrátí výchozí 3 presety (`Den`, `Večer`, `Noc`).
- [ ] Vlastní presety se ukládají do `%AppData%\MonitorStick\settings.json` a po restartu aplikace se obnoví; stávající `settings.json` bez pole `Presets` načte výchozí 3 presety bez chyby.
- [ ] Kontextové menu System Tray (`TrayIconHost`) živě odráží aktuální seznam presetů a kliknutí na položku preset okamžitě aplikuje.
- [ ] Všechny nové texty jsou přeložené v EN i CZ a živě reagují na přepnutí jazyka; přejmenovaný preset si drží uživatelský název i po přepnutí jazyka.
- [ ] `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb.

## Out of Scope (Deferred)

- **Per-monitor hodnoty v jednom presetu** (rozdílný jas pro každý monitor v rámci jednoho presetu) — odloženo do V2, V1 drží jednoduchý sdílený model.
- **Drag-and-drop přerovnávání pořadí presetů** — odloženo do V2.
- **Klávesové zkratky pro jednotlivé presety** — odloženo do V2.
- **Automatické přepínání presetů podle času** — zůstává odloženo dle [SPEC.md](../SPEC.md).

## Open Questions

Žádné otevřené otázky — připraveno ke schválení pro Fázi 2 (Plan).
