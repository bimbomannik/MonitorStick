using System.IO;
using System.Text.Json;
using MonitorStick.Core;

namespace MonitorStick.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly object _saveLock = new();
    private readonly string _filePath;

    public SettingsStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath)
            ? GetDefaultFilePath()
            : filePath;
    }

    public string FilePath => _filePath;

    public static string GetDefaultFilePath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MonitorStick",
            "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(_filePath);
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            if (parsed is null)
            {
                return new AppSettings();
            }

            parsed.WidgetLeft = SanitizeCoordinate(parsed.WidgetLeft);
            parsed.WidgetTop = SanitizeCoordinate(parsed.WidgetTop);
            parsed.Language = SanitizeLanguage(parsed.Language);
            parsed.Monitors = NormalizeMonitors(parsed.Monitors);
            return parsed;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_saveLock)
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var normalized = new AppSettings
            {
                IsSynced = settings.IsSynced,
                AlwaysOnTopWidget = settings.AlwaysOnTopWidget,
                WidgetLeft = SanitizeCoordinate(settings.WidgetLeft),
                WidgetTop = SanitizeCoordinate(settings.WidgetTop),
                Language = SanitizeLanguage(settings.Language),
                Monitors = NormalizeMonitors(settings.Monitors),
            };

            string json = JsonSerializer.Serialize(normalized, SerializerOptions);
            string tempPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }
    }

    private static double? SanitizeCoordinate(double? value) =>
        value.HasValue && double.IsFinite(value.Value) ? value : null;

    private static string? SanitizeLanguage(string? value)
    {
        AppLanguage? parsed = AppLanguageHelper.ParseCode(value);
        return parsed.HasValue ? AppLanguageHelper.ToCode(parsed.Value) : null;
    }

    private static Dictionary<string, MonitorAdjustment> NormalizeMonitors(
        Dictionary<string, MonitorAdjustment>? source)
    {
        var result = new Dictionary<string, MonitorAdjustment>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
        {
            return result;
        }

        foreach (var (deviceName, adjustment) in source)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                continue;
            }

            result[deviceName] = GammaRampCalculator.Clamp(adjustment);
        }

        return result;
    }
}
