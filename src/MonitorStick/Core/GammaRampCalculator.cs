namespace MonitorStick.Core;

public static class GammaRampCalculator
{
    public const int MinBrightnessPercent = 50;
    public const int MaxBrightnessPercent = 100;
    public const double MinChannelScale = 0.50;
    public const int RampLength = 256;
    public const int TotalRampEntries = RampLength * 3;

    public static MonitorAdjustment Clamp(MonitorAdjustment adjustment) =>
        new(
            Math.Clamp(adjustment.BrightnessPercent, MinBrightnessPercent, MaxBrightnessPercent),
            Math.Clamp(adjustment.WarmthPercent, 0, 100));

    public static ushort[] Calculate(MonitorAdjustment raw)
    {
        var adjusted = Clamp(raw);
        double brightness = adjusted.BrightnessPercent / 100.0;
        double warmth = adjusted.WarmthPercent / 100.0;

        // Per-channel spodní limit 0.50 (32768) zajišťuje, že Windows SetDeviceGammaRamp rampu přijme i bez HKLM klíče.
        double redScale = Math.Max(MinChannelScale, brightness);
        double greenScale = Math.Max(MinChannelScale, brightness * (1.0 - 0.18 * warmth));
        double blueScale = Math.Max(MinChannelScale, brightness * (1.0 - 0.45 * warmth));

        var ramp = new ushort[TotalRampEntries];
        for (int i = 0; i < RampLength; i++)
        {
            double normalized = i / 255.0;
            ramp[i] = ToRampValue(normalized * redScale);
            ramp[RampLength + i] = ToRampValue(normalized * greenScale);
            ramp[RampLength * 2 + i] = ToRampValue(normalized * blueScale);
        }

        return ramp;
    }

    public static ushort[] CreateIdentity()
    {
        var ramp = new ushort[TotalRampEntries];
        for (int i = 0; i < RampLength; i++)
        {
            ushort value = (ushort)(i * 257);
            ramp[i] = value;
            ramp[RampLength + i] = value;
            ramp[RampLength * 2 + i] = value;
        }

        return ramp;
    }

    private static ushort ToRampValue(double value) =>
        (ushort)Math.Clamp(Math.Round(value * 65535.0), 0, 65535);
}
