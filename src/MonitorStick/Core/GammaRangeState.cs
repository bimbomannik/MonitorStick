namespace MonitorStick.Core;

public enum GammaRangeState
{
    Locked,
    PendingRestart,
    Unlocked,
}

public static class GammaRangeStateExtensions
{
    public static bool IsExtendedActive(this GammaRangeState state) =>
        state == GammaRangeState.Unlocked;

    public static int GetMinBrightnessPercent(this GammaRangeState state) =>
        GammaRampCalculator.GetMinBrightnessPercent(state.IsExtendedActive());
}
