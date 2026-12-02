using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using NAPS2.Papel;

namespace NAPS2.WinForms;

/// <summary>
/// The "Blanco" look: plain background, no boxes, every control is clickable text set in a Hershey stroke font.
/// </summary>
public static class Blanco
{
    // Papel palette
    public static readonly Color Ink = Color.FromArgb(0x1E, 0x1A, 0x16);
    public static readonly Color Timber = Color.FromArgb(0x66, 0x5B, 0x4E);
    public static readonly Color Lattice = Color.FromArgb(0x9E, 0x86, 0x64);
    public static readonly Color Sand = Color.FromArgb(0xC9, 0xAF, 0x8C);
    public static readonly Color Cover = Color.FromArgb(0xDC, 0xCA, 0xB2);
    public static readonly Color Seal = Color.FromArgb(0xB4, 0x44, 0x2C);
    public static readonly Color PageWhite = Color.White;
    /// <summary>The off-white of a box at rest (Rote, settings).</summary>
    public static readonly Color BoxWhite = Color.FromArgb(0xFB, 0xF8, 0xF1);

    /// <summary>The CAD fonts the program may be set in.</summary>
    public static readonly string[] CadFamilies =
    [
        "Hershey Roman Simplex", "Hershey Roman Duplex", "Hershey Roman Complex", "Hershey Roman Triplex",
        "Hershey Italic Complex", "Hershey Italic Triplex", "Open Gorton"
    ];

    public const string DEFAULT_FAMILY = "Hershey Roman Duplex";
    public const string GORTON_FAMILY = "Open Gorton";

    // Outline (filled) Hershey builds. The single-line builds have zero-area glyphs and render invisibly.
    private static readonly string[] FallbackFamilies = [DEFAULT_FAMILY, "AVHershey Duplex", "AVHershey Simplex"];

    private const string FALLBACK_FAMILY = "Segoe UI";

    private static readonly PrivateFontCollection PrivateFonts = new();
    private static readonly object FontLock = new();
    private static HashSet<string>? _available;
    private static string? _family;

    /// <summary>The font family in use: the one picked in settings, or the fallback if it can't be found.</summary>
    public static string Family
    {
        get
        {
            lock (FontLock)
            {
                if (_family != null) return _family;
                var available = Available();
                var wanted = PapelSettings.Current.FontFamily;
                _family = new[] { wanted }.Concat(FallbackFamilies).FirstOrDefault(available.Contains)
                          ?? FALLBACK_FAMILY;
                return _family;
            }
        }
    }

    public static bool HasHershey => Family != FALLBACK_FAMILY;

    /// <summary>Forget the chosen family so the next font picks up a changed setting.</summary>
    public static void ResetFamily()
    {
        lock (FontLock) _family = null;
    }

    public static bool IsAvailable(string family)
    {
        lock (FontLock) return Available().Contains(family);
    }

