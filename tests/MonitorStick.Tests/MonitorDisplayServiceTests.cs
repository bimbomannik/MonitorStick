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
}
