using MonitorStick.Core;
using MonitorStick.Services;
using MonitorStick.UI;

namespace MonitorStick.Tests;

public class ControlPanelViewModelTests
{
    private static readonly MonitorInfo Monitor1 = new(@"\\.\DISPLAY1", "Hlavní monitor (CMN1521)", "Intel UHD", true, 1, "CMN1521");
    private static readonly MonitorInfo Monitor2 = new(@"\\.\DISPLAY4", "Monitor 2 (FUS07E3)", "NVIDIA RTX", false, 2, "FUS07E3");

    [Fact]
    public void SyncFromController_HighlightsMatchingPresetAndDoesNotFireCallbacks()
    {
        int adjustmentCalls = 0;
        int syncCalls = 0;
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName, Monitor2.DeviceName]);

        var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => adjustmentCalls++,
            onSyncChanged: _ => syncCalls++,
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { });

        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);
        controller.ApplyPreset(BuiltInPresets.Evening);
        vm.SyncFromController(controller.GetAdjustment, isSynced: true);

        Assert.Equal(0, adjustmentCalls);
        Assert.Equal(0, syncCalls);
        Assert.True(vm.IsSynced);
        Assert.False(vm.Presets.Single(p => p.Preset.Id == "day").IsActive);
        Assert.True(vm.Presets.Single(p => p.Preset.Id == "evening").IsActive);
        Assert.False(vm.Presets.Single(p => p.Preset.Id == "night").IsActive);
        Assert.InRange(vm.SunProgress, 0.45, 0.56);
    }

    [Fact]
    public void UpdateSunFromArc_ClampsProgressAndInvokesCallback()
    {
        double? reportedProgress = null;
        var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: p => reportedProgress = p);

        vm.UpdateSunFromArc(1.8);
        Assert.Equal(1.0, vm.SunProgress);
        Assert.Equal(1.0, reportedProgress);

        vm.UpdateSunFromArc(-0.5);
        Assert.Equal(0.0, vm.SunProgress);
        Assert.Equal(0.0, reportedProgress);
    }

    [Fact]
    public void SyncFromController_WithPartialMatch_LeavesAllPresetsInactive()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName, Monitor2.DeviceName]);
        controller.SetAdjustment(Monitor1.DeviceName, BuiltInPresets.Night.Adjustment);

        var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { });

        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);

        Assert.All(vm.Presets, p => Assert.False(p.IsActive));
    }

    [Fact]
    public void ChangingLanguage_UpdatesLocalizedLabelsLive()
    {
        var strings = new AppStrings(AppLanguage.English);
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName, Monitor2.DeviceName]);

        var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { },
            strings: strings);

        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);

        Assert.Equal("Pin", vm.PinButtonLabel);
        Assert.Equal("Day", vm.Presets[0].DisplayName);
        Assert.Equal("Primary monitor (CMN1521)", vm.Monitors[0].FriendlyName);
        Assert.Equal("☀ Brightness", vm.Monitors[0].BrightnessTitle);

        strings.Language = AppLanguage.Czech;

        Assert.Equal("Připnout", vm.PinButtonLabel);
        Assert.Equal("Den", vm.Presets[0].DisplayName);
        Assert.Equal("Hlavní monitor (CMN1521)", vm.Monitors[0].FriendlyName);
        Assert.Equal("☀ Jas", vm.Monitors[0].BrightnessTitle);
    }

    [Fact]
    public void RefreshMonitors_WhenSameMonitors_PreservesItemInstances()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName, Monitor2.DeviceName]);

        using var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { });

        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);
        MonitorItemViewModel firstRef = vm.Monitors[0];

        controller.SetAdjustment(Monitor1.DeviceName, new MonitorAdjustment(70, 30));
        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);

        Assert.Same(firstRef, vm.Monitors[0]);
        Assert.Equal(70, vm.Monitors[0].BrightnessPercent);
        Assert.Equal(30, vm.Monitors[0].WarmthPercent);
    }

    [Fact]
    public void GammaRangeState_UpdatesMinBrightnessPendingFlagAndToggleCallback()
    {
        bool? requestedToggle = null;
        int adjustmentCalls = 0;
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName]);

        using var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => adjustmentCalls++,
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { },
            initialGammaRangeState: GammaRangeState.Locked,
            onExtendedRangeToggleRequested: enabled => requestedToggle = enabled);

        vm.RefreshMonitors([Monitor1], controller.GetAdjustment);

        Assert.Equal(50, vm.MinBrightnessPercent);
        Assert.Equal(50, vm.Monitors[0].MinBrightnessPercent);
        Assert.False(vm.IsExtendedRangeToggleChecked);
        Assert.False(vm.IsPendingRestart);
        Assert.False(vm.IsGammaRangeBusy);
        Assert.True(vm.IsGammaRangeToggleEnabled);

        vm.IsExtendedRangeToggleChecked = true;
        Assert.True(requestedToggle);

        requestedToggle = null;
        vm.SetGammaRangeBusy(true);
        Assert.True(vm.IsGammaRangeBusy);
        Assert.False(vm.IsGammaRangeToggleEnabled);
        vm.IsExtendedRangeToggleChecked = true;
        Assert.Null(requestedToggle);
        vm.SetGammaRangeBusy(false);
        Assert.False(vm.IsGammaRangeBusy);
        Assert.True(vm.IsGammaRangeToggleEnabled);

        vm.SetGammaRangeStateSilently(GammaRangeState.PendingRestart);
        Assert.Equal(50, vm.MinBrightnessPercent);
        Assert.Equal(50, vm.Monitors[0].MinBrightnessPercent);
        Assert.True(vm.IsExtendedRangeToggleChecked);
        Assert.True(vm.IsPendingRestart);

        vm.SetGammaRangeStateSilently(GammaRangeState.Unlocked);
        Assert.Equal(15, vm.MinBrightnessPercent);
        Assert.Equal(15, vm.Monitors[0].MinBrightnessPercent);
        Assert.True(vm.IsExtendedRangeToggleChecked);
        Assert.False(vm.IsPendingRestart);

        vm.Monitors[0].BrightnessPercent = 20;
        Assert.Equal(20, vm.Monitors[0].BrightnessPercent);
        Assert.Equal(1, adjustmentCalls);

        // Simulace re-entrantního zápisu ze WPF Slideru při změně MinBrightnessPercent z 15 na 50.
        var propertyOrder = new List<string?>();
        vm.Monitors[0].PropertyChanged += (_, e) =>
        {
            propertyOrder.Add(e.PropertyName);
            if (e.PropertyName == nameof(MonitorItemViewModel.MinBrightnessPercent))
            {
                vm.Monitors[0].BrightnessPercent = 50;
            }
        };

        vm.SetGammaRangeStateSilently(GammaRangeState.Locked);
        Assert.Equal(50, vm.MinBrightnessPercent);
        Assert.Equal(50, vm.Monitors[0].BrightnessPercent);
        Assert.False(vm.IsExtendedRangeToggleChecked);
        Assert.False(vm.IsPendingRestart);
        Assert.Equal(1, adjustmentCalls);
        Assert.True(
            propertyOrder.IndexOf(nameof(MonitorItemViewModel.BrightnessPercent))
                < propertyOrder.IndexOf(nameof(MonitorItemViewModel.MinBrightnessPercent)));
    }

    [Fact]
    public void CustomPresets_AddRenameUpdateDeleteRestore_WorksAndRespectsLimits()
    {
        var strings = new AppStrings(AppLanguage.English);
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName, Monitor2.DeviceName]);
        controller.SetAdjustment(Monitor1.DeviceName, new MonitorAdjustment(80, 20));
        controller.SetAdjustment(Monitor2.DeviceName, new MonitorAdjustment(60, 40));

        IReadOnlyList<Preset>? lastSnapshot = null;
        int changeCount = 0;

        using var vm = new ControlPanelViewModel(
            initialSynced: false,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { },
            strings: strings,
            onPresetsChanged: snapshot =>
            {
                changeCount++;
                lastSnapshot = snapshot;
            });

        vm.RefreshMonitors([Monitor1, Monitor2], controller.GetAdjustment);

        // Přidání nového presetu z průměru monitorů (70 % / 30 %)
        Assert.True(vm.CanAddPreset);
        vm.BeginAddPreset();
        Assert.True(vm.IsPresetEditorOpen);
        Assert.False(vm.IsEditingExistingPreset);
        Assert.Equal("70 % / 30 %", vm.PresetEditorAdjustmentPreview);

        vm.PresetEditorName = "   ";
        Assert.False(vm.CanSavePresetEditor);
        Assert.False(vm.CommitPresetEditor());
        Assert.Equal(3, vm.Presets.Count);

        vm.PresetEditorName = "  Reading  ";
        Assert.True(vm.CanSavePresetEditor);
        Assert.True(vm.CommitPresetEditor());
        Assert.False(vm.IsPresetEditorOpen);
        Assert.Equal(4, vm.Presets.Count);
        Assert.Equal("Reading", vm.Presets[3].DisplayName);
        Assert.Equal(new MonitorAdjustment(70, 30), vm.Presets[3].Preset.Adjustment);
        Assert.Equal(1, changeCount);
        Assert.Equal(4, lastSnapshot!.Count);

        // Přejmenování výchozího presetu "Day" si zachová vlastní název i po přepnutí do CZ
        vm.BeginEditPreset(vm.Presets[0].Preset);
        Assert.True(vm.IsEditingExistingPreset);
        Assert.Equal("100 % / 0 %", vm.PresetEditorAdjustmentPreview);
        vm.PresetEditorName = "Work";
        vm.PresetEditorUpdateValuesChecked = true;
        Assert.Equal("70 % / 30 %", vm.PresetEditorAdjustmentPreview);
        Assert.True(vm.CommitPresetEditor());

        strings.Language = AppLanguage.Czech;
        Assert.Equal("Work", vm.Presets[0].DisplayName);
        Assert.Equal(new MonitorAdjustment(70, 30), vm.Presets[0].Preset.Adjustment);

        // Aktualizace hodnot z aktuálního stavu bez otevírání editoru
        controller.ApplyPreset(new Preset("tmp", "Tmp", new MonitorAdjustment(55, 65)));
        vm.SyncFromController(controller.GetAdjustment, isSynced: true);
        vm.UpdatePresetToCurrent(vm.Presets[1].Preset);
        Assert.Equal(new MonitorAdjustment(55, 65), vm.Presets[1].Preset.Adjustment);
        Assert.True(vm.Presets[1].IsActive);

        // Limit max 6 presetů
        vm.BeginAddPreset();
        vm.PresetEditorName = "Extra 5";
        Assert.True(vm.CommitPresetEditor());
        vm.BeginAddPreset();
        vm.PresetEditorName = "Extra 6";
        Assert.True(vm.CommitPresetEditor());
        Assert.Equal(6, vm.Presets.Count);
        Assert.False(vm.CanAddPreset);
        vm.BeginAddPreset();
        Assert.False(vm.IsPresetEditorOpen);

        // Smazání všech presetů -> HasNoPresets
        while (vm.Presets.Count > 0)
        {
            vm.DeletePreset(vm.Presets[0].Preset);
        }

        Assert.True(vm.HasNoPresets);
        Assert.True(vm.CanAddPreset);

        // Obnova výchozích presetů
        vm.RestoreDefaultPresets();
        Assert.False(vm.HasNoPresets);
        Assert.Equal(3, vm.Presets.Count);
        Assert.Equal(["day", "evening", "night"], vm.Presets.Select(p => p.Preset.Id));
        Assert.Equal("Den", vm.Presets[0].DisplayName);
    }

    [Fact]
    public void CustomPreset_IsActive_ClampsSubFiftyPresetInLockedMode()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Monitor1.DeviceName]);
        controller.SetAdjustment(Monitor1.DeviceName, new MonitorAdjustment(50, 70));

        var deepNight = new Preset("deep-night", "Deep Night", new MonitorAdjustment(25, 70));
        using var vm = new ControlPanelViewModel(
            initialSynced: true,
            initialAlwaysOnTop: false,
            initialAutostart: false,
            onAdjustmentChanged: (_, _) => { },
            onSyncChanged: _ => { },
            onAlwaysOnTopChanged: _ => { },
            onAutostartChanged: _ => { },
            onSunArcChanged: _ => { },
            initialGammaRangeState: GammaRangeState.Locked,
            initialPresets: [deepNight]);

        vm.RefreshMonitors([Monitor1], controller.GetAdjustment);
        Assert.True(vm.Presets[0].IsActive);

        vm.SetGammaRangeStateSilently(GammaRangeState.Unlocked);
        vm.SyncFromController(controller.GetAdjustment, isSynced: true);
        Assert.False(vm.Presets[0].IsActive);

        controller.SetExtendedRangeEnabled(true);
        controller.SetAdjustment(Monitor1.DeviceName, new MonitorAdjustment(25, 70));
        vm.SyncFromController(controller.GetAdjustment, isSynced: true);
        Assert.True(vm.Presets[0].IsActive);
    }
}
