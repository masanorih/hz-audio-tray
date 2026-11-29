using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class DisplayModeTests
{
    [Fact]
    public void Resolution_HasWidthAndHeight()
    {
        var mode = new DisplayMode(1920, 1080, 320, 32, false);

        Assert.Equal(new DisplayResolution(1920, 1080), mode.Resolution);
    }

    [Fact]
    public void DisplayMode_Equality_ComparesAllFields()
    {
        var a = new DisplayMode(1920, 1080, 320, 32, false);

        Assert.True(a == new DisplayMode(1920, 1080, 320, 32, false));
        Assert.Equal(a.GetHashCode(), new DisplayMode(1920, 1080, 320, 32, false).GetHashCode());
        Assert.True(a != new DisplayMode(1920, 1080, 144, 32, false));
        Assert.True(a != new DisplayMode(1280, 1080, 320, 32, false));
        Assert.True(a != new DisplayMode(1920, 720, 320, 32, false));
        Assert.True(a != new DisplayMode(1920, 1080, 320, 16, false));
        Assert.True(a != new DisplayMode(1920, 1080, 320, 32, true));
        Assert.False(a.Equals((object)"1920x1080"));
    }

    [Fact]
    public void DisplayResolution_Equality_ComparesWidthAndHeight()
    {
        var a = new DisplayResolution(1920, 1080);

        Assert.True(a == new DisplayResolution(1920, 1080));
        Assert.True(a.Equals((object)new DisplayResolution(1920, 1080)));
        Assert.Equal(a.GetHashCode(), new DisplayResolution(1920, 1080).GetHashCode());
        Assert.True(a != new DisplayResolution(1080, 1920));
    }
}
