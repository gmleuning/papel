using System.Drawing;
using System.Windows.Forms;
using NAPS2.Papel;

namespace NAPS2.WinForms;

/// <summary>Every action that can go in the Rote or the page viewer's strip, by key.</summary>
public static class RoteCatalog
{
    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        ("new", "New"), ("open", "Open"), ("save", "Save"), ("ocr", "O.C.R."), ("clean", "Clean text"),
        ("tools", "Tools"), ("page", "Page"), ("reorder", "Reorder"), ("del", "Delete"), ("clear", "Clear"),
        ("zoomOut", "Zoom out"), ("zoomIn", "Zoom in"), ("spreads", "Spreads"), ("settings", "Settings"),
        ("view", "View"), ("draw", "Draw"), ("editWith", "Edit with"), ("rotLeft", "Rotate L"),
        ("rotRight", "Rotate R"), ("flip", "Flip"), ("deskew", "Deskew"), ("crop", "Crop"), ("split", "Split"),
        ("combine", "Combine"), ("bw", "B | W"), ("cleanBw", "Clean B | W"), ("margins", "Margins"),
        ("bright", "Brightness"), ("hue", "Hue"), ("sharpen", "Sharpen"), ("correct", "Correct"),
        ("compress", "Compress"), ("reset", "Reset"), ("console", "Console"), ("undo", "Undo"), ("redo", "Redo"),
        ("selectAll", "Select all"), ("splitSpreads", "Split spreads"), ("savePdf", "Save P.D.F."),
        ("saveImages", "Save images")
    ];

    /// <summary>What the page viewer's strip can hold (it works on the page being viewed).</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Viewer =
    [
        ("goto", "Page"), ("prev", "Previous"), ("next", "Next"), ("first", "First"), ("last", "Last"),
        ("fit", "Fit"), ("actual", "1 : 1"), ("zoomOut", "Zoom out"), ("zoomIn", "Zoom in"),
        ("rotLeft", "Rotate L"), ("rotRight", "Rotate R"), ("flip", "Flip"), ("deskew", "Deskew"),
        ("customRotate", "Angle"), ("crop", "Crop"), ("bright", "Brightness"), ("hue", "Hue"), ("bw", "B | W"),
        ("cleanBw", "Clean B | W"), ("margins", "Margins"), ("sharpen", "Sharpen"), ("correct", "Correct"),
        ("compress", "Compress"), ("draw", "Draw"), ("split", "Split"), ("combine", "Combine"),
        ("editWith", "Edit with"), ("undo", "Undo"), ("redo", "Redo"), ("reset", "Reset"),
        ("savePdf", "Save P.D.F."), ("saveImages", "Save images"), ("delete", "Delete")
    ];

    public static string Label(string key) =>
        All.FirstOrDefault(x => x.Key == key).Label ?? Viewer.FirstOrDefault(x => x.Key == key).Label ?? key;

    public static bool Exists(string key) => All.Any(x => x.Key == key);

    public static bool ExistsInViewer(string key) => Viewer.Any(x => x.Key == key);
}

/// <summary>
/// The Rote: the side panel of square text boxes, two wide by default. A single ink rule on its left edge.
/// </summary>
public class RotePanel : Panel
{
    private readonly BoxGrid _grid = new();
    private Font? _titleFont;
    private const int PAD_X = 24;
    private const int PAD_TOP = 26;
    private const int GAP = 20;

    public RotePanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Blanco.PageWhite;
        AutoScroll = true;
        Controls.Add(_grid);
        _grid.CellClick += (_, e) => CellClick?.Invoke(this, e);
        ApplySettings();
    }

    public event EventHandler<BoxClickEventArgs>? CellClick;

    public BoxGrid Grid => _grid;

    private float DpiScale => DeviceDpi / 96f;

    /// <summary>Re-reads width and box size from the settings.</summary>
    public void ApplySettings(int? columns = null, int? boxSize = null)
    {
        var s = PapelSettings.Current;
        int size = Math.Clamp(boxSize ?? s.RoteBoxSize, 40, 160);
        _grid.Columns = Math.Clamp(columns ?? s.RoteColumns, 1, 6);
        _grid.CellWidth = size;
        _grid.CellHeight = size;
        _grid.FontSize = size < 64 ? 8f : size < 84 ? 9f : 10f;
        _titleFont?.Dispose();
        _titleFont = Blanco.Font(11f);
        Relayout();
    }

    public void SetCells(IEnumerable<BoxCell> cells)
    {
        _grid.SetCells(cells);
        Relayout();
    }

    private int TitleHeight => TextRenderer.MeasureText("R", _titleFont).Height;

    public int PreferredWidth =>
        (int) Math.Round(2 * PAD_X * DpiScale) + _grid.Columns * (int) Math.Round(_grid.CellWidth * DpiScale) + 1;

    private void Relayout()
    {
        _grid.UpdateSize();
        int top = (int) Math.Round((PAD_TOP + GAP) * DpiScale) + TitleHeight;
        _grid.Location = new Point(Math.Max(0, (ClientSize.Width - _grid.Width) / 2), top + AutoScrollPosition.Y);
        AutoScrollMinSize = new Size(0, top + _grid.Height + (int) Math.Round(PAD_TOP * DpiScale));
        Width = PreferredWidth;
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (_titleFont != null) Relayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ApplySettings();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        int top = (int) Math.Round(PAD_TOP * DpiScale) + AutoScrollPosition.Y;
        var title = "R O T E";
        var size = TextRenderer.MeasureText(title, _titleFont);
        TextRenderer.DrawText(g, title, _titleFont, new Point((ClientSize.Width - size.Width) / 2, top), Blanco.Ink,
            TextFormatFlags.NoPrefix);
        Blanco.SoftLine(g, Blanco.Ink, 0.5f, 0, 0.5f, ClientSize.Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _titleFont?.Dispose();
        base.Dispose(disposing);
    }
}
