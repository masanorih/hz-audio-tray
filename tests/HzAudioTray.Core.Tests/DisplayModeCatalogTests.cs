using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class DisplayModeCatalogTests
{
    private static DisplayMode M(int width, int height, int frequency, int bitsPerPixel = 32, bool interlaced = false) =>
        new(width, height, frequency, bitsPerPixel, interlaced);

    private static DisplayResolution R(int width, int height) => new(width, height);

    // ---- Resolutions ----

    [Fact]
    public void Resolutions_AreDistinctAndSortedLargestFirst()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1280, 720, 60), M(1920, 1080, 60), M(1920, 1080, 144), M(1920, 1200, 60), M(1024, 768, 60), M(2560, 1440, 60)],
            M(1920, 1080, 144));

        Assert.Equal(
            [R(2560, 1440), R(1920, 1200), R(1920, 1080), R(1280, 720), R(1024, 768)],
            catalog.Resolutions);
    }

    [Fact]
    public void Resolutions_ExcludeInterlacedOnlyResolutions()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60, interlaced: true), M(1280, 720, 60)],
            M(1280, 720, 60));

        Assert.Equal([R(1280, 720)], catalog.Resolutions);
    }

    [Fact]
    public void Resolutions_ExcludeOtherColorDepths()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60), M(800, 600, 60, bitsPerPixel: 16)],
            M(1920, 1080, 60));

        Assert.Equal([R(1920, 1080)], catalog.Resolutions);
    }

    [Fact]
    public void Resolutions_ExcludeHardwareDefaultFrequencies()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 1), M(1600, 900, 0), M(1280, 720, 60)],
            M(1280, 720, 60));

        Assert.Equal([R(1280, 720)], catalog.Resolutions);
    }

    [Fact]
    public void Resolutions_IncludeCurrentResolutionEvenIfNotEnumerated()
    {
        var catalog = DisplayModeCatalog.Create([M(1280, 720, 60)], M(1920, 1080, 60));

        Assert.Equal([R(1920, 1080), R(1280, 720)], catalog.Resolutions);
    }

    [Fact]
    public void Resolutions_ContainOnlyCurrentWhenNothingIsEnumerated()
    {
        var catalog = DisplayModeCatalog.Create([], M(1920, 1080, 60));

        Assert.Equal([R(1920, 1080)], catalog.Resolutions);
    }

    [Fact]
    public void Current_IsGivenCurrentMode()
    {
        var catalog = DisplayModeCatalog.Create([M(1920, 1080, 60)], M(1920, 1080, 60));

        Assert.Equal(M(1920, 1080, 60), catalog.Current);
        Assert.Equal(R(1920, 1080), catalog.CurrentResolution);
    }

    // ---- FrequenciesForCurrentResolution ----

    [Fact]
    public void Frequencies_AreDistinctAndSortedHighestFirst()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60), M(1920, 1080, 144), M(1920, 1080, 320), M(1920, 1080, 240), M(1920, 1080, 144), M(1280, 720, 100)],
            M(1920, 1080, 320));

        Assert.Equal([320, 240, 144, 60], catalog.FrequenciesForCurrentResolution);
    }

    [Fact]
    public void Frequencies_ExcludeInterlacedAndOtherColorDepths()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60), M(1920, 1080, 50, interlaced: true), M(1920, 1080, 75, bitsPerPixel: 16)],
            M(1920, 1080, 60));

        Assert.Equal([60], catalog.FrequenciesForCurrentResolution);
    }

    [Fact]
    public void Frequencies_IncludeCurrentFrequencyEvenIfNotEnumerated()
    {
        var catalog = DisplayModeCatalog.Create([M(1920, 1080, 60)], M(1920, 1080, 75));

        Assert.Equal([75, 60], catalog.FrequenciesForCurrentResolution);
    }

    // ---- ModeForResolution ----

    [Fact]
    public void ModeForResolution_KeepsCurrentFrequencyWhenSupported()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 320), M(1920, 1080, 144), M(1920, 1080, 60), M(1280, 720, 144), M(1280, 720, 60)],
            M(1920, 1080, 144));

        Assert.Equal(M(1280, 720, 144), catalog.ModeForResolution(R(1280, 720)));
    }

    [Fact]
    public void ModeForResolution_UsesHighestFrequencyWhenCurrentIsUnsupported()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 320), M(1280, 720, 60), M(1280, 720, 144)],
            M(1920, 1080, 320));

        Assert.Equal(M(1280, 720, 144), catalog.ModeForResolution(R(1280, 720)));
    }

    [Fact]
    public void ModeForResolution_ThrowsForUnavailableResolution()
    {
        var catalog = DisplayModeCatalog.Create([M(1920, 1080, 60)], M(1920, 1080, 60));

        Assert.Throws<ArgumentException>(() => catalog.ModeForResolution(R(3840, 2160)));
    }

    // ---- ModeForFrequency ----

    [Fact]
    public void ModeForFrequency_KeepsCurrentResolution()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 320), M(1920, 1080, 144), M(1280, 720, 144)],
            M(1920, 1080, 320));

        Assert.Equal(M(1920, 1080, 144), catalog.ModeForFrequency(144));
    }

    [Fact]
    public void ModeForFrequency_ThrowsForFrequencyUnavailableAtCurrentResolution()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 320), M(1280, 720, 100)],
            M(1920, 1080, 320));

        Assert.Throws<ArgumentException>(() => catalog.ModeForFrequency(100));
    }

    // ---- 回転中のディスプレイ ----

    [Fact]
    public void Create_AlignsModesToRotatedCurrentResolution()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60), M(1920, 1080, 144), M(1280, 720, 60)],
            M(1080, 1920, 144));

        Assert.Equal([R(1080, 1920), R(720, 1280)], catalog.Resolutions);
        Assert.Equal([144, 60], catalog.FrequenciesForCurrentResolution);
        Assert.Equal(M(720, 1280, 60), catalog.ModeForResolution(R(720, 1280)));
    }

    [Fact]
    public void Create_DoesNotSwapWhenCurrentResolutionIsEnumerated()
    {
        var catalog = DisplayModeCatalog.Create(
            [M(1920, 1080, 60), M(1280, 720, 60)],
            M(1920, 1080, 60));

        Assert.Equal([R(1920, 1080), R(1280, 720)], catalog.Resolutions);
    }
}
