using MonitorStick.Core;
using MonitorStick.UI;

namespace MonitorStick.Tests;

public class TrayMenuModelTests
{
    [Fact]
    public void Build_LockedEnglish_PopulatesExpectedLabelsAndPresetCommands()
    {
        var strings = new AppStrings(AppLanguage.English);
        Preset[] presets =
        [
            BuiltInPresets.Day,
            PresetCatalog.CreateCustom("Read & Chill", new MonitorAdjustment(80, 30)),
        ];

        TrayMenuSnapshot menu = TrayMenuModel.Build(strings, GammaRangeState.Locked, presets);

        Assert.Equal(strings.TrayOpenControls, menu.OpenLabel);
        Assert.True(menu.ShowPresetsSeparator);
        Assert.Equal(2, menu.Presets.Count);

        Assert.Equal(TrayMenuModel.CmdPresetBase, menu.Presets[0].CommandId);
        Assert.Same(presets[0], menu.Presets[0].Preset);
        Assert.Equal("Day (100 % / 0 %)", menu.Presets[0].Label);

        Assert.Equal(TrayMenuModel.CmdPresetBase + 1, menu.Presets[1].CommandId);
        Assert.Same(presets[1], menu.Presets[1].Preset);
        Assert.Equal("Read && Chill (80 % / 30 %)", menu.Presets[1].Label);

        Assert.Equal(strings.TrayDeepDimmingUnlock, menu.GammaRangeLabel);
        Assert.False(menu.IsGammaRangeChecked);

        Assert.Equal(strings.TrayLanguage, menu.LanguageMenuLabel);
        Assert.True(menu.IsEnglishChecked);
        Assert.False(menu.IsCzechChecked);

        Assert.Equal(strings.TrayExit, menu.ExitLabel);
    }

    [Fact]
    public void Build_PendingRestartCzech_SetsCheckedAndPendingLabel()
    {
        var strings = new AppStrings(AppLanguage.Czech);

        TrayMenuSnapshot menu = TrayMenuModel.Build(strings, GammaRangeState.PendingRestart, []);

        Assert.False(menu.ShowPresetsSeparator);
        Assert.Empty(menu.Presets);
        Assert.Equal(strings.TrayDeepDimmingPendingRestart, menu.GammaRangeLabel);
        Assert.True(menu.IsGammaRangeChecked);
        Assert.False(menu.IsEnglishChecked);
        Assert.True(menu.IsCzechChecked);
    }

    [Fact]
    public void Build_Unlocked_SetsCheckedAndRestoreLabel()
    {
        var strings = new AppStrings(AppLanguage.English);

        TrayMenuSnapshot menu = TrayMenuModel.Build(strings, GammaRangeState.Unlocked, BuiltInPresets.All);

        Assert.Equal(strings.TrayDeepDimmingRestore, menu.GammaRangeLabel);
        Assert.True(menu.IsGammaRangeChecked);
        Assert.Equal(BuiltInPresets.All.Count, menu.Presets.Count);
    }

    [Theory]
    [InlineData(TrayMenuModel.CmdPresetBase, 3, true, 0)]
    [InlineData(TrayMenuModel.CmdPresetBase + 2, 3, true, 2)]
    [InlineData(TrayMenuModel.CmdPresetBase + 3, 3, false, -1)]
    [InlineData(TrayMenuModel.CmdPresetBase - 1, 3, false, -1)]
    [InlineData(TrayMenuModel.CmdPresetBase, 0, false, -1)]
    [InlineData(TrayMenuModel.CmdOpen, 3, false, -1)]
    public void TryGetPresetIndex_ValidatesCommandRange(uint commandId, int presetCount, bool expectedResult, int expectedIndex)
    {
        bool actual = TrayMenuModel.TryGetPresetIndex(commandId, presetCount, out int actualIndex);

        Assert.Equal(expectedResult, actual);
        Assert.Equal(expectedIndex, actualIndex);
    }
}
