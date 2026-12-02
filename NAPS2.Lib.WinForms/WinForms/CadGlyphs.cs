using System.Drawing;
using System.Drawing.Drawing2D;
using NAPS2.Papel;

namespace NAPS2.WinForms;

/// <summary>
/// The CAD-style line icons for every action: thin square-capped strokes on a 32-unit grid, with optional dashed and
/// filled parts, the same drawing language as the opening page. A user-chosen image can replace any of them.
/// </summary>
public static class CadGlyphs
{
    // Path syntax: see CadPath (M L H V Z, relative m l h v z, O cx cy r = circle, Q cx cy r start sweep = arc with
    // an arrowhead at its end; angles in degrees, clockwise from 3 o'clock)
    private static readonly Dictionary<string, (string Solid, string Dashed, string Filled)> Glyphs = new()
    {
        ["new"] = ("M6 26V6M6 26H26M3.5 9.5L6 5.5L8.5 9.5M22.5 23.5L26.5 26L22.5 28.5", "M11 6H26V21", "M4.5 24.5h3v3h-3z"),
        ["open"] = ("M4 10H18V28H4Z M13 19L27 5 M20 5H27V12", "", ""),
        ["save"] = ("M5 19V27H27V19 M16 4V20 M10 14L16 20L22 14", "", ""),
        ["ocr"] = ("M4 10V4H10 M22 4H28V10 M28 22V28H22 M10 28H4V22 M10 10H22 M16 10V23", "", ""),
        ["clean"] = ("M6 8H26 M6 13H26 M6 18H22 M6 23H16", "M19 23H26", ""),
        ["tools"] = ("M4 6H28V26H4Z M8 12L13 16L8 20 M15 21H22", "", ""),
        ["console"] = ("M4 6H28V26H4Z M8 12L13 16L8 20 M15 21H22", "", ""),
        ["page"] = ("M8 4H20L26 10V28H8Z M20 4V10H26", "", ""),
        ["reorder"] = ("M10 27V5 M6 9L10 5L14 9 M22 5V27 M18 23L22 27L26 23", "", ""),
        ["del"] = ("M7 7L25 25 M25 7L7 25", "", ""),
        ["delete"] = ("M7 7L25 25 M25 7L7 25", "", ""),
        ["clear"] = ("M8 4H24V28H8Z M12 12L20 20 M20 12L12 20", "", ""),
        ["zoomOut"] = ("O14 14 8 M20 20L27 27 M10 14H18", "", ""),
        ["zoomIn"] = ("O14 14 8 M20 20L27 27 M10 14H18 M14 10V18", "", ""),
        ["spreads"] = ("M4 8H15V26H4Z M17 8H28V26H17Z", "", ""),
        ["settings"] = ("M5 10H27 M5 22H27", "", "M9 7h5v6h-5z M18 19h5v6h-5z"),
        ["view"] = ("M3 16L10 9H22L29 16L22 23H10Z O16 16 3.5", "", ""),
        ["draw"] = ("M6 26L8 20L22 6L26 10L12 24Z M19 9L23 13", "M6 26H18", ""),
        ["editWith"] = ("M6 9H15 M6 9V26H23V17 M13 19L27 5 M20 5H27V12", "", ""),
        ["rotLeft"] = ("Q16 17 9 320 -260", "", "M15 16h2v2h-2z"),
        ["rotRight"] = ("Q16 17 9 220 260", "", "M15 16h2v2h-2z"),
        ["customRotate"] = ("Q16 16 10 0 -130 M16 16H27", "M16 16L22.5 8.3", ""),
        ["flip"] = ("M13 8L5 24H13Z M19 8L27 24H19Z", "M16 3V29", ""),
        ["deskew"] = ("M11 4L27 8L22 28L6 24Z", "M8 6H24V26H8Z", ""),
        ["crop"] = ("M9 3V23H29 M3 9H23V29", "", ""),
        ["split"] = ("M5 6H27V26H5Z", "M16 2V30", ""),
        ["combine"] = ("M3 8H11V24H3Z M21 8H29V24H21Z M13 16H19 M16 13V19", "", ""),
        ["bw"] = ("M6 6H26V26H6Z", "", "M6 6h10v20h-10z"),
        ["cleanBw"] = ("M6 6H26V26H6Z", "M19 11H23 M19 16H23 M19 21H23", "M6 6h10v20h-10z"),
        ["margins"] = ("M5 4H27V28H5Z", "M10 9H22V23H10Z", ""),
        ["bright"] = ("O16 16 5 M16 3V7 M16 25V29 M3 16H7 M25 16H29 M7 7L10 10 M22 22L25 25 M25 7L22 10 M7 25L10 22", "", ""),
        ["hue"] = ("O12 12 6.5 O20 12 6.5 O16 19.5 6.5", "", ""),
        ["sharpen"] = ("M16 4L28 28H4Z M16 13V22", "", ""),
        ["correct"] = ("M7 4H25V28H7Z M11 17L15 21L22 11", "", ""),
        ["compress"] = ("M16 3V12 M12 8L16 12L20 8 M16 29V20 M12 24L16 20L20 24 M4 16H28", "", ""),
        ["reset"] = ("Q16 16 10 270 -300", "", "M14.5 14.5h3v3h-3z"),
        ["undo"] = ("M10 7L5 12L10 17 M5 12H21L26 17V22L21 27H12", "", ""),
        ["redo"] = ("M22 7L27 12L22 17 M27 12H11L6 17V22L11 27H20", "", ""),
        ["selectAll"] = ("", "M5 5H27V27H5Z", "M11 11h10v10h-10z"),
        ["prev"] = ("M20 6L10 16L20 26", "", ""),
        ["next"] = ("M12 6L22 16L12 26", "", ""),
        ["first"] = ("M22 6L12 16L22 26 M8 6V26", "", ""),
        ["last"] = ("M10 6L20 16L10 26 M24 6V26", "", ""),
        ["fit"] = ("M4 11V4H11 M21 4H28V11 M28 21V28H21 M11 28H4V21", "M10 10H22V22H10Z", ""),
        ["actual"] = ("M8 11L11 8V25 M21 11L24 8V25", "", "M15 12h2.4v2.4h-2.4z M15 19h2.4v2.4h-2.4z"),
        ["savePdf"] = ("M8 4H20L26 10V28H8Z M20 4V10H26 M17 13V24 M13 20L17 24L21 20", "", ""),
        ["saveImages"] = ("M4 6H28V26H4Z M4 22L12 14L18 20L22 16L28 22 O22 11 2", "", ""),
        ["goto"] = ("M5 6H27V26H5Z M10 16H22 M18 12L22 16L18 20", "", ""),
        ["print"] = ("M9 4H23V11 M5 11H27V23H5Z M9 19H23V28H9Z", "", ""),
        ["info"] = ("O16 16 12 M16 14V23", "", "M15 8.5h2v2h-2z"),
        ["copy"] = ("M10 10H26V28H10Z M6 22V4H22", "", ""),
        ["paste"] = ("M7 6H25V28H7Z M12 3H20V9H12Z", "", ""),
        ["splitSpreads"] = ("M3 8H29V24H3Z M16 5V27", "M8 4L3 8 M24 4L29 8", ""),
    };

