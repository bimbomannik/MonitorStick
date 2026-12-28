using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MonitorStick.Core;
using MonitorStick.Services;

namespace MonitorStick.UI;

public sealed class PresetItemViewModel : INotifyPropertyChanged
{
    private readonly AppStrings _strings;
    private bool _isActive;

    public PresetItemViewModel(Preset preset, AppStrings strings)
    {
        Preset = preset;
        _strings = strings;
    }

    public Preset Preset { get; }
    public AppStrings Strings => _strings;
    public string DisplayName => _strings.GetPresetName(Preset);
    public string TooltipText => _strings.FormatPresetTooltip(Preset);

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value)
            {
                return;
            }

            _isActive = value;
            OnPropertyChanged();
        }
    }

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(TooltipText));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class MonitorItemViewModel : INotifyPropertyChanged
{
    private readonly AppStrings _strings;
    private readonly Action<string, MonitorAdjustment> _onAdjustmentChanged;
    private int _brightnessPercent;
    private int _warmthPercent;
    private bool _isExtendedRange;
    private int _suppressNotificationDepth;

    public MonitorItemViewModel(
        MonitorInfo info,
        MonitorAdjustment initialAdjustment,
        AppStrings strings,
        Action<string, MonitorAdjustment> onAdjustmentChanged,
        bool isExtendedRange = false)
    {
        DeviceName = info.DeviceName;
        AdapterName = info.AdapterName;
        IsPrimary = info.IsPrimary;
        DisplayNumber = info.DisplayNumber;
        ModelCode = info.ModelCode;
        _strings = strings;
        _onAdjustmentChanged = onAdjustmentChanged;
        _isExtendedRange = isExtendedRange;

        var clamped = GammaRampCalculator.Clamp(initialAdjustment, _isExtendedRange);
        _brightnessPercent = clamped.BrightnessPercent;
        _warmthPercent = clamped.WarmthPercent;
    }

    public string DeviceName { get; }
    public string AdapterName { get; }
    public bool IsPrimary { get; }
    public int DisplayNumber { get; }
    public string? ModelCode { get; }

    public string FriendlyName => _strings.FormatMonitorName(IsPrimary, DisplayNumber, ModelCode);
    public string BrightnessTitle => _strings.Brightness;
    public string WarmthTitle => _strings.Warmth;
    public int MinBrightnessPercent => GammaRampCalculator.GetMinBrightnessPercent(_isExtendedRange);

    public int BrightnessPercent
    {
        get => _brightnessPercent;
        set
        {
            int clamped = Math.Clamp(value, MinBrightnessPercent, GammaRampCalculator.MaxBrightnessPercent);
            if (_brightnessPercent == clamped)
            {
                return;
            }

            _brightnessPercent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BrightnessLabel));
            NotifyChanged();
        }
    }

    public int WarmthPercent
    {
        get => _warmthPercent;
        set
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (_warmthPercent == clamped)
            {
                return;
            }

            _warmthPercent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WarmthLabel));
            NotifyChanged();
        }
    }

    public string BrightnessLabel => $"{_brightnessPercent} %";
    public string WarmthLabel => $"{_warmthPercent} %";

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(FriendlyName));
        OnPropertyChanged(nameof(BrightnessTitle));
        OnPropertyChanged(nameof(WarmthTitle));
    }

    public void SetExtendedRange(bool extendedRange)
    {
        if (_isExtendedRange == extendedRange)
        {
            return;
        }

        _suppressNotificationDepth++;
        try
        {
            _isExtendedRange = extendedRange;
            int clamped = Math.Clamp(_brightnessPercent, MinBrightnessPercent, GammaRampCalculator.MaxBrightnessPercent);
            if (_brightnessPercent != clamped)
            {
                _brightnessPercent = clamped;
                OnPropertyChanged(nameof(BrightnessPercent));
                OnPropertyChanged(nameof(BrightnessLabel));
            }

            OnPropertyChanged(nameof(MinBrightnessPercent));
        }
        finally
        {
            _suppressNotificationDepth--;
        }
    }

    public void SetSilently(MonitorAdjustment adjustment)
    {
        var clamped = GammaRampCalculator.Clamp(adjustment, _isExtendedRange);
        _suppressNotificationDepth++;
        try
        {
            if (_brightnessPercent != clamped.BrightnessPercent)
            {
                _brightnessPercent = clamped.BrightnessPercent;
                OnPropertyChanged(nameof(BrightnessPercent));
                OnPropertyChanged(nameof(BrightnessLabel));
            }

            if (_warmthPercent != clamped.WarmthPercent)
            {
                _warmthPercent = clamped.WarmthPercent;
                OnPropertyChanged(nameof(WarmthPercent));
                OnPropertyChanged(nameof(WarmthLabel));
            }
        }
        finally
        {
            _suppressNotificationDepth--;
        }
    }

    private void NotifyChanged()
    {
        if (_suppressNotificationDepth == 0)
        {
            _onAdjustmentChanged(DeviceName, new MonitorAdjustment(_brightnessPercent, _warmthPercent));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class ControlPanelViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly Action<string, MonitorAdjustment> _onAdjustmentChanged;
    private readonly Action<bool> _onSyncChanged;
    private readonly Action<bool> _onAlwaysOnTopChanged;
    private readonly Action<bool> _onAutostartChanged;
    private readonly Action<double> _onSunArcChanged;
    private readonly Action<bool>? _onExtendedRangeToggleRequested;
    private readonly Action<IReadOnlyList<Preset>>? _onPresetsChanged;

    private bool _isSynced;
    private bool _isAlwaysOnTop;
    private bool _isAutostartEnabled;
    private GammaRangeState _gammaRangeState;
    private bool _isGammaRangeBusy;
    private double _sunProgress;
    private int _suppressNotificationDepth;
    private bool _isPresetEditorOpen;
    private bool _isEditingExistingPreset;
    private string? _editingPresetId;
    private MonitorAdjustment _editingOriginalAdjustment;
    private string _presetEditorName = string.Empty;
    private bool _presetEditorUpdateValuesChecked;

    public ControlPanelViewModel(
        bool initialSynced,
        bool initialAlwaysOnTop,
        bool initialAutostart,
        Action<string, MonitorAdjustment> onAdjustmentChanged,
        Action<bool> onSyncChanged,
        Action<bool> onAlwaysOnTopChanged,
        Action<bool> onAutostartChanged,
        Action<double> onSunArcChanged,
        AppStrings? strings = null,
        GammaRangeState initialGammaRangeState = GammaRangeState.Locked,
        Action<bool>? onExtendedRangeToggleRequested = null,
        IReadOnlyList<Preset>? initialPresets = null,
        Action<IReadOnlyList<Preset>>? onPresetsChanged = null)
    {
        Strings = strings ?? new AppStrings(AppLanguage.English);
        Strings.LanguageChanged += OnLanguageChanged;

        _isSynced = initialSynced;
        _isAlwaysOnTop = initialAlwaysOnTop;
        _isAutostartEnabled = initialAutostart;
        _gammaRangeState = initialGammaRangeState;
        _onAdjustmentChanged = onAdjustmentChanged;
        _onSyncChanged = onSyncChanged;
        _onAlwaysOnTopChanged = onAlwaysOnTopChanged;
        _onAutostartChanged = onAutostartChanged;
        _onSunArcChanged = onSunArcChanged;
        _onExtendedRangeToggleRequested = onExtendedRangeToggleRequested;
        _onPresetsChanged = onPresetsChanged;

        IEnumerable<Preset> seedPresets = initialPresets is null
            ? BuiltInPresets.All
            : PresetCatalog.Sanitize(initialPresets);
        foreach (Preset preset in seedPresets)
        {
            Presets.Add(new PresetItemViewModel(preset, Strings));
        }
    }

    public AppStrings Strings { get; }

    public ObservableCollection<MonitorItemViewModel> Monitors { get; } = [];

    public ObservableCollection<PresetItemViewModel> Presets { get; } = [];

    public bool CanAddPreset => Presets.Count < PresetCatalog.MaxPresets;
    public bool HasNoPresets => Presets.Count == 0;

    public bool IsPresetEditorOpen
    {
        get => _isPresetEditorOpen;
        private set
        {
            if (_isPresetEditorOpen == value)
            {
                return;
            }

            _isPresetEditorOpen = value;
            OnPropertyChanged();
        }
    }

    public bool IsEditingExistingPreset
    {
        get => _isEditingExistingPreset;
        private set
        {
            if (_isEditingExistingPreset == value)
            {
                return;
            }

            _isEditingExistingPreset = value;
            OnPropertyChanged();
        }
    }

    public string PresetEditorName
    {
        get => _presetEditorName;
        set
        {
            string next = value ?? string.Empty;
            if (_presetEditorName == next)
            {
                return;
            }

            _presetEditorName = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanSavePresetEditor));
        }
    }

    public bool PresetEditorUpdateValuesChecked
    {
        get => _presetEditorUpdateValuesChecked;
        set
        {
            if (_presetEditorUpdateValuesChecked == value)
            {
                return;
            }

            _presetEditorUpdateValuesChecked = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
        }
    }

    public bool CanSavePresetEditor => PresetCatalog.NormalizeName(_presetEditorName) is not null;

    public string PresetEditorAdjustmentPreview
    {
        get
        {
            MonitorAdjustment preview = _isEditingExistingPreset && !_presetEditorUpdateValuesChecked
                ? _editingOriginalAdjustment
                : GetCurrentAverageAdjustment();
            return $"{preview.BrightnessPercent} % / {preview.WarmthPercent} %";
        }
    }

    public IReadOnlyList<Preset> GetPresetSnapshot() => Presets.Select(p => p.Preset).ToList();

    public void BeginAddPreset()
    {
        if (!CanAddPreset)
        {
            return;
        }

        _editingPresetId = null;
        _editingOriginalAdjustment = GetCurrentAverageAdjustment();
        IsEditingExistingPreset = false;
        PresetEditorUpdateValuesChecked = false;
        PresetEditorName = $"{Strings.PresetDefaultNewName} {Presets.Count + 1}";
        IsPresetEditorOpen = true;
        OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
    }

    public void BeginEditPreset(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        PresetItemViewModel? item = Presets.FirstOrDefault(p =>
            string.Equals(p.Preset.Id, preset.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            return;
        }

        _editingPresetId = item.Preset.Id;
        _editingOriginalAdjustment = item.Preset.Adjustment;
        IsEditingExistingPreset = true;
        PresetEditorUpdateValuesChecked = false;
        PresetEditorName = item.DisplayName;
        IsPresetEditorOpen = true;
        OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
    }

    public bool CommitPresetEditor()
    {
        if (!IsPresetEditorOpen)
        {
            return false;
        }

        string? normalizedName = PresetCatalog.NormalizeName(PresetEditorName);
        if (normalizedName is null)
        {
            return false;
        }

        if (IsEditingExistingPreset && _editingPresetId is not null)
        {
            int index = FindPresetIndex(_editingPresetId);
            if (index < 0)
            {
                CancelPresetEditor();
                return false;
            }

            Preset updated = PresetCatalog.Rename(Presets[index].Preset, normalizedName);
            if (PresetEditorUpdateValuesChecked)
            {
                updated = PresetCatalog.UpdateAdjustment(updated, GetCurrentAverageAdjustment());
            }

            Presets[index] = new PresetItemViewModel(updated, Strings);
        }
        else
        {
            if (!CanAddPreset)
            {
                CancelPresetEditor();
                return false;
            }

            Preset created = PresetCatalog.CreateCustom(normalizedName, GetCurrentAverageAdjustment());
            Presets.Add(new PresetItemViewModel(created, Strings));
        }

        CancelPresetEditor();
        NotifyPresetCollectionChanged();
        return true;
    }

    public void CancelPresetEditor()
    {
        _editingPresetId = null;
        IsPresetEditorOpen = false;
        IsEditingExistingPreset = false;
        PresetEditorUpdateValuesChecked = false;
        PresetEditorName = string.Empty;
        OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
    }

    public void UpdatePresetToCurrent(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        int index = FindPresetIndex(preset.Id);
        if (index < 0)
        {
            return;
        }

        Preset updated = PresetCatalog.UpdateAdjustment(Presets[index].Preset, GetCurrentAverageAdjustment());
        Presets[index] = new PresetItemViewModel(updated, Strings);
        if (string.Equals(_editingPresetId, updated.Id, StringComparison.OrdinalIgnoreCase))
        {
            _editingOriginalAdjustment = updated.Adjustment;
            OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
        }

        NotifyPresetCollectionChanged();
    }

    public void DeletePreset(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        int index = FindPresetIndex(preset.Id);
        if (index < 0)
        {
            return;
        }

        string removedId = Presets[index].Preset.Id;
        Presets.RemoveAt(index);
        if (string.Equals(_editingPresetId, removedId, StringComparison.OrdinalIgnoreCase))
        {
            CancelPresetEditor();
        }

        NotifyPresetCollectionChanged();
    }

    public void RestoreDefaultPresets()
    {
        CancelPresetEditor();
        Presets.Clear();
        foreach (Preset preset in BuiltInPresets.All)
        {
            Presets.Add(new PresetItemViewModel(preset, Strings));
        }

        NotifyPresetCollectionChanged();
    }

    private int FindPresetIndex(string presetId)
    {
        for (int i = 0; i < Presets.Count; i++)
        {
            if (string.Equals(Presets[i].Preset.Id, presetId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private MonitorAdjustment GetCurrentAverageAdjustment()
    {
        bool extendedActive = _gammaRangeState.IsExtendedActive();
        if (Monitors.Count == 0)
        {
            return GammaRampCalculator.Clamp(new MonitorAdjustment(100, 0), extendedActive);
        }

        int avgBrightness = (int)Math.Round(Monitors.Average(m => m.BrightnessPercent));
        int avgWarmth = (int)Math.Round(Monitors.Average(m => m.WarmthPercent));
        return GammaRampCalculator.Clamp(new MonitorAdjustment(avgBrightness, avgWarmth), extendedActive);
    }

    private void NotifyPresetCollectionChanged()
    {
        OnPropertyChanged(nameof(CanAddPreset));
        OnPropertyChanged(nameof(HasNoPresets));
        UpdatePresetActiveStates();
        _onPresetsChanged?.Invoke(GetPresetSnapshot());
    }

    private void UpdatePresetActiveStates()
    {
        if (Monitors.Count == 0)
        {
            foreach (PresetItemViewModel presetVm in Presets)
            {
                presetVm.IsActive = false;
            }

            return;
        }

        bool extendedActive = _gammaRangeState.IsExtendedActive();
        var currentAdjustments = Monitors
            .Select(m => new MonitorAdjustment(m.BrightnessPercent, m.WarmthPercent))
            .ToList();

        foreach (PresetItemViewModel presetVm in Presets)
        {
            var expected = GammaRampCalculator.Clamp(presetVm.Preset.Adjustment, extendedActive);
            presetVm.IsActive = currentAdjustments.All(a => a == expected);
        }
    }

    public double SunProgress
    {
        get => _sunProgress;
        private set
        {
            double clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(_sunProgress - clamped) < 0.0005)
            {
                return;
            }

            _sunProgress = clamped;
            OnPropertyChanged();
            SunProgressChanged?.Invoke(_sunProgress);
        }
    }

    public event Action<double>? SunProgressChanged;

    public bool IsSynced
    {
        get => _isSynced;
        set
        {
            if (_isSynced == value)
            {
                return;
            }

            _isSynced = value;
            OnPropertyChanged();
            if (_suppressNotificationDepth == 0)
            {
                _onSyncChanged(value);
            }
        }
    }

    public bool IsAlwaysOnTop
    {
        get => _isAlwaysOnTop;
        set
        {
            if (_isAlwaysOnTop == value)
            {
                return;
            }

            _isAlwaysOnTop = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PinButtonLabel));
            if (_suppressNotificationDepth == 0)
            {
                _onAlwaysOnTopChanged(value);
            }
        }
    }

    public string PinButtonLabel => _isAlwaysOnTop ? Strings.Pinned : Strings.Pin;

    public bool IsAutostartEnabled
    {
        get => _isAutostartEnabled;
        set
        {
            if (_isAutostartEnabled == value)
            {
                return;
            }

            _isAutostartEnabled = value;
            OnPropertyChanged();
            if (_suppressNotificationDepth == 0)
            {
                _onAutostartChanged(value);
            }
        }
    }

    public GammaRangeState GammaRangeState => _gammaRangeState;

    public int MinBrightnessPercent => _gammaRangeState.GetMinBrightnessPercent();

    public bool IsPendingRestart => _gammaRangeState == GammaRangeState.PendingRestart;

    public bool IsGammaRangeBusy => _isGammaRangeBusy;

    public bool IsGammaRangeToggleEnabled => !_isGammaRangeBusy;

    public bool IsExtendedRangeToggleChecked
    {
        get => _gammaRangeState is GammaRangeState.Unlocked or GammaRangeState.PendingRestart;
        set
        {
            bool current = IsExtendedRangeToggleChecked;
            if (current == value)
            {
                return;
            }

            if (_suppressNotificationDepth == 0 && !_isGammaRangeBusy)
            {
                _onExtendedRangeToggleRequested?.Invoke(value);
            }

            OnPropertyChanged();
        }
    }

    public void SetGammaRangeBusy(bool busy)
    {
        if (_isGammaRangeBusy == busy)
        {
            return;
        }

        _isGammaRangeBusy = busy;
        OnPropertyChanged(nameof(IsGammaRangeBusy));
        OnPropertyChanged(nameof(IsGammaRangeToggleEnabled));
    }

    public void SetGammaRangeStateSilently(GammaRangeState state)
    {
        _suppressNotificationDepth++;
        try
        {
            bool changed = _gammaRangeState != state;
            _gammaRangeState = state;
            bool extendedActive = state.IsExtendedActive();

            foreach (MonitorItemViewModel monitor in Monitors)
            {
                monitor.SetExtendedRange(extendedActive);
            }

            if (changed)
            {
                OnPropertyChanged(nameof(GammaRangeState));
                OnPropertyChanged(nameof(MinBrightnessPercent));
                OnPropertyChanged(nameof(IsPendingRestart));
            }

            OnPropertyChanged(nameof(IsExtendedRangeToggleChecked));
            UpdatePresetActiveStates();
            if (IsPresetEditorOpen)
            {
                OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
            }
        }
        finally
        {
            _suppressNotificationDepth--;
        }
    }

    public void UpdateSunFromArc(double progress)
    {
        double clamped = Math.Clamp(progress, 0.0, 1.0);
        SunProgress = clamped;
        _onSunArcChanged(clamped);
    }

    public void RefreshMonitors(IReadOnlyList<MonitorInfo> monitors, Func<string, MonitorAdjustment> getAdjustment)
    {
        if (HasSameMonitorList(monitors))
        {
            SyncFromController(getAdjustment, _isSynced);
            return;
        }

        Monitors.Clear();
        bool extendedActive = _gammaRangeState.IsExtendedActive();
        foreach (MonitorInfo monitor in monitors)
        {
            Monitors.Add(new MonitorItemViewModel(monitor, getAdjustment(monitor.DeviceName), Strings, _onAdjustmentChanged, extendedActive));
        }

        UpdateDerivedVisualState(getAdjustment);
    }

    public void Dispose()
    {
        Strings.LanguageChanged -= OnLanguageChanged;
    }

    private bool HasSameMonitorList(IReadOnlyList<MonitorInfo> monitors)
    {
        if (Monitors.Count != monitors.Count)
        {
            return false;
        }

        for (int i = 0; i < monitors.Count; i++)
        {
            MonitorItemViewModel existing = Monitors[i];
            MonitorInfo incoming = monitors[i];
            if (!string.Equals(existing.DeviceName, incoming.DeviceName, StringComparison.OrdinalIgnoreCase)
                || existing.IsPrimary != incoming.IsPrimary
                || existing.DisplayNumber != incoming.DisplayNumber
                || !string.Equals(existing.ModelCode, incoming.ModelCode, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public void SyncFromController(Func<string, MonitorAdjustment> getAdjustment, bool isSynced, bool updateSunProgress = true)
    {
        _suppressNotificationDepth++;
        try
        {
            if (_isSynced != isSynced)
            {
                _isSynced = isSynced;
                OnPropertyChanged(nameof(IsSynced));
            }

            foreach (MonitorItemViewModel item in Monitors)
            {
                item.SetSilently(getAdjustment(item.DeviceName));
            }

            UpdateDerivedVisualState(getAdjustment, updateSunProgress);
        }
        finally
        {
            _suppressNotificationDepth--;
        }
    }

    public void SetAutostartSilently(bool enabled)
    {
        _suppressNotificationDepth++;
        try
        {
            if (_isAutostartEnabled != enabled)
            {
                _isAutostartEnabled = enabled;
                OnPropertyChanged(nameof(IsAutostartEnabled));
            }
        }
        finally
        {
            _suppressNotificationDepth--;
        }
    }

    private void OnLanguageChanged(AppLanguage _)
    {
        OnPropertyChanged(nameof(PinButtonLabel));
        foreach (var preset in Presets)
        {
            preset.RefreshLocalizedLabels();
        }

        foreach (var monitor in Monitors)
        {
            monitor.RefreshLocalizedLabels();
        }
    }

    private void UpdateDerivedVisualState(Func<string, MonitorAdjustment> getAdjustment, bool updateSunProgress = true)
    {
        UpdatePresetActiveStates();

        if (Monitors.Count == 0)
        {
            return;
        }

        if (updateSunProgress)
        {
            double brightnessSum = 0.0;
            double warmthSum = 0.0;
            for (int i = 0; i < Monitors.Count; i++)
            {
                MonitorAdjustment adjustment = getAdjustment(Monitors[i].DeviceName);
                brightnessSum += adjustment.BrightnessPercent;
                warmthSum += adjustment.WarmthPercent;
            }

            double avgBrightness = brightnessSum / Monitors.Count;
            double avgWarmth = warmthSum / Monitors.Count;

            double brightnessSpan = 100.0 - MinBrightnessPercent;
            double brightnessFactor = (100.0 - avgBrightness) / brightnessSpan;
            double warmthFactor = avgWarmth / 75.0;
            SunProgress = Math.Clamp(0.65 * brightnessFactor + 0.35 * warmthFactor, 0.0, 1.0);
        }

        if (IsPresetEditorOpen)
        {
            OnPropertyChanged(nameof(PresetEditorAdjustmentPreview));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
