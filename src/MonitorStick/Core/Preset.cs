namespace MonitorStick.Core;

public sealed record Preset(string Id, string DisplayName, MonitorAdjustment Adjustment);

public static class BuiltInPresets
{
    public static Preset Day { get; } = new("day", "Day", new MonitorAdjustment(100, 0));
    public static Preset Evening { get; } = new("evening", "Evening", new MonitorAdjustment(75, 40));
    public static Preset Night { get; } = new("night", "Night", new MonitorAdjustment(60, 40));

    public static IReadOnlyList<Preset> All { get; } = [Day, Evening, Night];
}
