using System.Drawing;
using System.Windows.Forms;
using NAPS2.Papel;

namespace NAPS2.WinForms;

/// <summary>
/// Settings for the Rote and the program font: how wide the Rote is, how big its boxes are, what goes in it and in
/// what order, and which CAD font everything is set in. Changes apply as they are made.
/// </summary>
public class RoteSettingsForm : Form
{
    private static readonly int[] Widths = [1, 2, 3, 4];
    private static readonly int[] Sizes = [56, 64, 76, 88];

    private readonly Action _changed;
    private readonly BoxGrid _widthGrid = new() { Columns = 4, CellWidth = 52, CellHeight = 52, FontSize = 12f };
    private readonly BoxGrid _sizeGrid = new() { Columns = 4, CellWidth = 52, CellHeight = 52, FontSize = 11f };
    private readonly BoxGrid _fontGrid = new()
        { Columns = 1, CellWidth = 300, CellHeight = 36, FontSize = 12f, AlignLeft = true };
    private readonly BoxGrid _contentsGrid = new() { Columns = 8, CellWidth = 68, CellHeight = 62, FontSize = 8f };
    private readonly BoxGrid _orderGrid = new() { Columns = 4, CellWidth = 100, CellHeight = 44, FontSize = 10f };
    private readonly RotePanel _preview = new() { Dock = System.Windows.Forms.DockStyle.Right };
    private readonly Label _note = new() { AutoSize = true, ForeColor = Blanco.Timber };
    private readonly List<Label> _headings = [];
    private Font? _headerFont;
    private Font? _headerStrongFont;
    private string? _selected;
    private readonly string _originalFont;

    public RoteSettingsForm(Action changed)
    {
        _changed = changed;
        _originalFont = PapelSettings.Current.FontFamily;
        Text = "PAPEL · SETTINGS";
        BackColor = Blanco.PageWhite;
        ForeColor = Blanco.Ink;
        Font = Blanco.Font(10f);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        float s = DeviceDpi / 96f;
        ClientSize = new Size((int) (1220 * s), (int) (760 * s));
        MinimumSize = new Size((int) (900 * s), (int) (600 * s));
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };

        foreach (var text in new[]
                 {
                     "ROTE WIDTH", "BOX SIZE", "FONT · CAD ONLY", "CONTENTS · CLICK TO ADD OR REMOVE",
                     "ORDER · PICK A BOX IN THE ROTE, THEN"
                 })
        {
            var label = new Label { Text = text, AutoSize = true, Font = Blanco.Font(10f) };
            _headings.Add(label);
            Controls.Add(label);
        }
        Controls.AddRange([_widthGrid, _sizeGrid, _fontGrid, _contentsGrid, _orderGrid, _note]);
        Controls.Add(_preview);

