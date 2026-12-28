using MonitorStick.Core;

namespace MonitorStick.Tests;

public class PresetCatalogTests
{
    [Fact]
    public void BuiltInPresets_HaveUseLocalizedDefaultNameEnabled()
    {
        Assert.Equal(3, BuiltInPresets.All.Count);
        Assert.All(BuiltInPresets.All, preset => Assert.True(preset.UseLocalizedDefaultName));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   \t  ", null)]
    [InlineData("  Reading  ", "Reading")]
    [InlineData("1234567890123456789012345", "12345678901234567890")]
    public void NormalizeName_TrimsRejectsEmptyAndTruncatesToMaxLength(string? raw, string? expected)
    {
        Assert.Equal(expected, PresetCatalog.NormalizeName(raw));
    }

    [Fact]
    public void CreateCustom_CreatesUniqueNonLocalizedPresetWithClampedValues()
    {
        Preset first = PresetCatalog.CreateCustom("  Cinema  ", new MonitorAdjustment(5, 140));
        Preset second = PresetCatalog.CreateCustom("Coding", new MonitorAdjustment(120, -10));

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("Cinema", first.DisplayName);
        Assert.False(first.UseLocalizedDefaultName);
        Assert.Equal(new MonitorAdjustment(15, 100), first.Adjustment);

        Assert.Equal("Coding", second.DisplayName);
        Assert.False(second.UseLocalizedDefaultName);
        Assert.Equal(new MonitorAdjustment(100, 0), second.Adjustment);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateCustom_WhenNameInvalid_ThrowsArgumentException(string invalidName)
    {
        Assert.Throws<ArgumentException>(() =>
            PresetCatalog.CreateCustom(invalidName, new MonitorAdjustment(80, 20)));
    }

    [Fact]
    public void Rename_UpdatesDisplayNameAndDisablesLocalizedDefaultName()
    {
        Preset renamed = PresetCatalog.Rename(BuiltInPresets.Day, "  Práce  ");

        Assert.Equal(BuiltInPresets.Day.Id, renamed.Id);
        Assert.Equal("Práce", renamed.DisplayName);
        Assert.False(renamed.UseLocalizedDefaultName);
        Assert.Equal(BuiltInPresets.Day.Adjustment, renamed.Adjustment);
    }

    [Fact]
    public void UpdateAdjustment_ClampsValuesAndPreservesIdentityAndLocalizationFlag()
    {
        Preset updated = PresetCatalog.UpdateAdjustment(BuiltInPresets.Evening, new MonitorAdjustment(10, 120));

        Assert.Equal(BuiltInPresets.Evening.Id, updated.Id);
        Assert.Equal(BuiltInPresets.Evening.DisplayName, updated.DisplayName);
        Assert.True(updated.UseLocalizedDefaultName);
        Assert.Equal(new MonitorAdjustment(15, 100), updated.Adjustment);
    }

    [Fact]
    public void Sanitize_FiltersInvalidDeduplicatesCapsAndClamps()
    {
        var input = new List<Preset?>
        {
            null,
            new("  ", "NoId", new MonitorAdjustment(80, 20)),
            new("empty-name", "   ", new MonitorAdjustment(80, 20)),
            new("day", "Day", new MonitorAdjustment(100, 0), UseLocalizedDefaultName: true),
            new("DAY", "Duplicate", new MonitorAdjustment(60, 20), UseLocalizedDefaultName: true),
            new("custom-1", "12345678901234567890EXTRA", new MonitorAdjustment(10, 120), UseLocalizedDefaultName: true),
            new("p3", "P3", new MonitorAdjustment(70, 10)),
            new("p4", "P4", new MonitorAdjustment(70, 10)),
            new("p5", "P5", new MonitorAdjustment(70, 10)),
            new("p6", "P6", new MonitorAdjustment(70, 10)),
            new("p7", "P7", new MonitorAdjustment(70, 10)),
        };

        List<Preset> sanitized = PresetCatalog.Sanitize(input!);

        Assert.Equal(PresetCatalog.MaxPresets, sanitized.Count);
        Assert.Equal("day", sanitized[0].Id);
        Assert.True(sanitized[0].UseLocalizedDefaultName);

        Assert.Equal("custom-1", sanitized[1].Id);
        Assert.Equal("12345678901234567890", sanitized[1].DisplayName);
        Assert.False(sanitized[1].UseLocalizedDefaultName);
        Assert.Equal(new MonitorAdjustment(15, 100), sanitized[1].Adjustment);

        Assert.Equal(["day", "custom-1", "p3", "p4", "p5", "p6"], sanitized.Select(p => p.Id));
    }

    [Theory]
    [InlineData("Work\r\nNight", "WorkNight")]
    [InlineData("Tab\tName\0End", "TabNameEnd")]
    [InlineData("Bidi\u202EName", "BidiName")]
    [InlineData("\r\n\t\0\u202E", null)]
    public void NormalizeName_StripsControlAndFormatChars(string raw, string? expected)
    {
        Assert.Equal(expected, PresetCatalog.NormalizeName(raw));
    }

    [Fact]
    public void Sanitize_CapsIdLengthAndStripsControlCharsFromId()
    {
        string oversizedId = new('a', PresetCatalog.MaxIdLength + 30);
        var input = new List<Preset>
        {
            new(oversizedId, "LongId", new MonitorAdjustment(80, 20)),
            new("bad\nid\0\u202E", "CleanId", new MonitorAdjustment(70, 30)),
            new("\r\n\0", "Dropped", new MonitorAdjustment(70, 30)),
        };

        List<Preset> sanitized = PresetCatalog.Sanitize(input);

        Assert.Equal(2, sanitized.Count);
        Assert.Equal(PresetCatalog.MaxIdLength, sanitized[0].Id.Length);
        Assert.Equal("badid", sanitized[1].Id);
    }
}
