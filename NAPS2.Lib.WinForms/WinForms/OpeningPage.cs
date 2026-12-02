using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>
/// The opening page: the hand-lettered PAPEL notebook cover filling the window, with NEW and OPEN as two joined
/// square boxes in Open Gorton to the left of the lettering.
/// </summary>
public class OpeningPage : Control
{
    // Where the boxes sit on the cover image, as fractions of the image (from the 1120×800 design)
    private const float BOX_LEFT = 116f / 1120f;
    private const float BOX_TOP = 423f / 800f;
    private const float BOX_SIZE = 96f / 800f;

    // CAD-style glyphs on a 32-unit grid: solid, dashed, filled
    private static readonly (string Solid, string Dashed, string Filled) NewIcon =
        ("M6 26V6M6 26H26M3.5 9.5L6 5.5L8.5 9.5M22.5 23.5L26.5 26L22.5 28.5", "M11 6H26V21", "M4.5 24.5h3v3h-3z");
    private static readonly (string Solid, string Dashed, string Filled) OpenIcon =
        ("M4 10H18V28H4Z M13 19L27 5 M20 5H27V12", "", "");

    private static readonly Lazy<Image?> CoverImage = new(LoadCover);

    private Font? _font;
    private float _fontPx;
    private int _hover = -1;
    private Rectangle[] _boxes = [Rectangle.Empty, Rectangle.Empty];

