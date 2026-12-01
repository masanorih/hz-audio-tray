using System.Globalization;
using HzAudioTray.Core;

namespace HzAudioTray.Core.Tests;

public class StatusFormatterTests
{
    private static DisplayInfo Display(string name, uint numerator, uint denominator, bool isPrimary) =>
        new(name, new RefreshRate(numerator, denominator), isPrimary);

    private static DisplayInfo Display(string name, uint hz, bool isPrimary) =>
        Display(name, hz, 1, isPrimary);

    // ---- FormatHz ----

    [Theory]
    [InlineData(144u, 1u, "144")]
    [InlineData(144000u, 1000u, "144")]
    [InlineData(59940u, 1000u, "59.94")]
    [InlineData(60000u, 1001u, "59.94")]
    [InlineData(119880u, 1000u, "119.88")]
    [InlineData(143998u, 1000u, "144")]
    [InlineData(23976u, 1000u, "23.98")]
    [InlineData(0u, 0u, "?")]
    [InlineData(60u, 0u, "?")]
    public void FormatHz_RoundsToTwoDecimalPlaces(uint numerator, uint denominator, string expected)
    {
        Assert.Equal(expected, StatusFormatter.FormatHz(new RefreshRate(numerator, denominator)));
    }

    [Fact]
    public void FormatHz_IgnoresCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Equal("59.94", StatusFormatter.FormatHz(new RefreshRate(59940, 1000)));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    // ---- IconLabel ----