        _widthGrid.CellClick += (_, e) => Update(s => s.RoteColumns = int.Parse(e.Cell.Key));
        _sizeGrid.CellClick += (_, e) => Update(s => s.RoteBoxSize = int.Parse(e.Cell.Key));
        _fontGrid.CellClick += (_, e) => Update(s => s.FontFamily = e.Cell.Key);
        _contentsGrid.CellClick += (_, e) => Update(s =>
        {
            if (!s.RoteItems.Remove(e.Cell.Key)) s.RoteItems.Add(e.Cell.Key);
            if (_selected == e.Cell.Key && !s.RoteItems.Contains(e.Cell.Key)) _selected = null;
        });
        _orderGrid.CellClick += (_, e) =>
        {
            switch (e.Cell.Key)
            {
                case "earlier": MoveSelected(-1); break;
                case "later": MoveSelected(1); break;
                case "remove":
                    if (_selected != null)
                    {
                        var key = _selected;
                        _selected = null;
                        Update(s => s.RoteItems.Remove(key));
                    }
                    break;
                case "done": Close(); break;
            }
        };
        _preview.CellClick += (_, e) =>
        {
            _selected = _selected == e.Cell.Key ? null : e.Cell.Key;
            Refresh(false);
        };
        Refresh(false);
    }

    /// <summary>Whether the font was changed, which needs the main window rebuilt.</summary>
    public bool FontWasChanged => PapelSettings.Current.FontFamily != _originalFont;

    private void MoveSelected(int dir)
    {
        if (_selected == null) return;
        var key = _selected;
        Update(s =>
        {
            int i = s.RoteItems.IndexOf(key), j = i + dir;
            if (i < 0 || j < 0 || j >= s.RoteItems.Count) return;
            (s.RoteItems[i], s.RoteItems[j]) = (s.RoteItems[j], s.RoteItems[i]);
        });
    }

    private void Update(Action<PapelSettings> change)
    {
        change(PapelSettings.Current);
        PapelSettings.Current.Save();
        Refresh(true);
    }

    private void Refresh(bool notify)
    {
        var s = PapelSettings.Current;
        s.RoteItems = s.RoteItems.Where(RoteCatalog.Exists).Distinct().ToList();
        _widthGrid.SetCells(Widths.Select(v => new BoxCell
            { Key = v.ToString(), Text = v.ToString(), On = v == s.RoteColumns }));
        _sizeGrid.SetCells(Sizes.Select(v => new BoxCell
            { Key = v.ToString(), Text = v.ToString(), On = v == s.RoteBoxSize }));
        _fontGrid.SetCells(Blanco.CadFamilies.Select(f => new BoxCell
        {
            Key = f, Text = f, FontFamily = f, On = f == s.FontFamily, Enabled = Blanco.IsAvailable(f)
        }));
        _contentsGrid.SetCells(RoteCatalog.All.Select(x => new BoxCell
        {
            Key = x.Key, Text = x.Label, On = s.RoteItems.Contains(x.Key),
            Fore = s.RoteItems.Contains(x.Key) ? null : Blanco.Timber
        }));
        _orderGrid.SetCells([
            new BoxCell { Key = "earlier", Text = "Earlier", Enabled = _selected != null },
            new BoxCell { Key = "later", Text = "Later", Enabled = _selected != null },
            new BoxCell { Key = "remove", Text = "Remove", Enabled = _selected != null, Fore = Blanco.Seal },
            new BoxCell { Key = "done", Text = "Done" }
        ]);
        _preview.ApplySettings();
        _preview.SetCells(s.RoteItems.Select(k => new BoxCell
            { Key = k, Text = RoteCatalog.Label(k), On = k == _selected }));
        _note.Text = _selected != null
            ? $"{Blanco.Caps(RoteCatalog.Label(_selected))} IS PICKED, {s.RoteItems.IndexOf(_selected) + 1} OF {s.RoteItems.Count}."
            : $"{s.RoteItems.Count} BOXES IN THE ROTE.";
        if (FontWasChanged) _note.Text += "  THE NEW FONT IS USED ONCE THIS WINDOW CLOSES.";
        PerformLayout();
        Invalidate();
        if (notify) _changed();
    }

    private float DpiScale => DeviceDpi / 96f;
    private int S(int v) => (int) Math.Round(v * DpiScale);

    private int HeaderBottom
    {
        get
        {
            EnsureHeaderFonts();
            return S(22) + 2 * TextRenderer.MeasureText("P", _headerFont).Height + S(10);
        }
    }

    private void EnsureHeaderFonts()
    {
        _headerFont ??= Blanco.Font(10.5f);
        _headerStrongFont ??= Blanco.Font(10.5f, FontStyle.Bold);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_headings.Count < 5) return;
        int left = S(40), top = HeaderBottom + S(30);
        int y = top;
        Place(_headings[0], _widthGrid, left, ref y);
        Place(_headings[1], _sizeGrid, left, ref y);
        Place(_headings[2], _fontGrid, left, ref y);

        int mid = left + _fontGrid.Width + S(48);
        y = top;
        Place(_headings[3], _contentsGrid, mid, ref y);
        Place(_headings[4], _orderGrid, mid, ref y);
        _note.Location = new Point(mid, _orderGrid.Bottom + S(12));
    }

    private void Place(Label heading, Control grid, int x, ref int y)
    {
        heading.Location = new Point(x, y);
        grid.Location = new Point(x, heading.Bottom + S(10));
        y = grid.Bottom + S(26);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        EnsureHeaderFonts();
        var g = e.Graphics;
        int x = S(40), y = S(22);
        int line = TextRenderer.MeasureText("P", _headerFont).Height;
        int x2 = x + S(44);
        TextRenderer.DrawText(g, "S", _headerFont, new Point(x, y + line), Blanco.Ink);
        TextRenderer.DrawText(g, "PAPEL", _headerStrongFont, new Point(x2, y), Blanco.Ink);
        TextRenderer.DrawText(g, "SETTINGS", _headerFont, new Point(x2, y + line), Blanco.Ink);
        float ruleY = HeaderBottom + 0.5f;
        Blanco.SoftLine(g, Blanco.Ink, x, ruleY, ClientSize.Width - _preview.Width - x, ruleY);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headerFont?.Dispose();
            _headerStrongFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}
