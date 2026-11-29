using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class RefreshRateTests
{
    [Fact]
    public void Hz_IsNumeratorDividedByDenominator()
    {
        Assert.Equal(144.0, new RefreshRate(144000, 1000).Hz, 6);
        Assert.Equal(59.94006, new RefreshRate(60000, 1001).Hz, 5);
    }

    [Theory]
    [InlineData(60u, 1u, true)]
    [InlineData(60u, 0u, false)]
    [InlineData(0u, 1u, false)]
    [InlineData(0u, 0u, false)]
    public void IsKnown_RequiresNonZeroNumeratorAndDenominator(uint numerator, uint denominator, bool expected)
    {
        Assert.Equal(expected, new RefreshRate(numerator, denominator).IsKnown);
    }

    [Fact]
    public void Hz_IsZeroWhenUnknown()
    {
        Assert.Equal(0.0, new RefreshRate(60, 0).Hz);
        Assert.Equal(0.0, RefreshRate.Unknown.Hz);
    }

    [Fact]
    public void Equality_ComparesNumeratorAndDenominator()
    {
        var a = new RefreshRate(144000, 1000);
        var b = new RefreshRate(144000, 1000);
        var c = new RefreshRate(60000, 1001);

        Assert.True(a == b);
        Assert.True(a.Equals(b));
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a != c);
        Assert.False(a.Equals(c));
    }
}
