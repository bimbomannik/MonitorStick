using MonitorStick.Core;

namespace MonitorStick.Tests;

public class GammaRampCalculatorTests
{
    [Fact]
    public void CreateIdentity_ReturnsMonotonicNeutralRamp()
    {
        ushort[] ramp = GammaRampCalculator.CreateIdentity();

        Assert.Equal(GammaRampCalculator.TotalRampEntries, ramp.Length);
        Assert.Equal(0, ramp[0]);
        Assert.Equal(65535, ramp[255]);

        for (int i = 0; i < GammaRampCalculator.RampLength; i++)
        {
            Assert.Equal(ramp[i], ramp[GammaRampCalculator.RampLength + i]);
            Assert.Equal(ramp[i], ramp[GammaRampCalculator.RampLength * 2 + i]);

            if (i > 0)
            {
                Assert.True(ramp[i] > ramp[i - 1]);
            }
        }
    }

    [Fact]
    public void Calculate_FullBrightnessNoWarmth_MatchesIdentity()
    {
        ushort[] expected = GammaRampCalculator.CreateIdentity();
        ushort[] actual = GammaRampCalculator.Calculate(new MonitorAdjustment(100, 0));

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0, -5, 50, 0)]
    [InlineData(-10, 0, 50, 0)]
    [InlineData(15, 40, 50, 40)]
    [InlineData(49, 100, 50, 100)]
    [InlineData(120, 150, 100, 100)]
    public void Clamp_EnforcesSafeBounds(int rawBrightness, int rawWarmth, int expectedBrightness, int expectedWarmth)
    {
        var result = GammaRampCalculator.Clamp(new MonitorAdjustment(rawBrightness, rawWarmth));

        Assert.Equal(new MonitorAdjustment(expectedBrightness, expectedWarmth), result);
    }

    [Fact]
    public void Calculate_WithWarmth_AttenuatesGreenAndBlue()
    {
        ushort[] ramp = GammaRampCalculator.Calculate(new MonitorAdjustment(80, 50));

        Assert.Equal(GammaRampCalculator.TotalRampEntries, ramp.Length);
        for (int i = 1; i < GammaRampCalculator.RampLength; i++)
        {
            ushort r = ramp[i];
            ushort g = ramp[GammaRampCalculator.RampLength + i];
            ushort b = ramp[GammaRampCalculator.RampLength * 2 + i];

            Assert.True(r >= g, $"Index {i}: expected R ({r}) >= G ({g})");
            Assert.True(g > b, $"Index {i}: expected G ({g}) > B ({b})");
        }
    }

    [Theory]
    [InlineData(50, 100)]
    [InlineData(0, 100)]
    public void Calculate_ExtremeLowAndWarm_KeepsTopEndpointAtLeastHalfForWindowsGdi(int brightness, int warmth)
    {
        ushort[] ramp = GammaRampCalculator.Calculate(new MonitorAdjustment(brightness, warmth));

        Assert.True(ramp[255] >= 32768, $"R[255] was {ramp[255]}");
        Assert.True(ramp[511] >= 32768, $"G[255] was {ramp[511]}");
        Assert.True(ramp[767] >= 32768, $"B[255] was {ramp[767]}");
    }

    [Theory]
    [InlineData(0, 0, 15, 0)]
    [InlineData(-10, 50, 15, 50)]
    [InlineData(14, 100, 15, 100)]
    [InlineData(15, 40, 15, 40)]
    [InlineData(30, 60, 30, 60)]
    [InlineData(120, 150, 100, 100)]
    public void Clamp_ExtendedRange_EnforcesFifteenToHundredBounds(
        int rawBrightness,
        int rawWarmth,
        int expectedBrightness,
        int expectedWarmth)
    {
        var result = GammaRampCalculator.Clamp(new MonitorAdjustment(rawBrightness, rawWarmth), extendedRange: true);

        Assert.Equal(new MonitorAdjustment(expectedBrightness, expectedWarmth), result);
    }

    [Fact]
    public void Calculate_ExtendedRange_FifteenPercentFullWarmth_PreservesWarmOrderAboveZero()
    {
        ushort[] ramp = GammaRampCalculator.Calculate(new MonitorAdjustment(15, 100), extendedRange: true);

        ushort rTop = ramp[255];
        ushort gTop = ramp[511];
        ushort bTop = ramp[767];

        Assert.True(rTop < 32768, $"Expected extended R[255] < 32768, got {rTop}");
        Assert.True(rTop > gTop, $"Expected R[255] ({rTop}) > G[255] ({gTop})");
        Assert.True(gTop > bTop, $"Expected G[255] ({gTop}) > B[255] ({bTop})");
        Assert.True(bTop > 0, $"Expected B[255] > 0, got {bTop}");
    }

    [Fact]
    public void Calculate_ExtendedRange_FullBrightnessFullWarmth_StronglyAttenuatesBlueAndGreen()
    {
        ushort[] ramp = GammaRampCalculator.Calculate(new MonitorAdjustment(100, 100), extendedRange: true);

        ushort rTop = ramp[255];
        ushort gTop = ramp[511];
        ushort bTop = ramp[767];

        Assert.Equal(65535, rTop);
        Assert.InRange(gTop, 37800, 38200); // ~58 % (warm amber without green cast)
        Assert.InRange(bTop, 18100, 18600); // ~28 %
        Assert.True(rTop > gTop && gTop > bTop && bTop > 0);
    }

    [Theory]
    [InlineData(GammaRangeState.Locked, false, 50)]
    [InlineData(GammaRangeState.PendingRestart, false, 50)]
    [InlineData(GammaRangeState.Unlocked, true, 15)]
    public void GammaRangeStateExtensions_ReturnExpectedBounds(
        GammaRangeState state,
        bool expectedExtended,
        int expectedMinBrightness)
    {
        Assert.Equal(expectedExtended, state.IsExtendedActive());
        Assert.Equal(expectedMinBrightness, state.GetMinBrightnessPercent());
    }

    [Fact]
    public void Calculate_WithBaseRamp_FullBrightnessNoWarmth_ReturnsExactCopyOfBaseRamp()
    {
        ushort[] customRamp = CreateCustomCalibratedRamp();

        ushort[] actual = GammaRampCalculator.Calculate(
            new MonitorAdjustment(100, 0),
            extendedRange: false,
            baseRamp: customRamp);

        Assert.NotSame(customRamp, actual);
        Assert.Equal(customRamp, actual);
    }

    [Fact]
    public void Calculate_WithBaseRamp_DimmedAndWarm_ScalesBaseRampPerChannel()
    {
        ushort[] customRamp = CreateCustomCalibratedRamp();
        double redScale = 0.80;
        double greenScale = 0.80 * (1.0 - 0.42 * 0.50);
        double blueScale = Math.Max(GammaRampCalculator.MinChannelScale, 0.80 * (1.0 - 0.72 * 0.50));

        ushort[] actual = GammaRampCalculator.Calculate(
            new MonitorAdjustment(80, 50),
            extendedRange: false,
            baseRamp: customRamp);

        for (int i = 0; i < GammaRampCalculator.RampLength; i++)
        {
            ushort expectedR = (ushort)Math.Clamp(Math.Round(customRamp[i] * redScale), 0, 65535);
            ushort expectedG = (ushort)Math.Clamp(Math.Round(customRamp[GammaRampCalculator.RampLength + i] * greenScale), 0, 65535);
            ushort expectedB = (ushort)Math.Clamp(Math.Round(customRamp[GammaRampCalculator.RampLength * 2 + i] * blueScale), 0, 65535);

            Assert.Equal(expectedR, actual[i]);
            Assert.Equal(expectedG, actual[GammaRampCalculator.RampLength + i]);
            Assert.Equal(expectedB, actual[GammaRampCalculator.RampLength * 2 + i]);
        }
    }

    private static ushort[] CreateCustomCalibratedRamp()
    {
        var ramp = new ushort[GammaRampCalculator.TotalRampEntries];
        for (int i = 0; i < GammaRampCalculator.RampLength; i++)
        {
            double t = i / 255.0;
            // Non-linear gamma curve with slightly reduced blue whitepoint (61000)
            ramp[i] = (ushort)Math.Round(Math.Pow(t, 0.95) * 65535.0);
            ramp[GammaRampCalculator.RampLength + i] = (ushort)Math.Round(Math.Pow(t, 1.02) * 63800.0);
            ramp[GammaRampCalculator.RampLength * 2 + i] = (ushort)Math.Round(Math.Pow(t, 1.05) * 61000.0);
        }

        return ramp;
    }
}
