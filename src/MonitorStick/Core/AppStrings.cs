using System.ComponentModel;

namespace MonitorStick.Core;

public sealed class AppStrings : INotifyPropertyChanged
{
    private AppLanguage _language;

    public AppStrings(AppLanguage initialLanguage = AppLanguage.English)
    {
        _language = initialLanguage;
    }

    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value)
            {
                return;
            }

            _language = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            LanguageChanged?.Invoke(_language);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<AppLanguage>? LanguageChanged;

    private bool IsCzech => _language == AppLanguage.Czech;

    public string Pin => IsCzech ? "Připnout" : "Pin";
    public string Pinned => IsCzech ? "Připnuto" : "Pinned";
    public string PinTooltip => IsCzech
        ? "Přepnout mezi vyskakovacím panelem a plovoucím oknem Always-on-top"
        : "Switch between tray popup and Always-on-top floating widget";

    public string CloseToTrayTooltip => IsCzech
        ? "Skrýt do lišty u hodin"
        : "Hide to system tray";

    public string SkyArcTooltip => IsCzech
        ? "Táhni slunce z východu na západ pro plynulou změnu jasu a teploty"
        : "Drag the sun from east to west to smoothly adjust brightness and warmth";

    public string PresetDay => IsCzech ? "Den" : "Day";
    public string PresetEvening => IsCzech ? "Večer" : "Evening";
    public string PresetNight => IsCzech ? "Noc" : "Night";

    public string LockTogether => IsCzech ? "Zamknout k sobě" : "Lock together";
    public string LockTogetherTooltip => IsCzech
        ? "Ovládat všechny monitory současně"
        : "Control all monitors together";

    public string Brightness => IsCzech ? "☀ Jas" : "☀ Brightness";
    public string Warmth => IsCzech ? "◐ Filtr" : "◐ Warmth";

    public string StartWithWindows => IsCzech ? "Spouštět s Windows" : "Start with Windows";
    public string Exit => IsCzech ? "Ukončit" : "Quit";
    public string ExitTooltip => IsCzech
        ? "Ukončí MonitorStick a obnoví původní jas monitorů"
        : "Quit MonitorStick and restore original monitor brightness";

    public string TrayTooltip => IsCzech
        ? "MonitorStick — Jas a noční filtr"
        : "MonitorStick — Brightness & warm filter";

    public string TrayOpenControls => IsCzech ? "Otevřít ovládání" : "Open controls";
    public string TrayExit => IsCzech ? "Ukončit MonitorStick" : "Quit MonitorStick";
    public string TrayLanguage => IsCzech ? "Jazyk" : "Language";
    public string TrayAutostartTitle => IsCzech ? "MonitorStick — autostart" : "MonitorStick — Autostart";

    public string AutostartPathError => IsCzech
        ? "Nepodařilo se zjistit cestu ke spustitelnému souboru aplikace."
        : "Could not determine the executable path of the application.";

    public string AutostartDotnetError => IsCzech
        ? "Autostart lze zapnout jen ze spuštěného MonitorStick.exe (ne přes dotnet run)."
        : "Autostart can only be enabled from the built MonitorStick.exe (not via dotnet run).";

    public string GetPresetName(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);

        return preset.Id.ToLowerInvariant() switch
        {
            "day" => PresetDay,
            "evening" => PresetEvening,
            "night" => PresetNight,
            _ => preset.DisplayName,
        };
    }

    public string FormatMonitorName(bool isPrimary, int displayNumber, string? modelCode)
    {
        string baseLabel = isPrimary
            ? (IsCzech ? "Hlavní monitor" : "Primary monitor")
            : $"Monitor {displayNumber}";

        return string.IsNullOrWhiteSpace(modelCode)
            ? baseLabel
            : $"{baseLabel} ({modelCode})";
    }
}