    public OpeningPage()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Blanco.Cover;
        Dock = System.Windows.Forms.DockStyle.Fill;
        TabStop = true;
    }

    public event EventHandler? NewClick;
    public event EventHandler? OpenClick;

    private static Image? LoadCover()
    {
        try
        {
            using var stream = typeof(OpeningPage).Assembly.GetManifestResourceStream("papel.opening-cover.jpg");
            return stream == null ? null : new Bitmap(stream);
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not load the opening cover", ex);
            return null;
        }
    }

    /// <summary>The cover scaled to fill the control (cropping the overflow), centred.</summary>
    private RectangleF ImageRect()
    {
        var img = CoverImage.Value;
        if (img == null) return new RectangleF(0, 0, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
        float scale = Math.Max(ClientSize.Width / (float) img.Width, ClientSize.Height / (float) img.Height);
        float w = img.Width * scale, h = img.Height * scale;
        return new RectangleF((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
    }

    private void LayoutBoxes()
    {
        var r = ImageRect();
        int size = (int) Math.Round(Math.Max(72 * DeviceDpi / 96f, r.Height * BOX_SIZE));
        int x = (int) Math.Round(r.X + r.Width * BOX_LEFT);
        int y = (int) Math.Round(r.Y + r.Height * BOX_TOP);
        // Keep the boxes on screen if the window is narrow
        x = Math.Clamp(x, 8, Math.Max(8, ClientSize.Width - 2 * size - 8));
        y = Math.Clamp(y, 8, Math.Max(8, ClientSize.Height - size - 8));
        _boxes = [new Rectangle(x, y, size, size), new Rectangle(x + size - 1, y, size, size)];
        float px = size * 13f / 96f;
        if (_font == null || Math.Abs(px - _fontPx) > 0.25f)
        {
            _font?.Dispose();
            _fontPx = px;
            _font = Blanco.FontOf(Blanco.GORTON_FAMILY, px * 72f / DeviceDpi);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        LayoutBoxes();
        var img = CoverImage.Value;
        if (img != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, ImageRect());
        }
        string[] labels = ["NEW", "OPEN"];
        var icons = new[] { NewIcon, OpenIcon };
        for (int i = 0; i < 2; i++)
        {
            var box = _boxes[i];
            bool dark = i == _hover;
            if (dark)
            {
                using var fill = new SolidBrush(Blanco.Ink);
                g.FillRectangle(fill, box);
            }
            var fore = dark ? Color.White : Blanco.Ink;
            float iconSize = box.Width * 30f / 96f;
            // 0.16em letter spacing, as in the design
            float tracking = _fontPx * 0.16f;
            var widths = labels[i].Select(ch =>
                (float) TextRenderer.MeasureText(g, ch.ToString(), _font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width).ToArray();
            float textW = widths.Sum() + tracking * (widths.Length - 1);
            int textH = TextRenderer.MeasureText(labels[i], _font).Height;
            float gap = box.Width * 10f / 96f;
            float total = iconSize + gap + textH;
            float top = box.Y + (box.Height - total) / 2;
            DrawIcon(g, icons[i], new RectangleF(box.X + (box.Width - iconSize) / 2, top, iconSize, iconSize), fore);
            float tx = box.X + (box.Width - textW) / 2;
            for (int c = 0; c < labels[i].Length; c++)
            {
                TextRenderer.DrawText(g, labels[i][c].ToString(), _font,
                    new Point((int) Math.Round(tx), (int) (top + iconSize + gap)), fore,
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                tx += widths[c] + tracking;
            }
        }
        // The two boxes share their middle edge
        var outer = Rectangle.Union(_boxes[0], _boxes[1]);
        Blanco.SoftLine(g, Blanco.Ink, outer.Left + 0.5f, outer.Top + 0.5f, outer.Right - 0.5f, outer.Top + 0.5f);
        Blanco.SoftLine(g, Blanco.Ink, outer.Left + 0.5f, outer.Bottom - 0.5f, outer.Right - 0.5f, outer.Bottom - 0.5f);
        Blanco.SoftLine(g, Blanco.Ink, outer.Left + 0.5f, outer.Top, outer.Left + 0.5f, outer.Bottom);
        Blanco.SoftLine(g, Blanco.Ink, outer.Right - 0.5f, outer.Top, outer.Right - 0.5f, outer.Bottom);
        Blanco.SoftLine(g, Blanco.Ink, _boxes[1].Left + 0.5f, outer.Top, _boxes[1].Left + 0.5f, outer.Bottom);
    }

    private static void DrawIcon(Graphics g, (string Solid, string Dashed, string Filled) icon, RectangleF r,
        Color color)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 32f, r.Height / 32f);
        float w = 1.2f;
        using var pen = new Pen(color, w) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        using (var p = CadPath.Parse(icon.Solid)) g.DrawPath(pen, p);
        if (icon.Dashed != "")
        {
            using var dashed = new Pen(color, w) { DashPattern = [3f / w, 2.2f / w] };
            using var p = CadPath.Parse(icon.Dashed);
            g.DrawPath(dashed, p);
        }
        if (icon.Filled != "")
        {
            using var brush = new SolidBrush(color);
            using var p = CadPath.Parse(icon.Filled);
            g.FillPath(brush, p);
        }
        g.Restore(state);
    }

    private int HitTest(Point p) => _boxes[0].Contains(p) ? 0 : _boxes[1].Contains(p) ? 1 : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = HitTest(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i != _hover)
        {
            _hover = i;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        switch (HitTest(e.Location))
        {
            case 0: NewClick?.Invoke(this, EventArgs.Empty); break;
            case 1: OpenClick?.Invoke(this, EventArgs.Empty); break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _font?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Reads the small subset of SVG path syntax the CAD glyphs use (M L H V Z, and relative h v z).</summary>
internal static class CadPath
{
    public static GraphicsPath Parse(string d)
    {
        var path = new GraphicsPath();
        var tokens = Regex.Matches(d, @"[A-Za-z]|-?\d*\.?\d+").Select(m => m.Value).ToList();
        float x = 0, y = 0, startX = 0, startY = 0;
        char cmd = 'M';
        int i = 0;
        float Next() => float.Parse(tokens[i++], CultureInfo.InvariantCulture);
        while (i < tokens.Count)
        {
            if (char.IsLetter(tokens[i][0])) cmd = tokens[i++][0];
            switch (cmd)
            {
                case 'M':
                    x = Next(); y = Next(); startX = x; startY = y;
                    path.StartFigure();
                    cmd = 'L';
                    break;
                case 'L':
                {
                    float nx = Next(), ny = Next();
                    path.AddLine(x, y, nx, ny);
                    x = nx; y = ny;
                    break;
                }
                case 'H': { float nx = Next(); path.AddLine(x, y, nx, y); x = nx; break; }
                case 'V': { float ny = Next(); path.AddLine(x, y, x, ny); y = ny; break; }
                case 'h': { float nx = x + Next(); path.AddLine(x, y, nx, y); x = nx; break; }
                case 'v': { float ny = y + Next(); path.AddLine(x, y, x, ny); y = ny; break; }
                case 'm':
                    x += Next(); y += Next(); startX = x; startY = y;
                    path.StartFigure();
                    cmd = 'l';
                    break;
                case 'l':
                {
                    float nx = x + Next(), ny = y + Next();
                    path.AddLine(x, y, nx, ny);
                    x = nx; y = ny;
                    break;
                }
                case 'O':
                {
                    // Circle: cx cy r
                    float cx = Next(), cy = Next(), r = Next();
                    path.StartFigure();
                    path.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                    path.StartFigure();
                    break;
                }
                case 'Q':
                {
                    // Arc with an arrowhead at its end: cx cy r startDeg sweepDeg
                    float cx = Next(), cy = Next(), r = Next(), start = Next(), sweep = Next();
                    path.StartFigure();
                    path.AddArc(cx - r, cy - r, 2 * r, 2 * r, start, sweep);
                    double end = (start + sweep) * Math.PI / 180;
                    float ex = cx + r * (float) Math.Cos(end), ey = cy + r * (float) Math.Sin(end);
                    // Direction of travel at the end of the arc
                    float sign = Math.Sign(sweep);
                    float dx = -(float) Math.Sin(end) * sign, dy = (float) Math.Cos(end) * sign;
                    const float len = 4f;
                    const double spread = 0.6;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        double a = Math.Atan2(-dy, -dx) + side * spread;
                        path.StartFigure();
                        path.AddLine(ex, ey, ex + len * (float) Math.Cos(a), ey + len * (float) Math.Sin(a));
                    }
                    path.StartFigure();
                    x = ex; y = ey;
                    break;
                }
                case 'Z':
                case 'z':
                    path.CloseFigure();
                    x = startX; y = startY;
                    break;
                default:
                    i++;
                    break;
            }
        }
        return path;
    }
}
