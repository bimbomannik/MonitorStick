using System.IO;
using MonitorStick.Core;
using MonitorStick.Services;

namespace MonitorStick.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;

    public SettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "MonitorStickTests_" + Guid.NewGuid().ToString("N"));
        _settingsPath = Path.Combine(_tempDir, "settings.json");
    }

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaults()
    {
        var store = new SettingsStore(_settingsPath);

        AppSettings settings = store.Load();

        Assert.False(settings.IsSynced);
        Assert.False(settings.AlwaysOnTopWidget);
        Assert.Null(settings.WidgetLeft);
        Assert.Null(settings.WidgetTop);
        Assert.Empty(settings.Monitors);
    }

    [Fact]
    public void Load_WhenFileCorrupted_ReturnsDefaultsWithoutThrowing()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(_settingsPath, "{ not valid json !!!");
        var store = new SettingsStore(_settingsPath);

        AppSettings settings = store.Load();

        Assert.False(settings.IsSynced);
        Assert.False(settings.AlwaysOnTopWidget);
        Assert.Empty(settings.Monitors);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsSettingsAndClampsValues()
    {
        var store = new SettingsStore(_settingsPath);
        var input = new AppSettings
        {
            IsSynced = true,
            AlwaysOnTopWidget = true,
            WidgetLeft = 120.5,
            WidgetTop = 80.25,
            Monitors = new Dictionary<string, MonitorAdjustment>
            {
                [@"\\.\DISPLAY1"] = new(15, -10),
                [@"\\.\DISPLAY4"] = new(140, 125),
            },
        };

        store.Save(input);
        AppSettings loaded = store.Load();

        Assert.True(File.Exists(_settingsPath));
        Assert.True(loaded.IsSynced);
        Assert.True(loaded.AlwaysOnTopWidget);
        Assert.Equal(120.5, loaded.WidgetLeft);
        Assert.Equal(80.25, loaded.WidgetTop);
        Assert.Equal(new MonitorAdjustment(50, 0), loaded.Monitors[@"\\.\display1"]);
        Assert.Equal(new MonitorAdjustment(100, 100), loaded.Monitors[@"\\.\DISPLAY4"]);
    }

    [Fact]
    public void SaveAndLoad_SanitizesNonFiniteWidgetCoordinates()
    {
        var store = new SettingsStore(_settingsPath);
        var input = new AppSettings
        {
            AlwaysOnTopWidget = true,
            WidgetLeft = double.NaN,
            WidgetTop = double.PositiveInfinity,
        };

        store.Save(input);
        AppSettings loaded = store.Load();

        Assert.True(loaded.AlwaysOnTopWidget);
        Assert.Null(loaded.WidgetLeft);
        Assert.Null(loaded.WidgetTop);
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("cs", "cs")]
    [InlineData(" CS ", "cs")]
    [InlineData("fr", null)]
    [InlineData("", null)]
    public void SaveAndLoad_PreservesValidLanguageAndSanitizesInvalid(string inputLanguage, string? expected)
    {
        var store = new SettingsStore(_settingsPath);
        store.Save(new AppSettings { Language = inputLanguage });

        AppSettings loaded = store.Load();

        Assert.Equal(expected, loaded.Language);
    }

    [Fact]
    public void Load_WhenRawJsonHasInvalidLanguage_SanitizesToNull()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(_settingsPath, """{ "Language": "xx", "IsSynced": true }""");
        var store = new SettingsStore(_settingsPath);

        AppSettings loaded = store.Load();

        Assert.Null(loaded.Language);
        Assert.True(loaded.IsSynced);
    }

    [Fact]
    public void SaveAndLoad_ExtendedRange_PreservesSubFiftyBrightnessAndPendingBootTime()
    {
        var store = new SettingsStore(_settingsPath);
        var bootTime = new DateTimeOffset(2026, 12, 27, 9, 30, 0, TimeSpan.Zero);
        var input = new AppSettings
        {
            PendingGammaUnlockUtc = bootTime,
            Monitors = new Dictionary<string, MonitorAdjustment>
            {
                [@"\\.\DISPLAY1"] = new(20, 45),
                [@"\\.\DISPLAY4"] = new(5, 30),
            },
        };

        store.Save(input, extendedRange: true);
        AppSettings loadedExtended = store.Load(extendedRange: true);
        AppSettings loadedLocked = store.Load(extendedRange: false);

        Assert.Equal(bootTime, loadedExtended.PendingGammaUnlockUtc);
        Assert.Equal(new MonitorAdjustment(20, 45), loadedExtended.Monitors[@"\\.\DISPLAY1"]);
        Assert.Equal(new MonitorAdjustment(15, 30), loadedExtended.Monitors[@"\\.\DISPLAY4"]);

        Assert.Equal(new MonitorAdjustment(50, 45), loadedLocked.Monitors[@"\\.\DISPLAY1"]);
        Assert.Equal(new MonitorAdjustment(50, 30), loadedLocked.Monitors[@"\\.\DISPLAY4"]);
    }

    [Fact]
    public void Load_WhenLegacyJsonOmitsPresets_LeavesPresetsNull()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(_settingsPath, """{ "IsSynced": true }""");
        var store = new SettingsStore(_settingsPath);

        AppSettings loaded = store.Load();

        Assert.True(loaded.IsSynced);
        Assert.Null(loaded.Presets);
    }

    [Fact]
    public void SaveAndLoad_WhenPresetsEmpty_PreservesEmptyList()
    {
        var store = new SettingsStore(_settingsPath);
        store.Save(new AppSettings { Presets = [] });

        AppSettings loaded = store.Load();

        Assert.NotNull(loaded.Presets);
        Assert.Empty(loaded.Presets);
    }

    [Fact]
    public void SaveAndLoad_CustomPresets_RoundTripsSubFiftyBrightnessAndSanitizes()
    {
        var store = new SettingsStore(_settingsPath);
        var input = new AppSettings
        {
            Presets =
            [
                BuiltInPresets.Day,
                new Preset("night-deep", "  Night Deep  ", new MonitorAdjustment(25, 80)),
                new Preset("NIGHT-DEEP", "Duplicate", new MonitorAdjustment(90, 10)),
                new Preset("bad", "   ", new MonitorAdjustment(70, 20)),
                new Preset("p3", "12345678901234567890EXTRA", new MonitorAdjustment(5, 130)),
                new Preset("p4", "P4", new MonitorAdjustment(70, 20)),
                new Preset("p5", "P5", new MonitorAdjustment(70, 20)),
                new Preset("p6", "P6", new MonitorAdjustment(70, 20)),
                new Preset("p7", "P7", new MonitorAdjustment(70, 20)),
            ],
        };

        store.Save(input, extendedRange: false);
        AppSettings loaded = store.Load(extendedRange: false);

        Assert.NotNull(loaded.Presets);
        Assert.Equal(PresetCatalog.MaxPresets, loaded.Presets.Count);
        Assert.Equal("day", loaded.Presets[0].Id);
        Assert.True(loaded.Presets[0].UseLocalizedDefaultName);
        Assert.Equal("night-deep", loaded.Presets[1].Id);
        Assert.Equal("Night Deep", loaded.Presets[1].DisplayName);
        Assert.Equal(new MonitorAdjustment(25, 80), loaded.Presets[1].Adjustment);
        Assert.Equal("12345678901234567890", loaded.Presets[2].DisplayName);
        Assert.Equal(new MonitorAdjustment(15, 100), loaded.Presets[2].Adjustment);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
