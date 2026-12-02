using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>
/// A menu in the Blanco look: a column of wide square-cornered boxes sharing their ink lines, ink when pointed at or
/// checked. Built from an existing ToolStrip menu, so the commands behind it stay the same. A box with a submenu
/// opens it in place, with a BACK box on top.
/// </summary>
public class BoxMenu : ToolStripDropDown
{
    private const int ROW = 40;
    private const int MAX_ROWS = 14;

    private readonly BoxGrid _grid = new() { CellHeight = ROW, FontSize = 10f, AlignLeft = true };
    private readonly ToolStripControlHost _host;
    private readonly Stack<ToolStripItemCollection> _back = new();
    private List<ToolStripItem?> _shown = [];

    private BoxMenu()
    {
        AutoSize = false;
        Padding = Padding.Empty;
        Margin = Padding.Empty;
        DropShadowEnabled = false;
        BackColor = Blanco.PageWhite;
        _host = new ToolStripControlHost(_grid) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false };
        Items.Add(_host);
        _grid.CellClick += GridClick;
    }

    /// <summary>Shows the items of a menu as boxes, with the top-left corner at a screen point.</summary>
    public static void Show(ToolStripItemCollection items, Point screen)
    {
        var menu = new BoxMenu();
        menu.Closed += (_, _) => menu.BeginInvoke(menu.Dispose);
        menu.Fill(items);
        menu.Show(KeepOnScreen(screen, menu.Size));
    }

    /// <summary>Moves the menu up or left as needed so all of it is on the screen.</summary>
    private static Point KeepOnScreen(Point p, Size size)
    {
        var area = Screen.FromPoint(p).WorkingArea;
        int x = Math.Max(area.Left, Math.Min(p.X, area.Right - size.Width));
        int y = p.Y + size.Height > area.Bottom ? Math.Max(area.Top, area.Bottom - size.Height) : p.Y;
        return new Point(x, y);
    }

    /// <summary>Shows a menu item's submenu as boxes.</summary>
    public static void Show(ToolStripDropDownItem item, Point screen)
    {
        PrepareDropDown(item);
        Show(item.DropDownItems, screen);
    }

    /// <summary>Shows box menus instead of a context menu strip, at the pointer.</summary>
    public static void Replace(ContextMenuStrip strip)
    {
        strip.Opening += (_, e) =>
        {
            // (WinForms pre-cancels a menu that was empty before the opening handlers filled it)
            e.Cancel = true;
            var items = strip.Items;
            var point = Cursor.Position;
            // Let the opening handlers finish filling the menu first
            // (the strip has no window handle until it has been shown, so dispatch through the app)
            Invoker.Current.InvokeDispatch(() =>
            {
                if (items.Cast<ToolStripItem>().Any(i => i.Available && i is not ToolStripSeparator)) Show(items, point);
            });
        };
    }

    /// <summary>Lets menus that fill themselves when opened do so (they listen for DropDownOpening).</summary>
    private static void PrepareDropDown(ToolStripDropDownItem item)
    {
        try
        {
            typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(item, [EventArgs.Empty]);
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not prepare a menu", ex);
        }
    }

    private static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        // Drop mnemonic ampersands ("&&" is a real one) and trailing dots
        var s = text.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&");
        return s.TrimEnd('.', '…', ' ');
    }

    private void Fill(ToolStripItemCollection items)
    {
        var cells = new List<BoxCell>();
        _shown = [];
        if (_back.Count > 0)
        {
            cells.Add(new BoxCell { Key = "back", Text = "< Back", Fore = Blanco.Timber });
            _shown.Add(null);
        }
        foreach (ToolStripItem item in items)
        {
            if (!item.Available || item is ToolStripSeparator || string.IsNullOrWhiteSpace(item.Text)) continue;
            bool sub = item is ToolStripDropDownItem { HasDropDownItems: true };
            cells.Add(new BoxCell
            {
                Key = _shown.Count.ToString(),
                Text = Clean(item.Text) + (sub ? "  >" : ""),
                Enabled = item.Enabled,
                On = item is ToolStripMenuItem { Checked: true }
            });
            _shown.Add(item);
        }

        // Size the boxes to the longest label
        using var font = Blanco.Font(_grid.FontSize);
        float scale = DeviceDpi / 96f;
        int widest = cells.Count == 0
            ? 120
            : cells.Max(c => TextRenderer.MeasureText(Blanco.Caps(c.Text), font).Width);
        _grid.CellWidth = Math.Max(150, (int) Math.Ceiling(widest / scale) + 40);
        _grid.Columns = cells.Count > MAX_ROWS ? (cells.Count + MAX_ROWS - 1) / MAX_ROWS : 1;
        _grid.SetCells(cells);
        _host.Size = _grid.Size;
        Size = _grid.Size;
    }

    private void GridClick(object? sender, BoxClickEventArgs e)
    {
        if (e.Cell.Key == "back")
        {
            Fill(_back.Pop());
            return;
        }
        var item = _shown[int.Parse(e.Cell.Key)];
        if (item == null) return;
        if (item is ToolStripDropDownItem { HasDropDownItems: true } dropDownItem)
        {
            PrepareDropDown(dropDownItem);
            _back.Push(item.Owner?.Items ?? Items);
            Fill(dropDownItem.DropDownItems);
            return;
        }
        Close(ToolStripDropDownCloseReason.ItemClicked);
        item.PerformClick();
    }
}
