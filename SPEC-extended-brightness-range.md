# Spec Delta: Extended Brightness Range (15–100 %)

Status: implemented

## Objective

Umožnit uživatelům **MonitorStick** pohodlně a bezpečně odemknout nativní limit Windows pro `SetDeviceGammaRamp` (`50–100 %`) na rozšířený rozsah **`15–100 %`** jedním kliknutím přímo z aplikace — bez nutnosti ručních zásahů v `regedit` a bez trvalého spouštění aplikace jako správce.

Tato delta specifikace povyšuje odloženou položku *„Odemčení rozsahu `15–50 %` přes `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange=256`“* z [SPEC.md](SPEC.md#out-of-scope-deferred).

## Current Behavior

Podle [SPEC.md](SPEC.md):
- `GammaRampCalculator` pevně ořezává jas na `50–100 %` (`MinBrightnessPercent = 50`, `MinChannelScale = 0.50`).
- Posuvník jasu v `ControlPanelWindow.xaml` má pevné `Minimum="50"`.
- Aplikace nijak nečte ani nemění `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange`.
- Hranice v [SPEC.md](SPEC.md#boundaries) zakazují měnit systémové registry mimo `HKCU\...\Run`.

## New Behavior

### 1. Stavy rozsahu jasu (`GammaRangeState`)
Aplikace rozlišuje tři stavy:
- **`Locked` (`50–100 %`):** Klíč `GdiIcmGammaRange` v `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` neexistuje nebo nemá hodnotu `256`.
- **`PendingRestart` (`50–100 %` do restartu):** Klíč má hodnotu `256`, ale byl zapsán během aktuálního běhu Windows (zjištěno porovnáním uloženého času startu OS / `PendingRestartSinceBootUtc` v `settings.json` oproti aktuálnímu startu OS). Posuvníky zůstávají na `50–100 %`, dokud neproběhne restart Windows.
- **`Unlocked` (`15–100 %`):** Klíč má hodnotu `256` a nebyl zapsán až v aktuálním běhu OS (tj. proběhl restart, nebo měl uživatel klíč nastavený už dříve např. přes f.lux). Rozsah jasu je `15–100 %`.

### 2. Jednorázová elevace přes UAC (bez trvalých admin práv)
- Hlavní instance **MonitorStick** nadále běží pod běžným uživatelem (bez `requireAdministrator` v manifestu).
- Čtení hodnoty `GdiIcmGammaRange` z `HKLM` probíhá přímo bez admin práv.
- Zápis/smazání klíče provede krátký jednorázový pomocný běh samotného `MonitorStick.exe` spuštěný přes `ProcessStartInfo` s `UseShellExecute = true` a `Verb = "runas"`:
  - `--unlock-gamma-range` → zapíše `DWORD GdiIcmGammaRange = 256` do `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` (64bitový pohled registru `RegistryView.Registry64`), ukončí se s exit kódem `0` (nebo nenulovým při chybě).
  - `--lock-gamma-range` → odstraní hodnotu `GdiIcmGammaRange` (pokud existuje), ukončí se s exit kódem `0`.
- Pomocný běh nesmí kolidovat se single-instance mutexem běžící aplikace ani otevírat UI / Tray ikonu.
- Pokud uživatel UAC dialog zruší (`ERROR_CANCELLED`), aplikace tiše zachová původní stav bez chyby/pádu.

### 3. Výpočet gamma rampy a sluneční oblouk
- `GammaRampCalculator` přijímá příznak/rozsah (výchozí chování `50–100 %` zůstává zachováno pro zpětnou kompatibilitu):
  - `Locked` / `PendingRestart`: `MinBrightnessPercent = 50`, `MinChannelScale = 0.50`.
  - `Unlocked`: `MinBrightnessPercent = 15`, `MinChannelScale = 0.08` (zachová teplý odstín i při `15 %` jasu bez oříznutí barev do šedé).
- Při přepnutí zpět na `Locked` (vrácení výchozího limitu Windows) se všechny uložené/aktivní hodnoty jasu pod `50 %` okamžitě bezpečně oříznou zpět na `50 %` a aplikují na monitory (bez nutnosti čekat na restart).
- Sluneční oblouk (`SunArc`) plynule mapuje jas v aktuálně aktivním rozsahu (`50–100 %` vs. `15–100 %`). Stávající 3 presety (*Den / Večer / Noc*) si ponechají své hodnoty.

### 4. Uživatelské rozhraní (hlavní panel + Tray menu) a restart
- **Hlavní panel (`ControlPanelWindow`):** Nenápadná řádka/přepínač pod kartami monitorů (nad patičkou):
  - Ve stavu `Locked`: přepínač *Deep dimming (15–100 %)* / *Hluboké stmívání (15–100 %)* (vypnuto) s krátkým vysvětlením v tooltipu (vyžaduje jednorázové UAC a restart Windows).
  - Ve stavu `PendingRestart`: kompaktní informační stav *„Vyžaduje restart Windows“* + nenápadné tlačítko **„Restartovat nyní“** (po kliknutí zobrazí potvrzovací dialog před spuštěním `shutdown /r /t 0`, aby nedošlo k nechtěnému restartu) a možnost akci zrušit / vrátit zpět.
  - Ve stavu `Unlocked`: přepínač zapnutý (aktivní rozsah `15–100 %`); vypnutím lze jedním klikem (přes UAC) vrátit výchozí limit Windows.
- **Kontextové menu Tray ikony (`TrayIconHost`):** Položka pro odemčení / vrácení rozsahu jasu (synchronizovaná se stavem v hlavním panelu, zobrazující i stav *„Vyžaduje restart“*).
- **Lokalizace:** Všechny nové popisky, tooltipy, položky menu a potvrzovací dialog pro restart jsou kompletně přeložené v **EN** i **CZ** v `AppStrings`.

## Testing Strategy

- **Unit testy (`xUnit` v `tests/MonitorStick.Tests/`):**
  - `GammaRampCalculator`: výpočet a clamping v obou režimech (`50–100 %` i `15–100 %`), ověření že při `15 %` jasu a `100 %` teplého filtru platí `Red > Green > Blue > 0` a hodnoty pod `15 %` se oříznou na `15 %`.
  - `MonitorStateController`: přepnutí aktivního rozsahu z `Unlocked` na `Locked` okamžitě ořízne monitory pod `50 %` zpět na `50 %`.
  - `GammaRangeService` (přes abstrakci přístupu k registru / času startu OS): přechody `Locked` → `PendingRestart` → `Unlocked` (po změně boot ID), detekce již existujícího klíče před instalací jako `Unlocked`, návrat na `Locked`, bezpečné zpracování zrušeného UAC.
  - `ControlPanelViewModel`: dynamická změna `MinBrightnessPercent` (`50` vs. `15`) a stavových příznaků pro UI.
  - `AppStrings`: kontrola neprázdnosti všech nových EN i CZ textů.
- **Manuální ověření na Windows:**
  - Kliknutí na přepínač → UAC výzva → ověření klíče `GdiIcmGammaRange=256` v registru → stav *„Vyžaduje restart Windows“* + potvrzovací dialog tlačítka *„Restartovat nyní“*.
  - Po restartu Windows → automatický stav `Unlocked`, plynulé stmívání až na `15 %` na obou monitorech včetně HDMI→VGA převodníku.
  - Vypnutí přepínače → UAC výzva → smazání klíče, okamžité vrácení posuvníku na `50–100 %`.

## Success Criteria

- [ ] Aplikace při běžném spuštění nevyžaduje administrátorská práva.
- [ ] Čtení stavu `GdiIcmGammaRange` probíhá bez admin práv a správně rozlišuje `Locked`, `PendingRestart` a `Unlocked`.
- [ ] Jedno kliknutí na přepínač v hlavním panelu nebo v Tray menu vyvolá jednorázové UAC a zapíše/smaže `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange` (`256`).
- [ ] Zrušení UAC dialogu nezpůsobí chybu ani pád aplikace.
- [ ] Ve stavu `PendingRestart` UI jasně zobrazuje nutnost restartu Windows a nabízí tlačítko *„Restartovat nyní“* chráněné potvrzovacím dialogem.
- [ ] Ve stavu `Unlocked` lze na všech monitorech plynule nastavit jas v rozsahu `15–100 %` a nelze jej ani programově nastavit pod `15 %`.
- [ ] Ve stavu `Locked` / `PendingRestart` zůstává chování a clamping přesně `50–100 %` (`MinChannelScale = 0.50`) — beze změny oproti V1.
- [ ] Všechny nové texty jsou lokalizované v EN i CZ a živě reagují na přepnutí jazyka.
- [ ] Stávající funkce (presety Den/Večer/Noc, sync režim, autostart, reset gamma rampy při ukončení, reapply po probuzení) fungují beze změny.
- [ ] `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` projdou bez chyb.

## Boundaries

Změny oproti [SPEC.md](SPEC.md#boundaries) (vše ostatní se dědí):
- **Always:**
  - Zápis do `HKLM` smí upravovat **výhradně** hodnotu `GdiIcmGammaRange` v klíči `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` a pouze na explicitní akci uživatele přes jednorázový elevovaný pomocný běh.
  - Okamžitý restart PC smí být spuštěn pouze po explicitním potvrzení uživatele v potvrzovacím dialogu.
- **Never:**
  - Nepřidávat `requireAdministrator` do aplikačního manifestu (hlavní proces nesmí běžet trvale jako správce).
  - Nedovolit jas pod `15 %` ani v odemčeném režimu.

## Out of Scope (Deferred)

- **Uživatelsky nastavitelný vlastní spodní limit (např. 5–45 %)** — odloženo; pevných `15 %` je bezpečný a přehledný standard pro první verzi funkce.
- **Restart grafického ovladače / DWM bez restartu Windows** — odloženo; na Windows 10/11 je nestabilní a plný restart je jediná spolehlivá cesta.

## Open Questions

Žádné otevřené otázky.
