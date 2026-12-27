using MonitorStick.Core;

namespace MonitorStick.Tests;

public class MonitorStateControllerTests
{
    private const string Display1 = @"\\.\DISPLAY1";
    private const string Display4 = @"\\.\DISPLAY4";

    [Fact]
    public void BuiltInPresets_ExposeExpectedValues()
    {
        Assert.Equal(3, BuiltInPresets.All.Count);
        Assert.Equal(new MonitorAdjustment(100, 0), BuiltInPresets.Day.Adjustment);
        Assert.Equal(new MonitorAdjustment(75, 40), BuiltInPresets.Evening.Adjustment);
        Assert.Equal(new MonitorAdjustment(60, 40), BuiltInPresets.Night.Adjustment);
    }

    [Fact]
    public void SetAdjustment_WhenUnsynced_UpdatesOnlyTargetAndClamps()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);

        var updated = controller.SetAdjustment(Display1, new MonitorAdjustment(10, 150));

        Assert.Single(updated);
        Assert.Equal(new MonitorAdjustment(50, 100), updated[Display1]);
        Assert.Equal(new MonitorAdjustment(50, 100), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(100, 0), controller.GetAdjustment(Display4));
    }

    [Fact]
    public void SetAdjustment_WhenSynced_UpdatesAllActiveMonitors()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);
        controller.SetSynced(true, Display1);

        var updated = controller.SetAdjustment(Display4, new MonitorAdjustment(72, 35));

        Assert.Equal(2, updated.Count);
        Assert.Equal(new MonitorAdjustment(72, 35), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(72, 35), controller.GetAdjustment(Display4));
    }

    [Fact]
    public void SetSynced_True_AlignsOtherMonitorsToSource()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);
        controller.SetAdjustment(Display1, new MonitorAdjustment(68, 25));
        controller.SetAdjustment(Display4, new MonitorAdjustment(90, 5));

        var updated = controller.SetSynced(true, Display1);

        Assert.True(controller.IsSynced);
        Assert.Equal(2, updated.Count);
        Assert.Equal(new MonitorAdjustment(68, 25), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(68, 25), controller.GetAdjustment(Display4));
    }

    [Fact]
    public void SetSynced_False_ReturnsEmptyDictionary()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);
        controller.SetSynced(true, Display1);

        var updated = controller.SetSynced(false);

        Assert.False(controller.IsSynced);
        Assert.Empty(updated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyPreset_Night_UpdatesAllActiveMonitors(bool synced)
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);
        controller.SetSynced(synced, Display1);

        var updated = controller.ApplyPreset(BuiltInPresets.Night);

        Assert.Equal(2, updated.Count);
        Assert.Equal(new MonitorAdjustment(60, 40), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(60, 40), controller.GetAdjustment(Display4));
    }

    [Fact]
    public void LoadStates_LoadsSyncAndClampsOutOfRangeValues()
    {
        var controller = new MonitorStateController();
        var saved = new Dictionary<string, MonitorAdjustment>
        {
            [Display1] = new(15, -5),
            [Display4] = new(120, 140),
        };

        controller.LoadStates(isSynced: true, saved);
        controller.RegisterMonitors([Display1, Display4]);

        Assert.True(controller.IsSynced);
        Assert.Equal(new MonitorAdjustment(50, 0), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(100, 100), controller.GetAdjustment(Display4));

        var snapshot = controller.GetSnapshot();
        Assert.Equal(new MonitorAdjustment(50, 0), snapshot[Display1]);
        Assert.Equal(new MonitorAdjustment(100, 100), snapshot[Display4]);
    }

    [Fact]
    public void RegisterMonitors_WhenSynced_AlignsNewlyConnectedMonitor()
    {
        var controller = new MonitorStateController();
        controller.LoadStates(
            isSynced: true,
            new Dictionary<string, MonitorAdjustment>
            {
                [Display1] = new(60, 40),
            });

        controller.RegisterMonitors([Display1, Display4]);

        Assert.Equal(new MonitorAdjustment(60, 40), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(60, 40), controller.GetAdjustment(Display4));
    }

    [Fact]
    public void SetExtendedRangeEnabled_AllowsDownToFifteenAndClampsBackToFiftyWhenDisabled()
    {
        var controller = new MonitorStateController();
        controller.RegisterMonitors([Display1, Display4]);

        controller.SetExtendedRangeEnabled(true);
        Assert.Equal(15, controller.MinBrightnessPercent);

        controller.SetAdjustment(Display1, new MonitorAdjustment(10, 40));
        controller.SetAdjustment(Display4, new MonitorAdjustment(70, 20));

        Assert.Equal(new MonitorAdjustment(15, 40), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(70, 20), controller.GetAdjustment(Display4));

        var clampedUpdates = controller.SetExtendedRangeEnabled(false);

        Assert.Equal(50, controller.MinBrightnessPercent);
        Assert.Single(clampedUpdates);
        Assert.Equal(new MonitorAdjustment(50, 40), clampedUpdates[Display1]);
        Assert.Equal(new MonitorAdjustment(50, 40), controller.GetAdjustment(Display1));
        Assert.Equal(new MonitorAdjustment(70, 20), controller.GetAdjustment(Display4));
    }
}
