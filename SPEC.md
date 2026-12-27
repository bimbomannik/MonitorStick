# Spec: MonitorStick — V1.2

## Objective

Vytvořit nativní Windows aplikaci (**MonitorStick**) v **C# + WPF (.NET 8)** pro pohodlné ovládání jasu a teplého nočního filtru obou připojených monitorů myší:

- `\\.\DISPLAY1` — interní panel notebooku (`CMN1521`, logicky `1536×864`).
- `\\.\DISPLAY4` — externí monitor **Fujitsu L20T-2 LED** (`FUS07E3`, `1600×900`, připojený přes aktivní převodník HDMI→VGA, kde DDC/CI ani WMI nefungují).

**Uživatelské požadavky pro V1:**
- **Ikona v System Tray (u hodin)** s rychlým vyskakovacím panelem a přepínačem na **Always-on-top** plovoucí widget.
- **Nezávislé ovládání** každého připojeného monitoru + volba **„Zamknout k sobě“** (sync režim, který drží stejné hodnoty na obou monitorech).
- **Posuvník jasu** se spodním bezpečnostním limitem **50 %** ve výchozím režimu (`50–100 %`, nativní limit Windows `SetDeviceGammaRamp` bez zásahu do `HKLM` registru; per-channel spodní limit `0.50` / `32768`) a volitelným jednoklikovým odemčením **hlubokého stmívání (`15–100 %`, V1.2)** přes jednorázové UAC (`HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange=256`, per-channel limit `0.08`, viz [SPEC-extended-brightness-range.md](SPEC-extended-brightness-range.md)).
- **Plynulý posuvník teplého nočního filtru** (rozsah `0–100 %`, od neutrální bílé po teplé noční světlo).
- **3 rychlé presety:**
  - **Den:** `100 %` jas / `0 %` filtr
  - **Večer:** `75 %` jas / `40 %` filtr
  - **Noc:** `60 %` jas / `40 %` filtr
- **Technologie stmívání:** Výhradně **gamma rampa** grafické karty (`SetDeviceGammaRamp` v `gdi32.dll`) pro jas i barevnou teplotu, bez překryvných průhledných oken.
- **Paměť a bezpečné ukončení:** Poslední nastavení se ukládá do `%AppData%\MonitorStick\settings.json` a načítá po startu; při úplném ukončení aplikace se gamma rampa obou monitorů bezpečně resetuje na výchozí lineární stav (`100 %` jas, `0 %` filtr).
- **Lokalizace (`EN / CZ` — V1.1):** Nativně anglické rozhraní s automatickou detekcí češtiny při prvním spuštění (`CultureInfo.CurrentUICulture`) a nenápadným živým přepínačem jazyka (**Language → English / Čeština**) v kontextovém menu System Tray. Volba se ukládá do `settings.json`.
- **Volitelný autostart s Windows** přes registr `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Klávesové zkratky jasu:** Pokus o napojení na stávající klávesy jasu notebooku (`Fn+jas`). Ve spike testu se ověří, zda je Windows propouští mimo BIOS/EC; pokud ne, v V1 zůstane ovládání myší (případný fallback globální zkratkou až po schválení uživatelem).

## Tech Stack

- **Jazyk & runtime:** C#, `.NET 8` (`net8.0-windows`, nainstalované SDK `8.0.101`)
- **UI:** WPF + `UseWindowsForms` pouze pro nativní `NotifyIcon` (bez externích NuGet závislostí)
- **Nativní Windows API:** Win32 P/Invoke (`gdi32.dll` — `CreateDC`, `DeleteDC`, `SetDeviceGammaRamp`, `GetDeviceGammaRamp`; `user32.dll` — výčet monitorů, detekce kláves)
- **Ukládání nastavení:** `System.Text.Json` (`%AppData%\MonitorStick\settings.json`)
- **Testování:** `xUnit`

## Commands

```powershell
# Sestavení celého solution
dotnet build MonitorStick.sln -c Release

# Spuštění unit testů
dotnet test MonitorStick.sln --verbosity normal

# Spuštění WPF aplikace
dotnet run --project src/MonitorStick/MonitorStick.csproj

# Spuštění ověřovacího spike testu (gamma rampa + klávesy jasu)
dotnet run --project tools/GammaSpike/GammaSpike.csproj

