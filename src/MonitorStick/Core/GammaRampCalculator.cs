namespace MonitorStick.Core;

public static class GammaRampCalculator
{
    public const int MinBrightnessPercent = 50;
    public const int ExtendedMinBrightnessPercent = 15;
    public const int MaxBrightnessPercent = 100;
    public const double MinChannelScale = 0.50;
    public const double ExtendedMinChannelScale = 0.08;
    public const int RampLength = 256;
    public const int TotalRampEntries = RampLength * 3;

    public static int GetMinBrightnessPercent(bool extendedRange) =>
        extendedRange ? ExtendedMinBrightnessPercent : MinBrightnessPercent;

    public static MonitorAdjustment Clamp(MonitorAdjustment adjustment, bool extendedRange = false) =>
        new(
            Math.Clamp(adjustment.BrightnessPercent, GetMinBrightnessPercent(extendedRange), MaxBrightnessPercent),
            Math.Clamp(adjustment.WarmthPercent, 0, 100));

    public static ushort[] Calculate(MonitorAdjustment raw, bool extendedRange = false, ushort[]? baseRamp = null)
    {
        var adjusted = Clamp(raw, extendedRange);
        bool hasValidBaseRamp = baseRamp is { Length: TotalRampEntries };

        if (hasValidBaseRamp && adjusted.BrightnessPercent == MaxBrightnessPercent && adjusted.WarmthPercent == 0)
        {
            return (ushort[])baseRamp!.Clone();
        }

        double brightness = adjusted.BrightnessPercent / 100.0;
        double warmth = adjusted.WarmthPercent / 100.0;
        double minChannelScale = extendedRange ? ExtendedMinChannelScale : MinChannelScale;

        // Per-channel spodní limit 0.50 (32768) pro standardní režim bez HKLM klíče; 0.08 při odemčeném rozsahu zachová teplý odstín i na 15 %.
        double redScale = Math.Max(minChannelScale, brightness);
        double greenScale = Math.Max(minChannelScale, brightness * (1.0 - 0.42 * warmth));
        double blueScale = Math.Max(minChannelScale, brightness * (1.0 - 0.72 * warmth));

        var ramp = new ushort[TotalRampEntries];
        if (hasValidBaseRamp)
        {
            for (int i = 0; i < RampLength; i++)
            {
                ramp[i] = ScaleRampValue(baseRamp![i], redScale);
                ramp[RampLength + i] = ScaleRampValue(baseRamp[RampLength + i], greenScale);
                ramp[RampLength * 2 + i] = ScaleRampValue(baseRamp[RampLength * 2 + i], blueScale);
            }

            return ramp;
        }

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

    private static ushort ScaleRampValue(ushort baseValue, double scale) =>
        (ushort)Math.Clamp(Math.Round(baseValue * scale), 0, 65535);
}