    private static HashSet<string> Available()
    {
        if (_available != null) return _available;
        _available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            LoadBundledFonts();
            foreach (var f in PrivateFonts.Families) _available.Add(f.Name);
            using var installed = new InstalledFontCollection();
            foreach (var f in installed.Families) _available.Add(f.Name);
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not list fonts", ex);
        }
        return _available;
    }

    // The Hershey TTFs ship inside the assembly so the look doesn't depend on what's installed.
    private static void LoadBundledFonts()
    {
        var assembly = typeof(Blanco).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("papel.font.")))
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream == null) continue;
            var data = new byte[stream.Length];
            stream.ReadExactly(data);
            var ptr = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(data.Length);
            System.Runtime.InteropServices.Marshal.Copy(data, 0, ptr, data.Length);
            // GDI+ (DrawString, Font objects) and GDI (TextRenderer) each need to be told about the font.
            // The memory is kept for the life of the process, as both keep pointing at it.
            PrivateFonts.AddMemoryFont(ptr, data.Length);
            uint count = 0;
            AddFontMemResourceEx(ptr, (uint) data.Length, IntPtr.Zero, ref count);
        }
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

    private static FontFamily GetFamily(string name)
    {
        lock (FontLock)
        {
            Available();
            var bundled = PrivateFonts.Families.FirstOrDefault(f =>
                string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            return bundled ?? new FontFamily(name);
        }
    }

    /// <summary>The program font, at the text size chosen in settings.</summary>
    public static Font Font(float sizeInPoints, FontStyle style = FontStyle.Regular) =>
        FontOf(Family, sizeInPoints * TextScale, style);

    /// <summary>Text size from settings, as a factor (1 = normal).</summary>
    public static float TextScale => (float) Math.Clamp(PapelSettings.Current.TextSize / 100.0, 0.6, 2.5);

    /// <summary>Every font family that can be used: the bundled CAD fonts first, then the installed ones.</summary>
    public static IReadOnlyList<string> AllFamilies()
    {
        lock (FontLock)
        {
            var available = Available();
            return CadFamilies.Where(available.Contains)
                .Concat(available.Where(f => !CadFamilies.Contains(f, StringComparer.OrdinalIgnoreCase))
                    .Where(f => !f.StartsWith("@")).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }
    }

    /// <summary>A font in a specific family (e.g. Open Gorton), falling back to the program font.</summary>
    public static Font FontOf(string familyName, float sizeInPoints, FontStyle style = FontStyle.Regular)
    {
        if (!IsAvailable(familyName)) familyName = Family;
        var family = GetFamily(familyName);
        if (!family.IsStyleAvailable(style))
        {
            style = new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic }
                .FirstOrDefault(family.IsStyleAvailable, FontStyle.Regular);
        }
        return new Font(family, sizeInPoints, style, GraphicsUnit.Point);
    }

    /// <summary>All caps, throughout the program.</summary>
    public static string Caps(string? text) =>
        string.IsNullOrEmpty(text) ? "" : text.ToUpper(System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>
    /// Sets every caption in the form (labels, buttons, check boxes, group boxes, tabs, menus) in capitals, now and
    /// whenever it changes. Text the user types or edits is left alone.
    /// </summary>
    public static void CapitalizeTree(Control root)
    {
        Capitalize(root);
        if (root is Form form) KeepCaps(form);
    }

    private static void Capitalize(Control c)
    {
        Skin(c);
        if (c.Tag is string tag && tag == NO_CAPS_TAG) return;
        bool caption = c is Label or ButtonBase or GroupBox or TabPage;
        if (caption) KeepCaps(c);
        if (c is ToolStrip strip) CapitalizeItems(strip.Items);
        if (c.ContextMenuStrip is { } menu) HookMenu(menu);
        foreach (Control child in c.Controls) Capitalize(child);
        if (c is not (TextBoxBase or ComboBox or NumericUpDown or ListView or ListBox))
        {
            if (!IsHooked(c, "added"))
            {
                c.ControlAdded += (_, e) => { if (e.Control != null) Capitalize(e.Control); };
            }
        }
    }

    /// <summary>
    /// The Blanco skin for stock controls (NAPS2's dialogs and editors): white ground, ink type, square 1px ink
    /// frames, buttons that turn ink when pointed at. Papel's own painted controls are left alone.
    /// </summary>
    public static void Skin(Control c)
    {
        var ns = c.GetType().Namespace ?? "";
        if (ns.StartsWith("NAPS2", StringComparison.Ordinal)) return;
        if (IsHooked(c, "skin")) return;
        if (c.BackColor == SystemColors.Control || c.BackColor == SystemColors.Window ||
            c.BackColor == SystemColors.ButtonFace)
        {
            c.BackColor = c is TextBoxBase or ComboBox or NumericUpDown or ListBox ? BoxWhite : PageWhite;
        }
        if (c.ForeColor == SystemColors.ControlText || c.ForeColor == SystemColors.WindowText)
        {
            c.ForeColor = Ink;
        }
        switch (c)
        {
            case Button button:
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = Ink;
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.MouseOverBackColor = Ink;
                button.FlatAppearance.MouseDownBackColor = Timber;
                button.BackColor = BoxWhite;
                button.UseVisualStyleBackColor = false;
                button.MouseEnter += (_, _) => button.ForeColor = Color.White;
                button.MouseLeave += (_, _) => button.ForeColor = Ink;
                button.EnabledChanged += (_, _) => button.FlatAppearance.BorderColor = button.Enabled ? Ink : Sand;
                break;
            case CheckBox check:
                check.FlatStyle = FlatStyle.Flat;
                check.FlatAppearance.BorderColor = Ink;
                check.FlatAppearance.CheckedBackColor = BoxWhite;
                break;
            case RadioButton radio:
                radio.FlatStyle = FlatStyle.Flat;
                radio.FlatAppearance.BorderColor = Ink;
                break;
            case TextBoxBase text:
                if (text is TextBox tb) tb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ComboBox combo:
                combo.FlatStyle = FlatStyle.Flat;
                break;
            case NumericUpDown number:
                number.BorderStyle = BorderStyle.FixedSingle;
                break;
            case GroupBox group:
                group.FlatStyle = FlatStyle.Flat;
                break;
            case LinkLabel link:
                link.LinkColor = Seal;
                link.ActiveLinkColor = Ink;
                link.VisitedLinkColor = Seal;
                break;
            case TrackBar bar:
                bar.BackColor = PageWhite;
                BlancoSlider.Cover(bar);
                break;
            case ListBox list:
                list.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ToolStrip strip when strip.Renderer is not BlancoToolStripRenderer:
                strip.Renderer = new BlancoToolStripRenderer(PageWhite, Ink);
                strip.BackColor = PageWhite;
                break;
            case Form form:
                form.BackColor = PageWhite;
                if (form.IsHandleCreated) TintCaption(form.Handle);
                form.HandleCreated += (_, _) => TintCaption(form.Handle);
                break;
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>A white title bar with ink lettering and an ink frame (Windows 11).</summary>
    public static void TintCaption(IntPtr handle)
    {
        try
        {
            int white = 0x00FFFFFF;
            int ink = Ink.R | Ink.G << 8 | Ink.B << 16;
            DwmSetWindowAttribute(handle, 35, ref white, 4); // caption colour
            DwmSetWindowAttribute(handle, 36, ref ink, 4); // caption text
            DwmSetWindowAttribute(handle, 34, ref ink, 4); // border
        }
        catch (Exception)
        {
            // Older Windows: keep the system frame
        }
    }

    /// <summary>Tag a control with this to keep its text as typed.</summary>
    public const string NO_CAPS_TAG = "papel-no-caps";

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, HashSet<string>> Hooks = new();

    private static bool IsHooked(object o, string what)
    {
        var set = Hooks.GetOrCreateValue(o);
        return !set.Add(what);
    }

    private static void KeepCaps(Control c)
    {
        Apply();
        if (!IsHooked(c, "text")) c.TextChanged += (_, _) => Apply();

        void Apply()
        {
            var caps = Caps(c.Text);
            if (caps != c.Text) c.Text = caps;
        }
    }

    public static void HookMenu(ToolStripDropDown menu)
    {
        if (IsHooked(menu, "menu")) return;
        menu.Opening += (_, _) => CapitalizeItems(menu.Items);
        CapitalizeItems(menu.Items);
    }

    public static void CapitalizeItems(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            var caps = Caps(item.Text);
            if (caps != item.Text) item.Text = caps;
            if (!IsHooked(item, "text"))
            {
                item.TextChanged += (_, _) =>
                {
                    var c = Caps(item.Text);
                    if (c != item.Text) item.Text = c;
                };
            }
            if (item is ToolStripDropDownItem { HasDropDownItems: true } dd) HookMenu(dd.DropDown);
        }
    }

    /// <summary>A straight ink line with the slightest soft edge.</summary>
    public static void SoftLine(Graphics g, Color color, float x1, float y1, float x2, float y2, float width = 1f)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var halo = new Pen(Color.FromArgb(70, color), width + 1.2f)) g.DrawLine(halo, x1, y1, x2, y2);
        g.SmoothingMode = old;
        using var pen = new Pen(color, width);
        g.DrawLine(pen, x1, y1, x2, y2);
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
