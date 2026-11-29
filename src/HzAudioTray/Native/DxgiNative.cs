using System;
using System.Runtime.InteropServices;

namespace HzAudioTray.Native;

// DXGI の定義。表示モードのリフレッシュレートを分数 (59.94 Hz など) で取るためだけに使う。
// レイアウトは dxgi.h / dxgitype.h に合わせている。
// vtable の順序が重要なので、使わないメソッドも宣言順を崩さずに残している (引数は省略)。
// 使うメソッドより後ろのメソッドは宣言しなくても vtable の位置はずれないので省いている。

[StructLayout(LayoutKind.Sequential)]
internal struct DxgiRational
{
    public uint Numerator;
    public uint Denominator;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DxgiModeDesc
{
    public uint Width;
    public uint Height;
    public DxgiRational RefreshRate;
    public uint Format;
    public uint ScanlineOrdering;
    public uint Scaling;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DxgiRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DxgiOutputDesc
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    public string DeviceName;

    public DxgiRect DesktopCoordinates;
    public int AttachedToDesktop;
    public uint Rotation;
    public IntPtr Monitor;
}

[ComImport]
[Guid("770AAE78-F26F-4DBA-A829-253C83D1B387")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDXGIFactory1
{
    // IDXGIObject
    [PreserveSig]
    int SetPrivateData();

    [PreserveSig]
    int SetPrivateDataInterface();

    [PreserveSig]
    int GetPrivateData();

    [PreserveSig]
    int GetParent();

    // IDXGIFactory
    [PreserveSig]
    int EnumAdapters(uint index, out IDXGIAdapter? adapter);
}

[ComImport]
[Guid("2411E7E1-12AC-4CCF-BD14-9798E8534DC0")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDXGIAdapter
{
    // IDXGIObject
    [PreserveSig]
    int SetPrivateData();

    [PreserveSig]
    int SetPrivateDataInterface();

    [PreserveSig]
    int GetPrivateData();

    [PreserveSig]
    int GetParent();

    // IDXGIAdapter
    [PreserveSig]
    int EnumOutputs(uint index, out IDXGIOutput? output);
}

[ComImport]
[Guid("AE02EEDB-C735-4690-8D52-5A8DC20213AA")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDXGIOutput
{
    // IDXGIObject
    [PreserveSig]
    int SetPrivateData();

    [PreserveSig]
    int SetPrivateDataInterface();

    [PreserveSig]
    int GetPrivateData();

    [PreserveSig]
    int GetParent();

    // IDXGIOutput
    [PreserveSig]
    int GetDesc(out DxgiOutputDesc desc);

    [PreserveSig]
    int GetDisplayModeList(
        uint enumFormat,
        uint flags,
        ref uint numModes,
        [Out, MarshalAs(UnmanagedType.LPArray)] DxgiModeDesc[]? desc);
}

internal static class DxgiNative
{
    public const uint DXGI_FORMAT_R8G8B8A8_UNORM = 28;
    public const uint DXGI_FORMAT_B8G8R8A8_UNORM = 87;

    public const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
    public const int DXGI_ERROR_MORE_DATA = unchecked((int)0x887A0003);

    public static readonly Guid IID_IDXGIFactory1 = new("770AAE78-F26F-4DBA-A829-253C83D1B387");

    [DllImport("dxgi.dll", ExactSpelling = true)]
    public static extern int CreateDXGIFactory1(
        [In] ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1? factory);
}
