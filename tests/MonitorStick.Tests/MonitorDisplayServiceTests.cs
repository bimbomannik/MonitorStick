using MonitorStick.Core;
using MonitorStick.Services;

namespace MonitorStick.Tests;

public class MonitorDisplayServiceTests
{
    [Fact]
    public void IsFullRangeRamp_Identity_ReturnsTrue()
    {
        ushort[] identity = GammaRampCalculator.CreateIdentity();

        Assert.True(MonitorDisplayService.IsFullRangeRamp(identity));
    }

    [Fact]
    public void IsFullRangeRamp_DimmedOrWarmRamp_ReturnsFalse()
    {
        ushort[] dimmed = GammaRampCalculator.Calculate(new MonitorAdjustment(75, 40));

        Assert.False(MonitorDisplayService.IsFullRangeRamp(dimmed));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(256)]
    [InlineData(767)]
    public void IsFullRangeRamp_InvalidLength_ReturnsFalse(int length)
    {
        Assert.False(MonitorDisplayService.IsFullRangeRamp(new ushort[length]));
    }

    [Fact]
    public void IsFullRangeRamp_Null_ReturnsFalse()
    {
        Assert.False(MonitorDisplayService.IsFullRangeRamp(null));
    }

    [Fact]
    public void IsFullRangeRamp_CalibratedIccWhitepointRamp_ReturnsTrue()
    {
        var ramp = new ushort[GammaRampCalculator.TotalRampEntries];
        for (int i = 0; i < GammaRampCalculator.RampLength; i++)
        {
            double t = i / 255.0;
            ramp[i] = (ushort)Math.Round(t * 65535.0);
            ramp[GammaRampCalculator.RampLength + i] = (ushort)Math.Round(t * 63800.0);
            ramp[GammaRampCalculator.RampLength * 2 + i] = (ushort)Math.Round(t * 61000.0);
        }

        Assert.True(MonitorDisplayService.IsFullRangeRamp(ramp));
    }

    [Fact]
    public void IsFullRangeRamp_FullBrightnessWarmRamp_ReturnsFalse()
    {
        ushort[] warm = GammaRampCalculator.Calculate(new MonitorAdjustment(100, 40));

        Assert.False(MonitorDisplayService.IsFullRangeRamp(warm));
    }

    [Fact]
    public void IsFullRangeRamp_SlightlyDimmedNeutralRamp_ReturnsFalse()
    {
        ushort[] dimmed = GammaRampCalculator.Calculate(new MonitorAdjustment(90, 0));

        Assert.False(MonitorDisplayService.IsFullRangeRamp(dimmed));
    }
}
