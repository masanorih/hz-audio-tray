using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class StatusSnapshotTests
{
    private static DisplayInfo Display(string name, uint hz, bool isPrimary) =>
        new(name, new RefreshRate(hz, 1), isPrimary);

    [Fact]
    public void Constructor_ThrowsWhenDisplaysIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new StatusSnapshot("Speakers", null!));
    }

    [Fact]
    public void Constructor_CopiesDisplays()
    {
        var displays = new List<DisplayInfo> { Display("A", 144, true) };
        var snapshot = new StatusSnapshot("Speakers", displays);

        displays.Add(Display("B", 60, false));

        Assert.Single(snapshot.Displays);
    }

    [Fact]
    public void Equals_IsTrueForSameAudioAndDisplays()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true), Display("B", 60, false)]);
        var b = new StatusSnapshot("Speakers", [Display("A", 144, true), Display("B", 60, false)]);

        Assert.True(a.Equals(b));
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_IsTrueWhenBothHaveNoAudioDevice()
    {
        var a = new StatusSnapshot(null, [Display("A", 60, true)]);
        var b = new StatusSnapshot(null, [Display("A", 60, true)]);

        Assert.True(a.Equals(b));
    }

    [Fact]
    public void Equals_IsFalseWhenAudioDeviceDiffers()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true)]);
        var b = new StatusSnapshot("Headphones", [Display("A", 144, true)]);
        var c = new StatusSnapshot(null, [Display("A", 144, true)]);

        Assert.False(a.Equals(b));
        Assert.False(a.Equals(c));
    }

    [Fact]
    public void AudioFormFactor_IsNullWhenOmitted()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 144, true)]);

        Assert.Null(snapshot.AudioFormFactor);
    }

    [Fact]
    public void AudioFormFactor_KeepsGivenValue()
    {
        var snapshot = new StatusSnapshot("Headphones", [Display("A", 144, true)], 3u);

        Assert.Equal(3u, snapshot.AudioFormFactor);
    }

    [Fact]
    public void Equals_IsTrueForSameAudioFormFactor()
    {
        var a = new StatusSnapshot("Headphones", [Display("A", 144, true)], 3u);
        var b = new StatusSnapshot("Headphones", [Display("A", 144, true)], 3u);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_IsFalseWhenAudioFormFactorDiffers()
    {
        var a = new StatusSnapshot("Realtek", [Display("A", 144, true)], 3u);
        var b = new StatusSnapshot("Realtek", [Display("A", 144, true)], 1u);
        var c = new StatusSnapshot("Realtek", [Display("A", 144, true)], null);

        Assert.False(a.Equals(b));
        Assert.False(a.Equals(c));
    }

    [Fact]
    public void Equals_IsFalseWhenRefreshRateDiffers()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true)]);
        var b = new StatusSnapshot("Speakers", [Display("A", 60, true)]);

        Assert.False(a.Equals(b));
    }

    [Fact]
    public void Equals_IsFalseWhenDisplayCountDiffers()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true)]);
        var b = new StatusSnapshot("Speakers", [Display("A", 144, true), Display("B", 60, false)]);

        Assert.False(a.Equals(b));
    }

    [Fact]
    public void Equals_IsFalseWhenPrimaryFlagDiffers()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true), Display("B", 60, false)]);
        var b = new StatusSnapshot("Speakers", [Display("A", 144, false), Display("B", 60, true)]);

        Assert.False(a.Equals(b));
    }

    [Fact]
    public void Equals_IsFalseForNull()
    {
        var a = new StatusSnapshot("Speakers", [Display("A", 144, true)]);

        Assert.False(a.Equals(null));
    }

    [Fact]
    public void PrimaryDisplay_ReturnsFlaggedDisplay()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, false), Display("B", 144, true)]);

        Assert.Equal("B", snapshot.PrimaryDisplay?.Name);
    }

    [Fact]
    public void PrimaryDisplay_FallsBackToFirstDisplay()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, false), Display("B", 144, false)]);

        Assert.Equal("A", snapshot.PrimaryDisplay?.Name);
    }

    [Fact]
    public void PrimaryDisplay_IsNullWhenNoDisplays()
    {
        var snapshot = new StatusSnapshot("Speakers", []);

        Assert.Null(snapshot.PrimaryDisplay);
    }
}
