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
}
