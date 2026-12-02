using System.Drawing;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>
/// The small two-line header at the top left of the workspace (page count, PAPEL, document title), then one ink
/// rule across. Clicking the title opens the book info.
/// </summary>
public class PapelHeader : Control
{
    private Font? _font;
    private Font? _strongFont;
    private string _count = "";
    private string _title = "";
    private Rectangle _titleRect;
    private const int PAD_X = 40;
    private const int PAD_TOP = 22;
    private const int RULE_GAP = 10;

    public PapelHeader()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Blanco.PageWhite;
        TabStop = false;
        Dock = System.Windows.Forms.DockStyle.Top;
        MakeFonts();
    }

    public event EventHandler? TitleClick;

    public void SetInfo(int pageCount, string title)
    {
        _count = pageCount > 0 ? pageCount.ToString() : "";
        _title = string.IsNullOrWhiteSpace(title) ? "Untitled" : title.Trim();
        Invalidate();
    }

    private float DpiScale => DeviceDpi / 96f;

    private void MakeFonts()
    {
        _font?.Dispose();
        _strongFont?.Dispose();
        _font = Blanco.Font(10.5f);
        _strongFont = Blanco.Font(10.5f, FontStyle.Bold);
        int line = TextRenderer.MeasureText("P", _font).Height;
        Height = (int) Math.Round((PAD_TOP + RULE_GAP + 4) * DpiScale) + 2 * line;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        MakeFonts();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        int x = (int) Math.Round(PAD_X * DpiScale);
        int y = (int) Math.Round(PAD_TOP * DpiScale);
        int line = TextRenderer.MeasureText("P", _font).Height;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        // Left column: the page count on the second line
        int countWidth = Math.Max(TextRenderer.MeasureText("000", _font, Size.Empty, flags).Width,
            (int) Math.Round(22 * DpiScale));
        TextRenderer.DrawText(g, _count, _font, new Point(x, y + line), Blanco.Ink, flags);

        int x2 = x + countWidth + (int) Math.Round(22 * DpiScale);
        TextRenderer.DrawText(g, "PAPEL", _strongFont, new Point(x2, y), Blanco.Ink, flags);
        var title = Blanco.Caps(_title);
        var titleSize = TextRenderer.MeasureText(title, _font, Size.Empty, flags);
        _titleRect = new Rectangle(x2, y + line, titleSize.Width, titleSize.Height);
        TextRenderer.DrawText(g, title, _font, _titleRect.Location, Blanco.Ink, flags);

        float ruleY = y + 2 * line + (int) Math.Round(RULE_GAP * DpiScale) + 0.5f;
        Blanco.SoftLine(g, Blanco.Ink, x, ruleY, ClientSize.Width - x, ruleY);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _titleRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && _titleRect.Contains(e.Location)) TitleClick?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _font?.Dispose();
            _strongFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}
