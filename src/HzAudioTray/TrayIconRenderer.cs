using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using HzAudioTray.Core;
using Microsoft.Win32;

namespace HzAudioTray;

/// <summary>
/// トレイアイコンを透明背景のビットマップへ描く。
/// リフレッシュレートのアイコンは、単位があるときは上に数字、下に小さく単位の 2 行にする。
/// 出力デバイスのアイコンは、スピーカーかヘッドホンの記号を描く。
/// </summary>
internal static class TrayIconRenderer
{
    // 1 行 (数字だけ) のときの文字の高さ。アイコンの高さに対する割合。
    private const float SingleLineHeightRatio = 0.82f;

    // 2 行のときの配置。上段に数字、少し空けて下段に単位を置く。
    private const float NumberLineHeightRatio = 0.58f;
    private const float UnitLineTopRatio = 0.66f;
    private const float UnitLineHeightRatio = 0.34f;

    // 横幅に収まらないときに許す横方向の圧縮率の下限。これより詰めるなら全体を縮める。
    private const float MinHorizontalSqueeze = 0.7f;

    private static readonly Color LightTaskbarText = Color.FromArgb(0x1F, 0x1F, 0x1F);
    private static readonly Color DarkTaskbarText = Color.White;

    // 出力デバイスの記号に使うフォント。Windows 11 は Segoe Fluent Icons、Windows 10 は Segoe MDL2 Assets。
    // どちらも同じ文字コードに同じ記号が入っている。
    private static readonly string[] SymbolFontNames = { "Segoe Fluent Icons", "Segoe MDL2 Assets" };
    private const string SpeakersGlyph = "\uE7F5";
    private const string HeadphonesGlyph = "\uE7F6";

    public static Bitmap RenderBitmap(string label, string unit, int size, bool lightTaskbar) =>
        Render(size, lightTaskbar, (graphics, brush) =>
        {
            if (string.IsNullOrEmpty(unit))
            {
                FillSingleLine(graphics, brush, label, size);
                return;
            }

            using var family = CreateFontFamily();
            FillFitted(graphics, family, brush, label, new RectangleF(0, 0, size, size * NumberLineHeightRatio));
            FillFitted(graphics, family, brush, unit, new RectangleF(0, size * UnitLineTopRatio, size, size * UnitLineHeightRatio));
        });

    /// <summary>
    /// Icon を作って返す。呼び出し側は使い終わったら Icon.Dispose と DestroyIcon(handle) の両方を行うこと。
    /// </summary>
    public static Icon RenderIcon(string label, string unit, int size, bool lightTaskbar)
    {
        using var bitmap = RenderBitmap(label, unit, size, lightTaskbar);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// <summary>
    /// 出力デバイスの種類を描く。デバイスがないときは "?"、記号フォントがないときは "SP" / "HP" の文字にする。
    /// </summary>
    public static Bitmap RenderAudioBitmap(AudioOutputKind kind, int size, bool lightTaskbar) =>
        Render(size, lightTaskbar, (graphics, brush) =>
        {
            (string? glyph, string fallback) = kind switch
            {
                AudioOutputKind.Speakers => (SpeakersGlyph, "SP"),
                AudioOutputKind.Headphones => (HeadphonesGlyph, "HP"),
                _ => (null, "?"),
            };

            using var symbolFamily = glyph is null ? null : TryCreateSymbolFontFamily();
            if (glyph is null || symbolFamily is null)
            {
                FillSingleLine(graphics, brush, fallback, size);
                return;
            }

            FillGlyph(graphics, symbolFamily, brush, glyph, size);
        });

    /// <summary>
    /// 出力デバイスの Icon を作って返す。呼び出し側は使い終わったら Icon.Dispose と DestroyIcon(handle) の両方を行うこと。
    /// </summary>
    public static Icon RenderAudioIcon(AudioOutputKind kind, int size, bool lightTaskbar)
    {
        using var bitmap = RenderAudioBitmap(kind, size, lightTaskbar);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static Bitmap Render(int size, bool lightTaskbar, Action<Graphics, Brush> draw)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        using var brush = new SolidBrush(lightTaskbar ? LightTaskbarText : DarkTaskbarText);
        draw(graphics, brush);
        return bitmap;
    }

    /// <summary>1 行の文字を、アイコンの高さの SingleLineHeightRatio の大きさで上下中央に塗る。</summary>
    private static void FillSingleLine(Graphics graphics, Brush brush, string text, int size)
    {
        using var family = CreateFontFamily();
        var height = size * SingleLineHeightRatio;
        FillFitted(graphics, family, brush, text, new RectangleF(0, (size - height) / 2f, size, height));
    }

    /// <summary>
    /// 記号フォントの字形を、em をアイコンの一辺に合わせて中央に塗る。
    /// 記号フォントは 16 px の格子に合わせて作られているので、拡大縮小はせず、位置を整数ピクセルに揃えて線をにじませない。
    /// </summary>
    private static void FillGlyph(Graphics graphics, FontFamily family, Brush brush, string glyph, int size)
    {
        using var path = new GraphicsPath();
        path.AddString(glyph, family, (int)FontStyle.Regular, size, PointF.Empty, StringFormat.GenericTypographic);

        var bounds = path.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        using (var matrix = new Matrix())
        {
            matrix.Translate(
                (float)Math.Round((size - bounds.Width) / 2f - bounds.X),
                (float)Math.Round((size - bounds.Height) / 2f - bounds.Y));
            path.Transform(matrix);
        }

        graphics.FillPath(brush, path);
    }

    /// <summary>
    /// 文字の輪郭を box の高さいっぱいに拡大し、横にはみ出すぶんだけ横方向を詰めて、box の中央に塗る。
    /// </summary>
    private static void FillFitted(Graphics graphics, FontFamily family, Brush brush, string text, RectangleF box)
    {
        using var path = new GraphicsPath();
        path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);

        var bounds = path.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var scaleY = box.Height / bounds.Height;
        var scaleX = Math.Min(scaleY, box.Width / bounds.Width);
        if (scaleX < scaleY * MinHorizontalSqueeze)
        {
            scaleY = scaleX / MinHorizontalSqueeze;
        }

        var offsetX = box.X + (box.Width - bounds.Width * scaleX) / 2f;
        var offsetY = box.Y + (box.Height - bounds.Height * scaleY) / 2f;

        using (var matrix = new Matrix())
        {
            // Prepend 順なので、最後に書いた平行移動から順に適用される。
            matrix.Translate(offsetX, offsetY);
            matrix.Scale(scaleX, scaleY);
            matrix.Translate(-bounds.X, -bounds.Y);
            path.Transform(matrix);
        }

        graphics.FillPath(brush, path);
    }

    /// <summary>タスクバーがライトテーマかどうか (Windows の「既定のモード」)。</summary>
    public static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static FontFamily? TryCreateSymbolFontFamily()
    {
        foreach (var name in SymbolFontNames)
        {
            try
            {
                return new FontFamily(name);
            }
            catch (ArgumentException)
            {
                // インストールされていなければ次の候補を試す。
            }
        }

        return null;
    }

    private static FontFamily CreateFontFamily()
    {
        try
        {
            return new FontFamily("Segoe UI");
        }
        catch (ArgumentException)
        {
            return FontFamily.GenericSansSerif;
        }
    }
}