# Publikování standalone win-x64 verze
dotnet publish src/MonitorStick/MonitorStick.csproj -c Release -r win-x64 --self-contained false
```

## Project Structure

```text
SPEC.md                         → Živá specifikace V1 (tento dokument)
tasks/                          → Plán (plan.md) a úkoly (todo.md) — vznikne ve Fázi 2
MonitorStick.sln               → Kořenové řešení .NET
src/MonitorStick/              → WPF aplikace
  Core/                         → Čistá logika (gamma rampa, clamping 50–100 %, presety, sync)
  Interop/                      → Win32 P/Invoke wrappery (gdi32.dll, user32.dll)
  Services/                     → Ukládání settings.json, autostart, správa monitorů
  UI/                           → System Tray ikona, vyskakovací panel, Always-on-top widget
tests/MonitorStick.Tests/      → xUnit testy nad čistou logikou v Core/ a Services/
tools/GammaSpike/               → Jednorázový konzolový nástroj pro hardwarový spike test
```

## Code Style

- Oddělit čistou výpočetní logiku (`Core/`) od Win32 volání (`Interop/`) a UI (`UI/`).
- Používat `PascalCase` pro typy a metody, `camelCase` pro lokální proměnné a parametry.
- Preferovat neměnné datové struktury (`record`, `readonly record struct`) a explicitní hranice hodnot (clamping) přímo v doménové logice.

```csharp
namespace MonitorStick.Core;

public readonly record struct MonitorAdjustment(int BrightnessPercent, int WarmthPercent);

public static class GammaRampCalculator
{
    public const int MinBrightnessPercent = 50;
    public const int MaxBrightnessPercent = 100;
    public const double MinChannelScale = 0.50;
    public const int RampLength = 256;

    public static MonitorAdjustment Clamp(MonitorAdjustment adjustment) =>
        new(
            Math.Clamp(adjustment.BrightnessPercent, MinBrightnessPercent, MaxBrightnessPercent),
            Math.Clamp(adjustment.WarmthPercent, 0, 100));

    public static (ushort[] Red, ushort[] Green, ushort[] Blue) Calculate(MonitorAdjustment raw)
    {
        var adjusted = Clamp(raw);
        double brightness = adjusted.BrightnessPercent / 100.0;
        double warmth = adjusted.WarmthPercent / 100.0;

        // Jednoduché ztlumení zeleného a modrého kanálu pro teplý noční odstín (s ochranou >= 0.50 pro GDI).
        double redScale = Math.Max(MinChannelScale, brightness);
        double greenScale = Math.Max(MinChannelScale, brightness * (1.0 - 0.18 * warmth));
        double blueScale = Math.Max(MinChannelScale, brightness * (1.0 - 0.45 * warmth));

        var r = new ushort[RampLength];
        var g = new ushort[RampLength];
        var b = new ushort[RampLength];

        for (int i = 0; i < RampLength; i++)
        {
            double normalized = i / 255.0;
            r[i] = ToRampValue(normalized * redScale);
            g[i] = ToRampValue(normalized * greenScale);
            b[i] = ToRampValue(normalized * blueScale);
        }

        return (r, g, b);
    }

