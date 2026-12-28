using System.Globalization;

namespace MonitorStick.Core;

public sealed record Preset(
    string Id,
    string DisplayName,
    MonitorAdjustment Adjustment,
    bool UseLocalizedDefaultName = false);

public static class BuiltInPresets
{
    public static Preset Day { get; } = new("day", "Day", new MonitorAdjustment(100, 0), UseLocalizedDefaultName: true);
    public static Preset Evening { get; } = new("evening", "Evening", new MonitorAdjustment(75, 40), UseLocalizedDefaultName: true);
    public static Preset Night { get; } = new("night", "Night", new MonitorAdjustment(60, 40), UseLocalizedDefaultName: true);

    public static IReadOnlyList<Preset> All { get; } = [Day, Evening, Night];
}

public static class PresetCatalog
{
    public const int MaxPresets = 6;
    public const int MaxNameLength = 20;
    public const int MaxIdLength = 64;

    private static readonly HashSet<string> DefaultPresetIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "day",
        "evening",
        "night",
    };

    public static string? NormalizeName(string? rawName)
    {
        string cleaned = StripControlAndFormatChars(rawName ?? string.Empty).Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length <= MaxNameLength ? cleaned : cleaned[..MaxNameLength];
    }

    public static MonitorAdjustment ClampStoredAdjustment(MonitorAdjustment adjustment) =>
        GammaRampCalculator.Clamp(adjustment, extendedRange: true);

    public static Preset CreateCustom(string rawName, MonitorAdjustment adjustment)
    {
        string name = NormalizeName(rawName)
            ?? throw new ArgumentException("Preset name cannot be empty.", nameof(rawName));

        string id = $"custom-{Guid.NewGuid():N}"[..15];
        return new Preset(id, name, ClampStoredAdjustment(adjustment), UseLocalizedDefaultName: false);
    }

    public static Preset Rename(Preset existing, string rawName)
    {
        ArgumentNullException.ThrowIfNull(existing);
        string name = NormalizeName(rawName)
            ?? throw new ArgumentException("Preset name cannot be empty.", nameof(rawName));

        return existing with
        {
            DisplayName = name,
            UseLocalizedDefaultName = false,
        };
    }

    public static Preset UpdateAdjustment(Preset existing, MonitorAdjustment adjustment)
    {
        ArgumentNullException.ThrowIfNull(existing);
        return existing with
        {
            Adjustment = ClampStoredAdjustment(adjustment),
        };
    }

    public static List<Preset> Sanitize(IEnumerable<Preset>? raw)
    {
        var result = new List<Preset>();
        if (raw is null)
        {
            return result;
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Preset? item in raw)
        {
            if (result.Count >= MaxPresets)
            {
                break;
            }

            if (item is null || string.IsNullOrWhiteSpace(item.Id))
            {
                continue;
            }

            string cleanedId = StripControlAndFormatChars(item.Id).Trim();
            if (cleanedId.Length == 0)
            {
                continue;
            }

            string id = cleanedId.Length <= MaxIdLength ? cleanedId : cleanedId[..MaxIdLength];
            if (!seenIds.Add(id))
            {
                continue;
            }

            string? name = NormalizeName(item.DisplayName);
            if (name is null)
            {
                continue;
            }

            bool keepLocalizedDefault = item.UseLocalizedDefaultName && DefaultPresetIds.Contains(id);
            result.Add(new Preset(id, name, ClampStoredAdjustment(item.Adjustment), keepLocalizedDefault));
        }

        return result;
    }

    private static string StripControlAndFormatChars(string input)
    {
        if (input.Length == 0)
        {
            return string.Empty;
        }

        Span<char> buffer = input.Length <= 256 ? stackalloc char[input.Length] : new char[input.Length];
        int written = 0;
        foreach (char c in input)
        {
            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)
            {
                continue;
            }

            buffer[written++] = c;
        }

        return written == input.Length ? input : new string(buffer[..written]);
    }
}