    public static bool Has(string key) => Glyphs.ContainsKey(key);

    private static readonly Dictionary<string, Image?> CustomCache = new();

    /// <summary>The user's replacement image for this key, if any.</summary>
    public static Image? CustomIcon(string key)
    {
        if (!PapelSettings.Current.CustomIcons.TryGetValue(key, out var path) || string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        lock (CustomCache)
        {
            if (CustomCache.TryGetValue(path, out var cached)) return cached;
            Image? img = null;
            try
            {
                if (File.Exists(path))
                {
                    using var stream = File.OpenRead(path);
                    using var loaded = Image.FromStream(stream);
                    img = new Bitmap(loaded);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorException($"Could not load the icon {path}", ex);
            }
            CustomCache[path] = img;
            return img;
        }
    }

    public static void ForgetCustomIcons()
    {
        lock (CustomCache) CustomCache.Clear();
    }

    /// <summary>Whether a key can be shown as an icon (it has a glyph or a replacement image).</summary>
    public static bool CanDraw(string key) => Has(key) || CustomIcon(key) != null;

    /// <summary>Draws the key's icon (the replacement image if set, otherwise the CAD glyph) into the rectangle.</summary>
    public static void Draw(Graphics g, string key, RectangleF r, Color color)
    {
        var custom = CustomIcon(key);
        if (custom != null)
        {
            DrawImage(g, custom, r, color);
            return;
        }
        if (!Glyphs.TryGetValue(key, out var glyph)) return;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 32f, r.Height / 32f);
        // Keep the stroke about one device pixel wide (plus a soft edge), however big the icon is
        float w = Math.Max(1.2f, 32f / r.Width * 1.15f);
        using (var halo = new Pen(Color.FromArgb(60, color), w * 1.9f) { LineJoin = LineJoin.Miter })
        using (var pen = new Pen(color, w) { StartCap = LineCap.Square, EndCap = LineCap.Square, LineJoin = LineJoin.Miter })
        {
            if (glyph.Solid != "")
            {
                using var p = CadPath.Parse(glyph.Solid);
                g.DrawPath(halo, p);
                g.DrawPath(pen, p);
            }
            if (glyph.Dashed != "")
            {
                using var dashed = new Pen(color, w) { DashPattern = [3f / w, 2.2f / w] };
                using var p = CadPath.Parse(glyph.Dashed);
                g.DrawPath(dashed, p);
            }
        }
        if (glyph.Filled != "")
        {
            using var brush = new SolidBrush(color);
            using var p = CadPath.Parse(glyph.Filled);
            g.FillPath(brush, p);
        }
        g.Restore(state);
    }

    /// <summary>A replacement image, fitted into the box. On a dark box a dark-on-light image is inverted.</summary>
    private static void DrawImage(Graphics g, Image img, RectangleF r, Color color)
    {
        float scale = Math.Min(r.Width / img.Width, r.Height / img.Height);
        var dest = new RectangleF(r.X + (r.Width - img.Width * scale) / 2, r.Y + (r.Height - img.Height * scale) / 2,
            img.Width * scale, img.Height * scale);
        var old = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (color.GetBrightness() > 0.6f)
        {
            using var attrs = new System.Drawing.Imaging.ImageAttributes();
            attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(
            [
                [-1, 0, 0, 0, 0], [0, -1, 0, 0, 0], [0, 0, -1, 0, 0], [0, 0, 0, 1, 0], [1, 1, 1, 0, 1]
            ]));
            g.DrawImage(img, Rectangle.Round(dest), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attrs);
        }
        else
        {
            g.DrawImage(img, dest);
        }
        g.InterpolationMode = old;
    }

    /// <summary>The icon as a bitmap, for places that need an Image (menus, tool strips).</summary>
    public static Bitmap Render(string key, int size, Color color)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        Draw(g, key, new RectangleF(0, 0, size, size), color);
        return bmp;
    }
}
