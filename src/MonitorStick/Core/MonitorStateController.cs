namespace MonitorStick.Core;

public sealed class MonitorStateController
{
    private readonly List<string> _activeMonitors = [];
    private readonly Dictionary<string, MonitorAdjustment> _states = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> ActiveMonitors => _activeMonitors;

    public bool IsSynced { get; private set; }

    public bool IsExtendedRangeEnabled { get; private set; }

    public int MinBrightnessPercent => GammaRampCalculator.GetMinBrightnessPercent(IsExtendedRangeEnabled);

    public IReadOnlyDictionary<string, MonitorAdjustment> SetExtendedRangeEnabled(bool enabled)
    {
        IsExtendedRangeEnabled = enabled;
        var updated = new Dictionary<string, MonitorAdjustment>(StringComparer.OrdinalIgnoreCase);

        foreach (string key in _states.Keys.ToList())
        {
            MonitorAdjustment current = _states[key];
            MonitorAdjustment clamped = GammaRampCalculator.Clamp(current, IsExtendedRangeEnabled);
            if (clamped != current)
            {
                _states[key] = clamped;
                if (_activeMonitors.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    updated[key] = clamped;
                }
            }
        }

        return updated;
    }

    public void RegisterMonitors(IEnumerable<string> deviceNames)
    {
        ArgumentNullException.ThrowIfNull(deviceNames);

        _activeMonitors.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newlyAdded = new List<string>();
        string? existingReference = null;

        foreach (string rawName in deviceNames)
        {
            if (string.IsNullOrWhiteSpace(rawName) || !seen.Add(rawName))
            {
                continue;
            }

            _activeMonitors.Add(rawName);
            if (_states.ContainsKey(rawName))
            {
                existingReference ??= rawName;
            }
            else
            {
                _states[rawName] = BuiltInPresets.Day.Adjustment;
                newlyAdded.Add(rawName);
            }
        }

        if (IsSynced && newlyAdded.Count > 0 && _activeMonitors.Count > 1)
        {
            string referenceDevice = existingReference ?? _activeMonitors[0];
            var target = GammaRampCalculator.Clamp(GetAdjustment(referenceDevice), IsExtendedRangeEnabled);
            foreach (string added in newlyAdded)
            {
                _states[added] = target;
            }
        }
    }

    public MonitorAdjustment GetAdjustment(string deviceName) =>
        _states.TryGetValue(deviceName, out var adjustment)
            ? adjustment
            : BuiltInPresets.Day.Adjustment;

    public IReadOnlyDictionary<string, MonitorAdjustment> SetAdjustment(string deviceName, MonitorAdjustment raw)
    {
        var clamped = GammaRampCalculator.Clamp(raw, IsExtendedRangeEnabled);
        var updated = new Dictionary<string, MonitorAdjustment>(StringComparer.OrdinalIgnoreCase);

        if (!IsSynced)
        {
            _states[deviceName] = clamped;
            updated[deviceName] = clamped;
            return updated;
        }

        if (_activeMonitors.Count == 0)
        {
            _states[deviceName] = clamped;
            updated[deviceName] = clamped;
            return updated;
        }

        foreach (string monitor in _activeMonitors)
        {
            _states[monitor] = clamped;
            updated[monitor] = clamped;
        }

        if (!updated.ContainsKey(deviceName))
        {
            _states[deviceName] = clamped;
            updated[deviceName] = clamped;
        }

        return updated;
    }

    public IReadOnlyDictionary<string, MonitorAdjustment> SetSynced(bool synced, string? sourceDeviceName = null)
    {
        IsSynced = synced;
        var updated = new Dictionary<string, MonitorAdjustment>(StringComparer.OrdinalIgnoreCase);

        if (!synced || _activeMonitors.Count == 0)
        {
            return updated;
        }

        string referenceDevice = !string.IsNullOrWhiteSpace(sourceDeviceName)
            ? sourceDeviceName
            : _activeMonitors[0];

        var target = GammaRampCalculator.Clamp(GetAdjustment(referenceDevice), IsExtendedRangeEnabled);
        foreach (string monitor in _activeMonitors)
        {
            _states[monitor] = target;
            updated[monitor] = target;
        }

        return updated;
    }

    public IReadOnlyDictionary<string, MonitorAdjustment> ApplyPreset(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);

        var clamped = GammaRampCalculator.Clamp(preset.Adjustment, IsExtendedRangeEnabled);
        var updated = new Dictionary<string, MonitorAdjustment>(StringComparer.OrdinalIgnoreCase);

        foreach (string monitor in _activeMonitors)
        {
            _states[monitor] = clamped;
            updated[monitor] = clamped;
        }

        return updated;
    }

    public void LoadStates(bool isSynced, IReadOnlyDictionary<string, MonitorAdjustment> savedStates)
    {
        ArgumentNullException.ThrowIfNull(savedStates);

        IsSynced = isSynced;
        foreach (var (deviceName, adjustment) in savedStates)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                continue;
            }

            _states[deviceName] = GammaRampCalculator.Clamp(adjustment, IsExtendedRangeEnabled);
        }
    }

    public IReadOnlyDictionary<string, MonitorAdjustment> GetSnapshot() =>
        new Dictionary<string, MonitorAdjustment>(_states, StringComparer.OrdinalIgnoreCase);
}
