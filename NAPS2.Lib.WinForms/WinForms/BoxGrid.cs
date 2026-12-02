using System.Drawing;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>One square in a <see cref="BoxGrid"/>.</summary>
public class BoxCell
{
    public string Key { get; init; } = "";
    public string Text { get; set; } = "";
    /// <summary>Selected / pressed: drawn black with white lettering.</summary>
    public bool On { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>Lettering colour at rest (null = ink).</summary>
    public Color? Fore { get; set; }
    /// <summary>Show the action's CAD icon (or its replacement image) instead of the text.</summary>
    public bool ShowIcon { get; set; }
    /// <summary>The icon to draw; defaults to <see cref="Key"/>.</summary>
    public string? IconKey { get; set; }
    /// <summary>A font for this cell only (e.g. the font list shows each font in itself).</summary>
    public string? FontFamily { get; set; }

    /// <summary>Hover text. Boxes showing an icon get their name by default.</summary>
    public string? Tip { get; set; }
}

/// <summary>
/// Square boxes with no space between them: one shared ink line, off-white at rest, black when on or hovered.
/// Text only, all caps.
/// </summary>
public class BoxGrid : Control
{
    private List<BoxCell> _cells = [];
    private int _columns = 2;
    private int _cellWidth = 76;
    private int _cellHeight = 76;
    private float _fontSize = 9f;
    private int _hover = -1;
    private readonly Dictionary<string, Font> _fonts = new();
    private readonly ToolTip _tip = new() { InitialDelay = 350, ReshowDelay = 100, AutoPopDelay = 8000 };

    public BoxGrid()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Blanco.PageWhite;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    public event EventHandler<BoxClickEventArgs>? CellClick;

    public IReadOnlyList<BoxCell> Cells => _cells;

