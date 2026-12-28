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

    public string LockTogether => IsCzech ? "Synchronizovat monitory" : "Sync monitors";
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

    public string DeepDimming => IsCzech
        ? "Hluboké stmívání (15–100 %)"
        : "Deep dimming (15–100 %)";

    public string DeepDimmingTooltip => IsCzech
        ? "Odemkne limit jasu Windows pod 50 % (vyžaduje jednorázové potvrzení správce a restart Windows)"
        : "Unlock Windows brightness limit below 50 % (requires one-time admin approval and Windows restart)";

    public string DeepDimmingPendingRestart => IsCzech
        ? "Vyžaduje restart Windows"
        : "Restart Windows to apply";

    public string RestartNow => IsCzech
        ? "Restartovat nyní"
        : "Restart now";

    public string RestartNowTooltip => IsCzech
        ? "Restartuje počítač, aby se odemčený rozsah jasu projevil"
        : "Restart your PC so the unlocked brightness range takes effect";

    public string RestartConfirmTitle => IsCzech
        ? "MonitorStick — Restart Windows"
        : "MonitorStick — Restart Windows";

    public string RestartConfirmMessage => IsCzech
        ? "Restartovat nyní Windows, aby se projevilo hluboké stmívání (15–100 %)?\n\nUjisti se, že máš uloženou rozdělanou práci."
        : "Restart Windows now so deep dimming (15–100 %) can take effect?\n\nMake sure your work is saved.";

    public string TrayDeepDimmingUnlock => IsCzech
        ? "Odemknout hluboké stmívání (15–100 %)..."
        : "Unlock deep dimming (15–100 %)...";

    public string TrayDeepDimmingPendingRestart => IsCzech
        ? "Hluboké stmívání: vyžaduje restart"
        : "Deep dimming: Restart required";

    public string TrayDeepDimmingRestore => IsCzech
        ? "Vrátit výchozí limit jasu (50–100 %)"
        : "Restore default brightness limit (50–100 %)";

    public string TrayGammaRangeTitle => IsCzech
        ? "MonitorStick — Rozsah jasu"
        : "MonitorStick — Brightness range";

    public string GammaRangeDotnetError => IsCzech
        ? "Odemčení rozsahu jasu funguje jen ze spuštěného MonitorStick.exe (ne přes dotnet run)."
        : "Brightness range unlock only works from the built MonitorStick.exe (not via dotnet run).";

    public string GammaRangeError => IsCzech
        ? "Nepodařilo se upravit nastavení rozsahu jasu ve Windows."
        : "Could not update the Windows brightness range setting.";

    public string RestartFailedError => IsCzech
        ? "Nepodařilo se spustit restart Windows. Restartuj prosím počítač ručně."
        : "Could not start Windows restart. Please restart your PC manually.";

    public string AddPresetTooltip => IsCzech
        ? "Uložit aktuální nastavení jako preset"
        : "Save current settings as preset";

    public string AddPresetShort => IsCzech ? "+ Přidat preset" : "+ Add preset";
    public string PresetMenuRename => IsCzech ? "Přejmenovat" : "Rename";
    public string PresetMenuUpdateToCurrent => IsCzech ? "Aktualizovat z aktuálního stavu" : "Update to current";
    public string PresetMenuDelete => IsCzech ? "Smazat" : "Delete";
    public string PresetMenuRestoreDefaults => IsCzech ? "Obnovit výchozí presety" : "Restore default presets";
    public string PresetRestoreDefaultsShort => IsCzech ? "Obnovit výchozí" : "Restore defaults";
    public string PresetEditorSave => IsCzech ? "Uložit" : "Save";
    public string PresetEditorCancel => IsCzech ? "Zrušit" : "Cancel";
    public string PresetEditorUpdateValues => IsCzech
        ? "Aktualizovat hodnoty z aktuálního stavu"
        : "Update values to current";
    public string PresetDefaultNewName => IsCzech ? "Preset" : "Preset";

    public string FormatPresetTooltip(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        string hint = IsCzech ? "Pravý klik pro úpravu" : "Right-click to edit";
        return $"{preset.Adjustment.BrightnessPercent} % / {preset.Adjustment.WarmthPercent} % — {hint}";
    }

    public string GetPresetName(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);

        if (!preset.UseLocalizedDefaultName)
        {
            return preset.DisplayName;
        }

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
