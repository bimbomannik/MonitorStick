using MonitorStick.Core;
using MonitorStick.Services;
using MonitorStick.UI;

namespace MonitorStick.Tests;

public class ControlPanelViewModelTests
{
    private static readonly MonitorInfo Monitor1 = new(@"\\.\DISPLAY1", "Hlavní monitor (CMN1521)", "Intel UHD", true);
    private static readonly MonitorInfo Monitor2 = new(@"\\.\DISPLAY4", "Monitor 2 (FUS07E3)", "NVIDIA RTX", false);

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
}
