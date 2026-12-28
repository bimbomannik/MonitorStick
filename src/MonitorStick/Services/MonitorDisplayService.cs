using System.Runtime.InteropServices;
using MonitorStick.Core;
using MonitorStick.Interop;

namespace MonitorStick.Services;

public sealed record MonitorInfo(
    string DeviceName,
    string FriendlyName,
    string AdapterName,
    bool IsPrimary,
    int DisplayNumber = 1,
    string? ModelCode = null);

public sealed class MonitorDisplayService : IDisposable
{
    private readonly object _lock = new();
    private readonly Dictionary<string, ushort[]> _originalRamps = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<MonitorInfo> GetActiveMonitors()
    {
        var result = new List<MonitorInfo>();
        int nextSecondaryNumber = 2;

        for (uint deviceIndex = 0; ; deviceIndex++)
        {
            var adapter = new User32.DISPLAY_DEVICE
            {
                cb = (uint)Marshal.SizeOf<User32.DISPLAY_DEVICE>(),
            };

            if (!User32.EnumDisplayDevices(null, deviceIndex, ref adapter, 0))
            {
                break;
            }

            if ((adapter.StateFlags & User32.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
            {
                continue;
            }

            bool isPrimary = (adapter.StateFlags & User32.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;

            var monitor = new User32.DISPLAY_DEVICE
            {
                cb = (uint)Marshal.SizeOf<User32.DISPLAY_DEVICE>(),
            };

            string? shortCode = null;
            if (User32.EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, 0))
            {
                shortCode = ExtractMonitorCode(monitor.DeviceID);
            }

            int displayNumber = isPrimary ? 1 : nextSecondaryNumber++;
            string baseLabel = isPrimary ? "Primary monitor" : $"Monitor {displayNumber}";
            string friendlyName = string.IsNullOrWhiteSpace(shortCode)
                ? baseLabel
                : $"{baseLabel} ({shortCode})";

            result.Add(new MonitorInfo(adapter.DeviceName, friendlyName, adapter.DeviceString, isPrimary, displayNumber, shortCode));
        }

        return result;
    }

    public bool ApplyAdjustment(string deviceName, MonitorAdjustment adjustment, bool extendedRange = false)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return false;
        }

        IntPtr hdc = Gdi32.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            ushort[] originalRamp = BackupOriginalRampIfNeeded(deviceName, hdc);
            ushort[] ramp = GammaRampCalculator.Calculate(adjustment, extendedRange, originalRamp);
            if (Gdi32.SetDeviceGammaRamp(hdc, ramp))
            {
                return true;
            }

            ushort[] fallbackRamp = GammaRampCalculator.Calculate(adjustment, extendedRange);
            return Gdi32.SetDeviceGammaRamp(hdc, fallbackRamp);
        }
        finally
        {
            Gdi32.DeleteDC(hdc);
        }
    }

    public bool ApplyMany(IReadOnlyDictionary<string, MonitorAdjustment> updates, bool extendedRange = false)
    {
        ArgumentNullException.ThrowIfNull(updates);

        bool allSucceeded = true;
        foreach (var (deviceName, adjustment) in updates)
        {
            if (!ApplyAdjustment(deviceName, adjustment, extendedRange))
            {
                allSucceeded = false;
            }
        }

        return allSucceeded;
    }

    public void RestoreAll()
    {
        List<KeyValuePair<string, ushort[]>> snapshots;
        lock (_lock)
        {
            snapshots = [.. _originalRamps];
        }

        foreach (var (deviceName, originalRamp) in snapshots)
        {
            IntPtr hdc = Gdi32.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero)
            {
                continue;
            }

            try
            {
                Gdi32.SetDeviceGammaRamp(hdc, originalRamp);
            }
            finally
            {
                Gdi32.DeleteDC(hdc);
            }
        }
    }

    public void Dispose()
    {
        RestoreAll();
    }

    public static bool IsFullRangeRamp(ushort[]? ramp)
    {
        if (ramp is null || ramp.Length != GammaRampCalculator.TotalRampEntries)
        {
            return false;
        }

        ushort maxTop = Math.Max(ramp[255], Math.Max(ramp[511], ramp[767]));
        ushort minTop = Math.Min(ramp[255], Math.Min(ramp[511], ramp[767]));
        return maxTop >= 64000
            && minTop >= 55000
            && ramp[255] >= ramp[128]
            && ramp[511] >= ramp[384]
            && ramp[767] >= ramp[640];
    }

    private ushort[] BackupOriginalRampIfNeeded(string deviceName, IntPtr hdc)
    {
        lock (_lock)
        {
            if (_originalRamps.TryGetValue(deviceName, out ushort[]? existing))
            {
                return existing;
            }

            var original = new ushort[GammaRampCalculator.TotalRampEntries];
            bool ok = Gdi32.GetDeviceGammaRamp(hdc, original);

            // Pokud předchozí instance spadla a nechala ztmavenou/obarvenou rampu, obnovíme při ukončení čistou identitu.
            ushort[] saved = ok && IsFullRangeRamp(original)
                ? original
                : GammaRampCalculator.CreateIdentity();
            _originalRamps[deviceName] = saved;
            return saved;
        }
    }

    private static string? ExtractMonitorCode(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return null;
        }

        const string prefix = @"MONITOR\";
        if (!deviceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string rest = deviceId[prefix.Length..];
        int separatorIndex = rest.IndexOf('\\');
        if (separatorIndex == 0)
        {
            return null;
        }

        return separatorIndex > 0 ? rest[..separatorIndex] : rest;
    }
}