    private static ushort ToRampValue(double value) =>
        (ushort)Math.Clamp(Math.Round(value * 65535.0), 0, 65535);
}
```

## Testing Strategy

- **Unit testy (`xUnit` v `tests/MonitorStick.Tests/`):**
  - Výpočet 256prvkové R/G/B gamma rampy (správný rozsah `0–65535`, monotónnost, neutrální stav při `100 % / 0 %`).
  - Vynucení spodního bezpečnostního limitu `50 %` (hodnoty `0`, `-10`, `15`, `49` se musí oříznout na `50`; hodnoty nad `100` na `100`).
  - Správné chování teplého filtru (při `warmth > 0` musí být `Red >= Green > Blue` pro kladné indexy).
  - Logika sync režimu („Zamknout k sobě“) a aplikace všech 3 presetů.
  - Serializace a deserializace `settings.json` včetně bezpečného fallbacku při chybějícím nebo poškozeném souboru.
- **Hardwarové a manuální ověření:**
  - `tools/GammaSpike`: ověřit, že `SetDeviceGammaRamp` vrací úspěch a viditelně mění jas/teplotu na `\\.\DISPLAY1` i `\\.\DISPLAY4`, a otestovat, zda Windows propouští klávesy `Fn+jas`.
  - Manuální kontrola UI: System Tray ikona, vyskakovací panel, přepnutí na Always-on-top widget, nezávislé ovládání i sync, uložení a obnova po restartu aplikace, reset rampy při úplném ukončení, přepnutí autostartu.

## Boundaries

- **Always:**
  - Udržovat čistou výpočetní logiku (`Core/`) přísně oddělenou od Win32 API (`Interop/`).
  - Před dokončením každého kroku nebo commitem spustit `dotnet test` (všechny testy musí projít).
  - Vynucovat spodní bezpečnostní limit `50 %` a per-channel limit `0.50` (`32768`) v jádru (`GammaRampCalculator`), nejen na posuvníku v UI.
  - Při úplném ukončení aplikace obnovit výchozí lineární gamma rampu na všech ovládaných monitorech.
- **Ask first:**
  - Přidání jakéhokoli externího NuGet balíčku (mimo testovací `xUnit` balíčky).
  - Změna formátu nebo umístění souboru `settings.json`.
  - Přidání vlastních globálních klávesových zkratek jako fallbacku, pokud BIOS/EC zablokuje klávesy `Fn+jas`.
- **Never:**
  - Nepoužívat DDC/CI ani WMI pro ovládání jasu (prokazatelně nefungují na HDMI→VGA / vrací `0xC0262582`).
  - Nepoužívat překryvná průhledná okna pro stmívání obrazovky.
  - Neměnit systémové registry mimo `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` pro volitelný autostart a explicitní jednorázový zápis/smazání `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange` na vyžádání uživatele přes UAC.
  - Nenechávat při ukončení aplikace ztmavenou nebo obarvenou obrazovku.

## Success Criteria

- [ ] Spike nástroj (`tools/GammaSpike`) potvrdí, že `SetDeviceGammaRamp` viditelně řídí jas i teplý filtr na `\\.\DISPLAY1` i `\\.\DISPLAY4`, a zdokumentuje chování kláves `Fn+jas`.
- [ ] Aplikace detekuje oba připojené monitory a umožňuje plynule měnit jas (`50–100 %`) a teplý filtr (`0–100 %`) pro každý zvlášť.
- [ ] Volba **„Zamknout k sobě“** synchronizuje změny jasu i teplého filtru na oba monitory současně.
- [ ] Všech 3 presetů (**Den**, **Večer**, **Noc**) okamžitě nastaví správné hodnoty jasu a filtru.
- [ ] Jas nelze ani programově, ani přes UI nastavit pod `50 %`.
- [ ] Aplikace se zobrazí v System Tray, otevírá vyskakovací panel a umí se přepnout na **Always-on-top** plovoucí widget (a zpět).
- [ ] Poslední nastavení se uloží do `%AppData%\MonitorStick\settings.json` a po dalším spuštění se automaticky obnoví.
- [ ] Při úplném ukončení aplikace se gamma rampa obou monitorů resetuje na výchozí lineární stav (`100 % / 0 %`).
- [ ] Volitelný autostart s Windows korektně zapisuje a odebírá záznam v `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- [ ] `dotnet build MonitorStick.sln -c Release` a `dotnet test MonitorStick.sln` končí bez chyb a selhání.

## Out of Scope (Deferred)

- **Vlastní editace a přidávání presetů** — V1 má 3 pevné presety; uživatelské profily jsou odloženy do V2 pro udržení malého rozsahu.
- **Automatické přepínání podle času / západu slunce** — odloženo do V2, vyžaduje časovač a konfiguraci lokace/rozvrhu.
- **Podpora DDC/CI nebo WMI jasu** — vyloučeno kvůli nekompatibilitě převodníku HDMI→VGA a prázdnému WMI výsledku.
- **Profily pro jednotlivé aplikace** (např. jiný jas pro hry nebo editor) — odloženo do V2.

## Open Questions

Žádné otevřené otázky pro V1 (název potvrzen jako **MonitorStick**; výchozí hodnoty presetů ponechány a doladí se až po prvním vizuálním testu).
