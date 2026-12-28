using MonitorStick.Core;

namespace MonitorStick.UI;

public sealed record TrayPresetMenuItem(uint CommandId, Preset Preset, string Label);

public sealed record TrayMenuSnapshot(
    string OpenLabel,
    IReadOnlyList<TrayPresetMenuItem> Presets,
    bool ShowPresetsSeparator,
    string GammaRangeLabel,
    bool IsGammaRangeChecked,
    string LanguageMenuLabel,
    bool IsEnglishChecked,
    bool IsCzechChecked,
    string ExitLabel);

public static class TrayMenuModel
{
    public const uint CmdOpen = 1001;
    public const uint CmdGammaRange = 1002;
    public const uint CmdLangEnglish = 1003;
    public const uint CmdLangCzech = 1004;
    public const uint CmdExit = 1005;
    public const uint CmdPresetBase = 2000;

    public static TrayMenuSnapshot Build(
        AppStrings strings,
        GammaRangeState gammaRangeState,
        IReadOnlyList<Preset> presets)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(presets);

        var presetItems = new List<TrayPresetMenuItem>(presets.Count);
        for (int i = 0; i < presets.Count; i++)
        {
            Preset preset = presets[i];
            string safeName = strings.GetPresetName(preset).Replace("&", "&&");
            string label = $"{safeName} ({preset.Adjustment.BrightnessPercent} % / {preset.Adjustment.WarmthPercent} %)";
            presetItems.Add(new TrayPresetMenuItem(CmdPresetBase + (uint)i, preset, label));
        }

        string gammaRangeLabel = gammaRangeState switch
        {
            GammaRangeState.Unlocked => strings.TrayDeepDimmingRestore,
            GammaRangeState.PendingRestart => strings.TrayDeepDimmingPendingRestart,
            _ => strings.TrayDeepDimmingUnlock,
        };

        bool isGammaRangeChecked = gammaRangeState is GammaRangeState.Unlocked or GammaRangeState.PendingRestart;

        return new TrayMenuSnapshot(
            OpenLabel: strings.TrayOpenControls,
            Presets: presetItems,
            ShowPresetsSeparator: presets.Count > 0,
            GammaRangeLabel: gammaRangeLabel,
            IsGammaRangeChecked: isGammaRangeChecked,
            LanguageMenuLabel: strings.TrayLanguage,
            IsEnglishChecked: strings.Language == AppLanguage.English,
            IsCzechChecked: strings.Language == AppLanguage.Czech,
            ExitLabel: strings.TrayExit);
    }

    public static bool TryGetPresetIndex(uint commandId, int presetCount, out int index)
    {
        if (presetCount > 0 && commandId >= CmdPresetBase && commandId - CmdPresetBase < (uint)presetCount)
        {
            index = (int)(commandId - CmdPresetBase);
            return true;
        }

        index = -1;
        return false;
    }
}
