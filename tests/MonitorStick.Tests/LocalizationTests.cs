using System.Globalization;
using MonitorStick.Core;

namespace MonitorStick.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("cs-CZ", AppLanguage.Czech)]
    [InlineData("cs", AppLanguage.Czech)]
    [InlineData("en-US", AppLanguage.English)]
    [InlineData("de-DE", AppLanguage.English)]
    [InlineData("sk-SK", AppLanguage.English)]
    public void DetectDefault_ReturnsExpectedLanguage(string cultureName, AppLanguage expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);

        Assert.Equal(expected, AppLanguageHelper.DetectDefault(culture));
    }

    [Theory]
    [InlineData("en", AppLanguage.English)]
    [InlineData("EN", AppLanguage.English)]
    [InlineData("cs", AppLanguage.Czech)]
    [InlineData(" cs ", AppLanguage.Czech)]
    public void ParseCode_ValidCode_ReturnsExpectedLanguage(string code, AppLanguage expected)
    {
        Assert.Equal(expected, AppLanguageHelper.ParseCode(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("de")]
    [InlineData("invalid")]
    public void ParseCode_InvalidCode_ReturnsNull(string? code)
    {
        Assert.Null(AppLanguageHelper.ParseCode(code));
    }

    [Fact]
    public void ToCode_RoundTripsWithParseCode()
    {
        Assert.Equal("en", AppLanguageHelper.ToCode(AppLanguage.English));
        Assert.Equal("cs", AppLanguageHelper.ToCode(AppLanguage.Czech));
        Assert.Equal(AppLanguage.English, AppLanguageHelper.ParseCode(AppLanguageHelper.ToCode(AppLanguage.English)));
        Assert.Equal(AppLanguage.Czech, AppLanguageHelper.ParseCode(AppLanguageHelper.ToCode(AppLanguage.Czech)));
    }

    [Fact]
    public void AppStrings_ExposesNonEmptyTextAndRaisesEventsOnChange()
    {
        var strings = new AppStrings(AppLanguage.English);
        AppLanguage? notifiedLanguage = null;
        int propertyChanges = 0;

        strings.LanguageChanged += lang => notifiedLanguage = lang;
        strings.PropertyChanged += (_, _) => propertyChanges++;

        Assert.Equal("Day", strings.PresetDay);
        Assert.Equal("Sync monitors", strings.LockTogether);
        Assert.Equal("Primary monitor (CMN1521)", strings.FormatMonitorName(true, 1, "CMN1521"));
        Assert.Equal("Primary monitor", strings.FormatMonitorName(true, 1, null));
        Assert.Equal("Monitor 2", strings.FormatMonitorName(false, 2, ""));
        Assert.True(strings.TrayTooltip.Length <= 63);
        AssertAllStringsNonEmpty(strings);

        // Idempotence: nastavení stejného jazyka nesmí vyvolat eventy.
        strings.Language = AppLanguage.English;
        Assert.Equal(0, propertyChanges);
        Assert.Null(notifiedLanguage);

        strings.Language = AppLanguage.Czech;

        Assert.Equal(AppLanguage.Czech, notifiedLanguage);
        Assert.Equal(1, propertyChanges);
        Assert.Equal("Den", strings.PresetDay);
        Assert.Equal("Večer", strings.GetPresetName(BuiltInPresets.Evening));
        Assert.Equal("Noc", strings.GetPresetName(BuiltInPresets.Night));
        Assert.Equal("Synchronizovat monitory", strings.LockTogether);
        Assert.Equal("Hlavní monitor (CMN1521)", strings.FormatMonitorName(true, 1, "CMN1521"));
        Assert.Equal("Hlavní monitor", strings.FormatMonitorName(true, 1, null));
        Assert.Equal("Monitor 2 (FUS07E3)", strings.FormatMonitorName(false, 2, "FUS07E3"));
        Assert.True(strings.TrayTooltip.Length <= 63);
        AssertAllStringsNonEmpty(strings);
    }

    [Fact]
    public void GetPresetName_RenamedBuiltInPreset_KeepsCustomNameAcrossLanguages()
    {
        var strings = new AppStrings(AppLanguage.English);
        Assert.Equal("Day", strings.GetPresetName(BuiltInPresets.Day));

        Preset renamed = PresetCatalog.Rename(BuiltInPresets.Day, "Práce");
        Assert.Equal("Práce", strings.GetPresetName(renamed));

        strings.Language = AppLanguage.Czech;
        Assert.Equal("Práce", strings.GetPresetName(renamed));
        Assert.Equal("Večer", strings.GetPresetName(BuiltInPresets.Evening));

        string tooltip = strings.FormatPresetTooltip(BuiltInPresets.Evening);
        Assert.Contains("75 %", tooltip);
        Assert.Contains("40 %", tooltip);
    }

    private static void AssertAllStringsNonEmpty(AppStrings strings)
    {
        Assert.All(
            [
                strings.Pin, strings.Pinned, strings.PinTooltip, strings.CloseToTrayTooltip,
                strings.SkyArcTooltip, strings.PresetDay, strings.PresetEvening, strings.PresetNight,
                strings.LockTogether, strings.LockTogetherTooltip, strings.Brightness, strings.Warmth,
                strings.StartWithWindows, strings.Exit, strings.ExitTooltip, strings.TrayTooltip,
                strings.TrayOpenControls, strings.TrayExit, strings.TrayLanguage, strings.TrayAutostartTitle,
                strings.AutostartPathError, strings.AutostartDotnetError,
                strings.DeepDimming, strings.DeepDimmingTooltip, strings.DeepDimmingPendingRestart,
                strings.RestartNow, strings.RestartNowTooltip, strings.RestartConfirmTitle,
                strings.RestartConfirmMessage, strings.TrayDeepDimmingUnlock,
                strings.TrayDeepDimmingPendingRestart, strings.TrayDeepDimmingRestore,
                strings.TrayGammaRangeTitle, strings.GammaRangeDotnetError,
                strings.GammaRangeError, strings.RestartFailedError,
                strings.AddPresetTooltip, strings.AddPresetShort, strings.PresetMenuRename,
                strings.PresetMenuUpdateToCurrent, strings.PresetMenuDelete,
                strings.PresetMenuRestoreDefaults, strings.PresetRestoreDefaultsShort,
                strings.PresetEditorSave, strings.PresetEditorCancel,
                strings.PresetEditorUpdateValues, strings.PresetDefaultNewName,
            ],
            value => Assert.False(string.IsNullOrWhiteSpace(value)));
    }
}
