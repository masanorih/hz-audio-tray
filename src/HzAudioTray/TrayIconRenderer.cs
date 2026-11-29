using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Microsoft.Win32;

namespace HzAudioTray;

/// <summary>
/// トレイアイコン用に、数字 (と単位) を透明背景のビットマップへ描く。
/// 単位があるときは上に数字、下に小さく単位の 2 行にする。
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

    public static Bitmap RenderBitmap(string label, string unit, int size, bool lightTaskbar)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        using var family = CreateFontFamily();
        using var brush = new SolidBrush(lightTaskbar ? LightTaskbarText : DarkTaskbarText);

        if (string.IsNullOrEmpty(unit))
        {
            var height = size * SingleLineHeightRatio;
            FillFitted(graphics, family, brush, label, new RectangleF(0, (size - height) / 2f, size, height));
        }
        else
        {
            FillFitted(graphics, family, brush, label, new RectangleF(0, 0, size, size * NumberLineHeightRatio));
            FillFitted(graphics, family, brush, unit, new RectangleF(0, size * UnitLineTopRatio, size, size * UnitLineHeightRatio));
        }

        return bitmap;
    }

    /// <summary>
    /// Icon を作って返す。呼び出し側は使い終わったら Icon.Dispose と DestroyIcon(handle) の両方を行うこと。
    /// </summary>
    public static Icon RenderIcon(string label, string unit, int size, bool lightTaskbar)
    {
        using var bitmap = RenderBitmap(label, unit, size, lightTaskbar);
        return Icon.FromHandle(bitmap.GetHicon());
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
