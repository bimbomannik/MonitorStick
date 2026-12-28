using MonitorStick.Core;

namespace MonitorStick.Services;

public sealed class AppSettings
{
    public bool IsSynced { get; set; }
    public bool AlwaysOnTopWidget { get; set; }
    public double? WidgetLeft { get; set; }
    public double? WidgetTop { get; set; }
    public string? Language { get; set; }
    public DateTimeOffset? PendingGammaUnlockUtc { get; set; }
    public List<Preset>? Presets { get; set; }
    public Dictionary<string, MonitorAdjustment> Monitors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