    public void SetCells(IEnumerable<BoxCell> cells)
    {
        _cells = cells.ToList();
        _hover = -1;
        UpdateSize();
        Invalidate();
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Columns
    {
        get => _columns;
        set { _columns = Math.Max(1, value); UpdateSize(); Invalidate(); }
    }

    /// <summary>Logical (96 dpi) size of a box.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int CellWidth
    {
        get => _cellWidth;
        set { _cellWidth = value; UpdateSize(); Invalidate(); }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int CellHeight
    {
        get => _cellHeight;
        set { _cellHeight = value; UpdateSize(); Invalidate(); }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float FontSize
    {
        get => _fontSize;
        set { _fontSize = value; ClearFonts(); Invalidate(); }
    }

    /// <summary>Left-aligned lettering (for lists such as the font list).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool AlignLeft { get; set; }

    private float DpiScale => DeviceDpi / 96f;
    private int W => (int) Math.Round(_cellWidth * DpiScale);
    private int H => (int) Math.Round(_cellHeight * DpiScale);
    private int Rows => (_cells.Count + _columns - 1) / _columns;

    public void UpdateSize()
    {
        int cols = Math.Min(_columns, Math.Max(1, _cells.Count));
        Size = new Size(cols * W + 1, Math.Max(1, Rows) * H + 1);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ClearFonts();
        UpdateSize();
    }

    private Rectangle CellRect(int i) => new(i % _columns * W, i / _columns * H, W, H);

    private int HitTest(Point p)
    {
        if (p.X < 0 || p.Y < 0) return -1;
        int col = p.X / Math.Max(1, W), row = p.Y / Math.Max(1, H);
        if (col >= _columns) return -1;
        int i = row * _columns + col;
        return i < _cells.Count ? i : -1;
    }

    private Font FontFor(BoxCell cell)
    {
        var family = cell.FontFamily ?? "";
        if (!_fonts.TryGetValue(family, out var font))
        {
            font = family == "" ? Blanco.Font(_fontSize) : Blanco.FontOf(family, _fontSize);
            _fonts[family] = font;
        }
        return font;
    }

    /// <summary>The cell's font, made smaller when its longest word would not fit across the box.</summary>
    private Font FittedFont(Graphics g, BoxCell cell, string label, int width)
    {
        var font = FontFor(cell);
        int widest = label.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => TextRenderer.MeasureText(g, w, font, Size.Empty, TextFormatFlags.NoPadding).Width)
            .DefaultIfEmpty(0).Max();
        if (widest <= width || widest == 0) return font;
        float size = (float) Math.Max(5, Math.Floor(_fontSize * width / (double) widest * 4) / 4);
        var family = cell.FontFamily ?? "";
        var key = family + "|" + size.ToString("0.00");
        if (!_fonts.TryGetValue(key, out var small))
        {
            small = family == "" ? Blanco.Font(size) : Blanco.FontOf(family, size);
            _fonts[key] = small;
        }
        return small;
    }

    private void ClearFonts()
    {
        foreach (var f in _fonts.Values) f.Dispose();
        _fonts.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearFonts();
            _tip.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_cells.Count == 0) return;
        for (int i = 0; i < _cells.Count; i++)
        {
            var cell = _cells[i];
            var r = CellRect(i);
            bool dark = cell.On || (i == _hover && cell.Enabled);
            using (var fill = new SolidBrush(dark ? Blanco.Ink : Blanco.BoxWhite))
            {
                g.FillRectangle(fill, r.X, r.Y, r.Width + 1, r.Height + 1);
            }
            var fore = dark ? Color.White
                : !cell.Enabled ? Blanco.Mix(Blanco.BoxWhite, Blanco.Ink, 0.3)
                : cell.Fore ?? Blanco.Ink;
            var iconKey = cell.IconKey ?? cell.Key;
            if (cell.ShowIcon && CadGlyphs.CanDraw(iconKey))
            {
                float side = Math.Min(r.Width, r.Height) * 0.44f;
                CadGlyphs.Draw(g, iconKey,
                    new RectangleF(r.X + (r.Width - side) / 2f, r.Y + (r.Height - side) / 2f, side, side), fore);
                continue;
            }
            int pad = (int) Math.Round(5 * DpiScale);
            var textRect = Rectangle.Inflate(r, -pad, -pad);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                        (AlignLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
            if (AlignLeft) textRect.Inflate(-(int) Math.Round(6 * DpiScale), 0);
            var label = Blanco.Caps(cell.Text);
            TextRenderer.DrawText(g, label, FittedFont(g, cell, label, textRect.Width), textRect, fore, flags);
        }
        // The shared ink grid, drawn last so every box has the same single line
        int cols = Math.Min(_columns, _cells.Count);
        int rows = Rows;
        for (int row = 0; row <= rows; row++)
        {
            int y = row * H;
            int count = row < rows ? Math.Min(cols, _cells.Count - row * _columns) : 0;
            int above = row > 0 ? Math.Min(cols, _cells.Count - (row - 1) * _columns) : 0;
            int span = Math.Max(count, above);
            if (span > 0) Blanco.SoftLine(g, Blanco.Ink, 0, y + 0.5f, span * W, y + 0.5f);
        }
        for (int i = 0; i < _cells.Count; i++)
        {
            var r = CellRect(i);
            bool firstInRow = i % _columns == 0;
            if (firstInRow) Blanco.SoftLine(g, Blanco.Ink, r.X + 0.5f, r.Y, r.X + 0.5f, r.Bottom);
            Blanco.SoftLine(g, Blanco.Ink, r.Right + 0.5f, r.Y, r.Right + 0.5f, r.Bottom);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = HitTest(e.Location);
        if (i != _hover)
        {
            _hover = i;
            Cursor = i >= 0 && _cells[i].Enabled ? Cursors.Hand : Cursors.Default;
            var cell = i >= 0 ? _cells[i] : null;
            var tip = cell == null ? null : cell.Tip ?? (cell.ShowIcon ? cell.Text : null);
            _tip.SetToolTip(this, string.IsNullOrEmpty(tip) ? null : Blanco.Caps(tip));
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != -1)
        {
            _hover = -1;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int i = HitTest(e.Location);
        if (i < 0 || !_cells[i].Enabled) return;
        var r = CellRect(i);
        CellClick?.Invoke(this, new BoxClickEventArgs(_cells[i], RectangleToScreen(r), e.Button));
    }
}

public class BoxClickEventArgs(BoxCell cell, Rectangle screenBounds, MouseButtons button) : EventArgs
{
    public BoxCell Cell { get; } = cell;
    /// <summary>The box on screen, for placing a menu under it.</summary>
    public Rectangle ScreenBounds { get; } = screenBounds;
    public MouseButtons Button { get; } = button;
}
