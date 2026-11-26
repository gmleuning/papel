using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>
/// The "Blanco" look: plain background, no boxes, every control is clickable text set in a Hershey stroke font.
/// </summary>
public static class Blanco
{
    // AVHershey is an outline (filled) rendering of the Hershey CAD fonts, so it draws through GDI like any other font.
    // Single-line "Hershey Roman Simplex" builds have zero-area glyphs and render invisibly, so they're a last resort.
    private static readonly string[] FamilyPreference =
        ["AVHershey Simplex", "AVHershey Duplex", "Hershey Roman Simplex"];

    private const string FALLBACK_FAMILY = "Segoe UI";

    private static readonly Lazy<string> FamilyName = new(FindFamily);

    /// <summary>The Hershey family in use, or the fallback if none is installed.</summary>
    public static string Family => FamilyName.Value;

    public static bool HasHershey => Family != FALLBACK_FAMILY;

    private static string FindFamily()
    {
        try
        {
            using var installed = new InstalledFontCollection();
            var names = installed.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return FamilyPreference.FirstOrDefault(names.Contains) ?? FALLBACK_FAMILY;
        }
        catch (Exception)
        {
            return FALLBACK_FAMILY;
        }
    }

    public static Font Font(float sizeInPoints, FontStyle style = FontStyle.Regular)
    {
        using var family = new FontFamily(Family);
        if (!family.IsStyleAvailable(style))
        {
            style = new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic }
                .FirstOrDefault(family.IsStyleAvailable, FontStyle.Regular);
        }
        return new Font(family, sizeInPoints, style, GraphicsUnit.Point);
    }

    /// <summary>Linear mix from <paramref name="back"/> (t = 0) to <paramref name="fore"/> (t = 1).</summary>
    public static Color Mix(Color back, Color fore, double t) => Color.FromArgb(
        (int) Math.Round(back.R + (fore.R - back.R) * t),
        (int) Math.Round(back.G + (fore.G - back.G) * t),
        (int) Math.Round(back.B + (fore.B - back.B) * t));

    /// <summary>Idle text (#6b6b6b on white).</summary>
    public static Color Muted(Color back, Color fore) => Mix(back, fore, 0.58);

    /// <summary>Disabled text.</summary>
    public static Color Faint(Color back, Color fore) => Mix(back, fore, 0.28);

    /// <summary>Page outlines and the single rule above the console.</summary>
    public static Color Hairline(Color back, Color fore) => Mix(back, fore, 0.08);
}

/// <summary>
/// Draws a ToolStrip as plain text: no button boxes, hover/press only darkens the text. Drop-down menus get a square
/// hairline frame and nothing else.
/// </summary>
public class BlancoToolStripRenderer : ToolStripRenderer
{
    /// <summary>Tag for a ToolStripLabel that should use the strong (foreground) colour.</summary>
    public const string STRONG_TAG = "blanco-strong";

    private readonly Color _back;
    private readonly Color _fore;
    private readonly Color _muted;
    private readonly Color _faint;
    private readonly Color _hairline;

    public BlancoToolStripRenderer(Color back, Color fore)
    {
        _back = back;
        _fore = fore;
        _muted = Blanco.Muted(back, fore);
        _faint = Blanco.Faint(back, fore);
        _hairline = Blanco.Hairline(back, fore);
    }

    protected override void Initialize(ToolStrip toolStrip)
    {
        base.Initialize(toolStrip);
        toolStrip.BackColor = _back;
        toolStrip.ForeColor = _fore;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(_back);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown)
        {
            using var pen = new Pen(_hairline);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        // No grey icon column
    }

    protected override void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e)
    {
        using var brush = new SolidBrush(_back);
        e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.ToolStripPanel.Size));
        e.Handled = true;
    }

    protected override void OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs e)
    {
        using var brush = new SolidBrush(_back);
        e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.ToolStripContentPanel.Size));
        e.Handled = true;
    }

    // No boxes behind anything
    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) { }
    protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) { }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { }
    protected override void OnRenderLabelBackground(ToolStripItemRenderEventArgs e) { }
    protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) { }
    protected override void OnRenderItemBackground(ToolStripItemRenderEventArgs e) { }

    protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item is ToolStripSplitButton split)
        {
            DrawArrow(new ToolStripArrowRenderEventArgs(e.Graphics, split, split.DropDownButtonBounds,
                TextColor(split), ArrowDirection.Down));
        }
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        // Groups on the toolbar are separated by space alone; menus get a hairline
        if (e.ToolStrip is not ToolStripDropDown) return;
        using var pen = new Pen(_hairline);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // Drawn directly so disabled text is simply lighter rather than embossed
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, TextColor(e.Item),
            e.TextFormat | TextFormatFlags.NoPadding);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        var color = e.Item != null ? TextColor(e.Item) : _muted;
        var r = e.ArrowRectangle;
        float cx = r.Left + r.Width / 2f;
        float cy = r.Top + r.Height / 2f;
        float s = Math.Max(2.5f, Math.Min(r.Width, r.Height) / 5f);
        var g = e.Graphics;
        var oldMode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1f);
        PointF[] points = e.Direction switch
        {
            ArrowDirection.Right => [new(cx - s / 2, cy - s), new(cx + s / 2, cy), new(cx - s / 2, cy + s)],
            ArrowDirection.Left => [new(cx + s / 2, cy - s), new(cx - s / 2, cy), new(cx + s / 2, cy + s)],
            ArrowDirection.Up => [new(cx - s, cy + s / 2), new(cx, cy - s / 2), new(cx + s, cy + s / 2)],
            _ => [new(cx - s, cy - s / 2), new(cx, cy + s / 2), new(cx + s, cy - s / 2)]
        };
        g.DrawLines(pen, points);
        g.SmoothingMode = oldMode;
    }

    private Color TextColor(ToolStripItem item)
    {
        if (item is ToolStripLabel) return Equals(item.Tag, STRONG_TAG) ? _fore : _muted;
        if (!item.Enabled) return _faint;
        // Pressed stays true on a drop-down item while its menu is open
        return item.Selected || item.Pressed ? _fore : _muted;
    }
}
