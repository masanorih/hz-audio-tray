using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class DisplayInfoTests
{
    private static readonly RefreshRate Rate144 = new(144, 1);

    [Fact]
    public void DeviceName_DefaultsToEmpty()
    {
        Assert.Equal(string.Empty, new DisplayInfo("A", Rate144, true).DeviceName);
        Assert.Equal(string.Empty, new DisplayInfo("A", Rate144, true, null).DeviceName);
    }

    [Fact]
    public void DeviceName_KeepsGivenValue()
    {
        Assert.Equal(@"\\.\DISPLAY1", new DisplayInfo("A", Rate144, true, @"\\.\DISPLAY1").DeviceName);
    }

    [Fact]
    public void Equals_ConsidersDeviceName()
    {
        var a = new DisplayInfo("A", Rate144, true, @"\\.\DISPLAY1");
        var b = new DisplayInfo("A", Rate144, true, @"\\.\DISPLAY1");
        var c = new DisplayInfo("A", Rate144, true, @"\\.\DISPLAY2");

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals(c));
    }
}