    [Fact]
    public void IconLabel_RoundsPrimaryDisplayToInteger()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, false), Display("B", 59940, 1000, true)]);

        Assert.Equal("60", StatusFormatter.IconLabel(snapshot));
    }

    [Theory]
    [InlineData(143998u, 1000u, "144")]
    [InlineData(165u, 1u, "165")]
    [InlineData(59500u, 1000u, "60")]
    [InlineData(60490u, 1000u, "60")]
    public void IconLabel_RoundsHalfAwayFromZero(uint numerator, uint denominator, string expected)
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", numerator, denominator, true)]);

        Assert.Equal(expected, StatusFormatter.IconLabel(snapshot));
    }

    [Fact]
    public void IconLabel_UsesFirstDisplayWhenNoneIsPrimary()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 75, false), Display("B", 144, false)]);

        Assert.Equal("75", StatusFormatter.IconLabel(snapshot));
    }

    [Fact]
    public void IconLabel_IsQuestionMarkWhenNoDisplays()
    {
        var snapshot = new StatusSnapshot("Speakers", []);

        Assert.Equal("?", StatusFormatter.IconLabel(snapshot));
    }

    [Fact]
    public void IconLabel_IsQuestionMarkWhenPrimaryRateIsUnknown()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 0, 0, true)]);

        Assert.Equal("?", StatusFormatter.IconLabel(snapshot));
    }

    // ---- IconUnit ----

    [Fact]
    public void IconUnit_IsHzWhenPrimaryRateIsKnown()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, false), Display("B", 320, true)]);

        Assert.Equal("Hz", StatusFormatter.IconUnit(snapshot));
    }

    [Fact]
    public void IconUnit_IsEmptyWhenNoDisplays()
    {
        var snapshot = new StatusSnapshot("Speakers", []);

        Assert.Equal(string.Empty, StatusFormatter.IconUnit(snapshot));
    }

    [Fact]
    public void IconUnit_IsEmptyWhenPrimaryRateIsUnknown()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 144, false), Display("B", 0, 0, true)]);

        Assert.Equal(string.Empty, StatusFormatter.IconUnit(snapshot));
    }

    // ---- AudioIconKind ----

    [Theory]
    [InlineData(3u)] // Headphones
    [InlineData(5u)] // Headset
    public void AudioIconKind_IsHeadphonesForHeadphonesAndHeadsets(uint formFactor)
    {
        var snapshot = new StatusSnapshot("Headphones", [Display("A", 60, true)], formFactor);

        Assert.Equal(AudioOutputKind.Headphones, StatusFormatter.AudioIconKind(snapshot));
    }

    [Theory]
    [InlineData(0u)] // RemoteNetworkDevice
    [InlineData(1u)] // Speakers
    [InlineData(2u)] // LineLevel
    [InlineData(6u)] // Handset
    [InlineData(7u)] // UnknownDigitalPassthrough
    [InlineData(8u)] // SPDIF
    [InlineData(9u)] // DigitalAudioDisplayDevice (HDMI / DisplayPort)
    [InlineData(10u)] // UnknownFormFactor
    [InlineData(99u)] // 定義されていない値
    public void AudioIconKind_IsSpeakersForOtherFormFactors(uint formFactor)
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, true)], formFactor);

        Assert.Equal(AudioOutputKind.Speakers, StatusFormatter.AudioIconKind(snapshot));
    }

    [Fact]
    public void AudioIconKind_IsSpeakersWhenFormFactorIsUnknown()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60, true)], null);

        Assert.Equal(AudioOutputKind.Speakers, StatusFormatter.AudioIconKind(snapshot));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AudioIconKind_IsNoneWhenNoAudioDevice(string? audioDeviceName)
    {
        var snapshot = new StatusSnapshot(audioDeviceName, [Display("A", 60, true)], 3u);

        Assert.Equal(AudioOutputKind.None, StatusFormatter.AudioIconKind(snapshot));
    }

    // ---- BuildTooltip ----

    [Fact]
    public void BuildTooltip_ShowsAudioDeviceAndRefreshRate()
    {
        var snapshot = new StatusSnapshot("スピーカー (Realtek(R) Audio)", [Display("A", 144, true)]);

        Assert.Equal("スピーカー (Realtek(R) Audio)\n144 Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ListsPrimaryDisplayFirst()
    {
        var snapshot = new StatusSnapshot(
            "Speakers",
            [Display("A", 60, false), Display("B", 144, true), Display("C", 75, false)]);

        Assert.Equal("Speakers\n144 Hz / 60 Hz / 75 Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ShowsFractionalRate()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 60000, 1001, true)]);

        Assert.Equal("Speakers\n59.94 Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ShowsUnknownRateAsQuestionMark()
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 0, 0, true)]);

        Assert.Equal("Speakers\n? Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ShowsPlaceholderWhenNoAudioDevice()
    {
        var snapshot = new StatusSnapshot(null, [Display("A", 144, true)]);

        Assert.Equal("出力デバイスなし\n144 Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ShowsPlaceholderWhenAudioDeviceNameIsBlank()
    {
        var snapshot = new StatusSnapshot("  ", [Display("A", 144, true)]);

        Assert.Equal("出力デバイスなし\n144 Hz", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_ShowsPlaceholderWhenNoDisplays()
    {
        var snapshot = new StatusSnapshot("Speakers", []);

        Assert.Equal("Speakers\nディスプレイ情報なし", StatusFormatter.BuildTooltip(snapshot, 63));
    }

    [Fact]
    public void BuildTooltip_KeepsTextThatExactlyFitsMaxLength()
    {
        var snapshot = new StatusSnapshot("ABCD", [Display("A", 144, true)]);

        Assert.Equal("ABCD\n144 Hz", StatusFormatter.BuildTooltip(snapshot, 11));
    }

    [Fact]
    public void BuildTooltip_TruncatesLongAudioDeviceNameWithEllipsis()
    {
        var snapshot = new StatusSnapshot(new string('あ', 100), [Display("A", 144, true)]);

        var tooltip = StatusFormatter.BuildTooltip(snapshot, 63);

        Assert.Equal(new string('あ', 55) + "…\n144 Hz", tooltip);
        Assert.Equal(63, tooltip.Length);
    }

    [Fact]
    public void BuildTooltip_DoesNotSplitSurrogatePairWhenTruncating()
    {
        var snapshot = new StatusSnapshot("abc😀def", [Display("A", 60, true)]);

        Assert.Equal("abc…\n60 Hz", StatusFormatter.BuildTooltip(snapshot, 11));
    }

    [Fact]
    public void BuildTooltip_TruncatesRatesWhenAudioNameCannotFit()
    {
        var snapshot = new StatusSnapshot(
            "Speakers",
            [Display("A", 144, true), Display("B", 60, false), Display("C", 75, false)]);

        Assert.Equal("144 Hz / …", StatusFormatter.BuildTooltip(snapshot, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BuildTooltip_ThrowsWhenMaxLengthIsNotPositive(int maxLength)
    {
        var snapshot = new StatusSnapshot("Speakers", [Display("A", 144, true)]);

        Assert.Throws<ArgumentOutOfRangeException>(() => StatusFormatter.BuildTooltip(snapshot, maxLength));
    }

    // ---- AudioMenuText ----

    [Fact]
    public void AudioMenuText_ShowsDeviceName()
    {
        var snapshot = new StatusSnapshot("スピーカー", []);

        Assert.Equal("出力: スピーカー", StatusFormatter.AudioMenuText(snapshot));
    }

    [Fact]
    public void AudioMenuText_ShowsNoneWhenNoAudioDevice()
    {
        var snapshot = new StatusSnapshot(null, []);

        Assert.Equal("出力: なし", StatusFormatter.AudioMenuText(snapshot));
    }

    // ---- FormatVersion ----

    [Theory]
    [InlineData("0.1.0+dcee32f0cd57c5546d92ea22d43645e2a5684d14", "0.1.0 (dcee32f)")]
    [InlineData("1.2.3-beta.1+0123456789abcdef0123456789ABCDEF01234567", "1.2.3-beta.1 (0123456)")]
    public void FormatVersion_ShortensCommitHashInBuildMetadata(string informationalVersion, string expected)
    {
        Assert.Equal(expected, StatusFormatter.FormatVersion(informationalVersion));
    }

    [Fact]
    public void FormatVersion_KeepsOtherBuildMetadata()
    {
        Assert.Equal("1.2.3 (build.5)", StatusFormatter.FormatVersion("1.2.3+build.5"));
    }

    [Theory]
    [InlineData("0.1.0", "0.1.0")]
    [InlineData("0.1.0+", "0.1.0")]
    [InlineData(" 0.1.0 ", "0.1.0")]
    public void FormatVersion_ShowsVersionWithoutMetadataAsIs(string informationalVersion, string expected)
    {
        Assert.Equal(expected, StatusFormatter.FormatVersion(informationalVersion));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("+dcee32f")]
    public void FormatVersion_ShowsUnknownForMissingVersion(string? informationalVersion)
    {
        Assert.Equal("不明", StatusFormatter.FormatVersion(informationalVersion));
    }

    // ---- FormatResolution / FormatFrequency ----

    [Fact]
    public void FormatResolution_JoinsWidthAndHeight()
    {
        Assert.Equal("1920 x 1080", StatusFormatter.FormatResolution(new DisplayResolution(1920, 1080)));
    }

    [Fact]
    public void FormatFrequency_AppendsHz()
    {
        Assert.Equal("320 Hz", StatusFormatter.FormatFrequency(new RefreshRate(320, 1)));
    }

    [Fact]
    public void FormatFrequency_ShowsFractionalRate()
    {
        Assert.Equal("59.94 Hz", StatusFormatter.FormatFrequency(new RefreshRate(60000, 1001)));
    }

    [Fact]
    public void FormatFrequency_ShowsUnknownRate()
    {
        Assert.Equal("不明", StatusFormatter.FormatFrequency(RefreshRate.Unknown));
    }

    // ---- DisplayMenuText ----

    [Fact]
    public void DisplayMenuText_MarksPrimaryDisplay()
    {
        Assert.Equal("DELL U2720Q: 144 Hz (メイン)", StatusFormatter.DisplayMenuText(Display("DELL U2720Q", 144, true)));
    }

    [Fact]
    public void DisplayMenuText_ShowsFractionalRateForSecondaryDisplay()
    {
        Assert.Equal("LG HDR 4K: 59.94 Hz", StatusFormatter.DisplayMenuText(Display("LG HDR 4K", 60000, 1001, false)));
    }

    [Fact]
    public void DisplayMenuText_ShowsUnknownWhenRateIsUnknown()
    {
        Assert.Equal("DELL: 不明", StatusFormatter.DisplayMenuText(Display("DELL", 0, 0, false)));
    }

    [Fact]
    public void DisplayMenuText_UsesPlaceholderForBlankName()
    {
        Assert.Equal("不明なディスプレイ: 60 Hz", StatusFormatter.DisplayMenuText(Display("", 60, false)));
    }
}
