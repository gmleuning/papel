using System.Drawing;
using System.Windows.Forms;
using NAPS2.ImportExport.Images;
using NAPS2.Papel;
using NAPS2.Pdf;

namespace NAPS2.WinForms;

/// <summary>
/// Every setting in one window, in the Blanco look: section boxes down the left, the section's boxes on the right.
/// Rote and viewer contents, order, icon or text per box and replacement icons; the font; P.D.F. and image saving;
/// the console; clean text. Changes apply as they are made.
/// </summary>
public class PapelSettingsForm : Form
{
    public static readonly (string Key, string Label)[] Sections =
    [
        ("rote", "Rote"), ("viewer", "Viewer"), ("font", "Font"), ("pdf", "P.D.F."), ("images", "Images"),
        ("console", "Console"), ("text", "Text"), ("more", "More"), ("done", "Done")
    ];

    private static readonly int[] Widths = [1, 2, 3, 4];
    private static readonly int[] Sizes = [56, 64, 76, 88];
    private static readonly int[] JpegQualities = [50, 65, 75, 85, 95, 100];
    private static readonly double[] Margins = [0, 2, 3, 5, 8];

    private readonly Naps2Config _config;
    private readonly Action _changed;
    private readonly Action<string> _openMore;
    private readonly string _originalFont;
    private readonly int _originalSize;
    private readonly BoxGrid _sectionGrid = new() { Columns = 1, CellWidth = 150, CellHeight = 46, FontSize = 11f, AlignLeft = true };
    private readonly Panel _content = new() { AutoScroll = true, BackColor = Blanco.PageWhite };
    private readonly RotePanel _rotePreview = new() { Dock = System.Windows.Forms.DockStyle.Right };
    private readonly Label _note = new() { AutoSize = true, ForeColor = Blanco.Timber };
    private readonly List<(Control Control, int Gap)> _flow = [];
    private Font? _headerFont;
    private Font? _headerStrongFont;
    private string _section = "rote";
    private string? _picked;
    private bool _building;

    public PapelSettingsForm(Naps2Config config, Action changed, Action<string> openMore, string? section = null)
    {
        _config = config;
        _changed = changed;
        _openMore = openMore;
        _originalFont = PapelSettings.Current.FontFamily;
        _originalSize = PapelSettings.Current.TextSize;
        if (section != null && Sections.Any(x => x.Key == section)) _section = section;
        Text = "PAPEL · SETTINGS";
        try
        {
            using var stream = new MemoryStream(Icons.favicon);
            Icon = new System.Drawing.Icon(stream);
        }
        catch (Exception)
        {
            // Keep the default icon
        }
        BackColor = Blanco.PageWhite;
        ForeColor = Blanco.Ink;
        Font = Blanco.Font(10f);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        HandleCreated += (_, _) => Blanco.TintCaption(Handle);
        float s = DeviceDpi / 96f;
        ClientSize = new Size((int) (1280 * s), (int) (800 * s));
        MinimumSize = new Size((int) (940 * s), (int) (620 * s));
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
        Controls.Add(_content);
        Controls.Add(_sectionGrid);
        Controls.Add(_rotePreview);
        _sectionGrid.CellClick += (_, e) =>
        {
            if (e.Cell.Key == "done")
            {
                Close();
                return;
            }
            _section = e.Cell.Key;
            _picked = null;
            Build();
        };
        _rotePreview.CellClick += (_, e) => Pick(e.Cell.Key);
        Build();
    }

    /// <summary>Whether the font was changed, which needs the main window rebuilt.</summary>
    public bool FontWasChanged =>
        PapelSettings.Current.FontFamily != _originalFont || PapelSettings.Current.TextSize != _originalSize;

    private static PapelSettings P => PapelSettings.Current;

    private float DpiScale => DeviceDpi / 96f;
    private int S(int v) => (int) Math.Round(v * DpiScale);

    // ---- Building a section ----

    private void Build()
    {
        if (_building) return;
        _building = true;
        try
        {
            var scroll = _content.AutoScrollPosition;
            _content.SuspendLayout();
            foreach (Control c in _content.Controls.Cast<Control>().ToList())
            {
                _content.Controls.Remove(c);
                if (c != _note) c.Dispose();
            }
            _flow.Clear();
            _sectionGrid.SetCells(Sections.Select(x => new BoxCell { Key = x.Key, Text = x.Label, On = x.Key == _section }));
            switch (_section)
            {
                case "rote": BuildRote(); break;
                case "viewer": BuildViewer(); break;
                case "font": BuildFont(); break;
                case "pdf": BuildPdf(); break;
                case "images": BuildImages(); break;
                case "console": BuildConsole(); break;
                case "text": BuildText(); break;
                case "more": BuildMore(); break;
            }
            _rotePreview.Visible = _section == "rote";
            if (_section == "rote") RefreshRotePreview();
            _content.ResumeLayout();
            PerformLayout();
            _content.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
            Invalidate();
        }
        finally
        {
            _building = false;
        }
    }

    private void Heading(string text)
    {
        var label = new Label { Text = Blanco.Caps(text), AutoSize = true, Font = Blanco.Font(10f) };
        Add(label, 26);
    }

    private void Add(Control control, int gapBefore = 10)
    {
        _content.Controls.Add(control);
        _flow.Add((control, gapBefore));
    }

    private BoxGrid Grid(int columns, int w, int h, float font, IEnumerable<BoxCell> cells, Action<string> click,
        bool alignLeft = false)
    {
        var grid = new BoxGrid { Columns = columns, CellWidth = w, CellHeight = h, FontSize = font, AlignLeft = alignLeft };
        grid.SetCells(cells);
        grid.CellClick += (_, e) => click(e.Cell.Key);
        Add(grid);
        return grid;
    }

    /// <summary>One box that is ink when on.</summary>
    private void Toggle(string text, bool on, Action<bool> set)
    {
        Grid(1, 340, 40, 10f, [new BoxCell { Key = "t", Text = (on ? "■  " : "□  ") + text, On = on }],
            _ => { set(!on); Build(); }, true);
    }

    private void Field(string value, Action<string> set, int width = 520)
    {
        var box = new TextBox
        {
            Text = value, BorderStyle = BorderStyle.FixedSingle, Font = Blanco.Font(11f), Width = S(width),
            BackColor = Blanco.BoxWhite, ForeColor = Blanco.Ink
        };
        box.TextChanged += (_, _) => set(box.Text);
        Add(box);
    }

    private void Note(string text)
    {
        _note.Text = Blanco.Caps(text);
        Add(_note, 14);
    }

    private void Save(bool notify = true)
    {
        P.Save();
        if (notify) _changed();
    }

    // ---- Rote ----

    private void BuildRote()
    {
        P.RoteItems = P.RoteItems.Where(RoteCatalog.Exists).Distinct().ToList();
        Heading("Rote width");
        Grid(4, 52, 52, 12f, Widths.Select(v => new BoxCell { Key = v.ToString(), Text = v.ToString(), On = v == P.RoteColumns }),
            k => { P.RoteColumns = int.Parse(k); Save(); Build(); });
        Heading("Box size");
        Grid(4, 52, 52, 11f, Sizes.Select(v => new BoxCell { Key = v.ToString(), Text = v.ToString(), On = v == P.RoteBoxSize }),
            k => { P.RoteBoxSize = int.Parse(k); Save(); Build(); });
        Heading("Contents · click: text · again: icon · again: out");
        Grid(8, 72, 66, 8f, RoteCatalog.All.Select(x => ContentCell(x.Key, x.Label, false)),
            k => { Cycle(false, k); Save(); Build(); });
        BuildPickedControls(false);
    }

    private void RefreshRotePreview()
    {
        _rotePreview.ApplySettings();
        _rotePreview.SetCells(P.RoteItems.Select(k => new BoxCell
            { Key = k, Text = RoteCatalog.Label(k), On = k == _picked, ShowIcon = P.ShowsIcon(false, k) }));
    }

    // ---- Viewer ----

    private void BuildViewer()
    {
        P.ViewerItems = P.ViewerItems.Where(RoteCatalog.ExistsInViewer).Distinct().ToList();
        Heading("The strip over the page · click: text · again: out · right-click: pick");
        StripGrid();
        Heading("Contents · click: icon · again: text · again: out");
        Grid(8, 72, 66, 8f, RoteCatalog.Viewer.Select(x => ContentCell(x.Key, x.Label, true)),
            k => { Cycle(true, k); Save(); Build(); });
        BuildPickedControls(true);
    }

    /// <summary>A catalog box: ink when in use, showing its icon when it is shown as an icon.</summary>
    private BoxCell ContentCell(string key, string label, bool viewer)
    {
        var items = viewer ? P.ViewerItems : P.RoteItems;
        bool used = items.Contains(key);
        bool icon = used && P.ShowsIcon(viewer, key);
        return new BoxCell
        {
            Key = key, Text = label, On = used, ShowIcon = icon, Tip = label,
            Fore = used ? null : Blanco.Timber
        };
    }

    /// <summary>
    /// One click on a catalog box. The Rote goes out → text → icon → out; the viewer out → icon → text → out.
    /// </summary>
    private void Cycle(bool viewer, string key)
    {
        var items = viewer ? P.ViewerItems : P.RoteItems;
        var display = viewer ? P.ViewerDisplay : P.RoteDisplay;
        string first = viewer ? "icon" : "text", second = viewer ? "text" : "icon";
        if (!items.Contains(key))
        {
            // Goes in at its place in the catalog, after the boxes that come before it there
            var catalog = (viewer ? RoteCatalog.Viewer : RoteCatalog.All).Select(x => x.Key).ToList();
            int rank = catalog.IndexOf(key);
            int at = items.FindIndex(k => catalog.IndexOf(k) > rank);
            items.Insert(at < 0 ? items.Count : at, key);
            display[key] = first;
        }
        else if ((P.ShowsIcon(viewer, key) ? "icon" : "text") == first)
        {
            display[key] = second;
        }
        else
        {
            items.Remove(key);
            display.Remove(key);
            if (_picked == key) _picked = null;
        }
    }

    /// <summary>The viewer strip as it will look. Click: icon → text → out. Right-click picks a box.</summary>
    private void StripGrid()
    {
        var grid = new BoxGrid
        {
            Columns = Math.Max(1, Math.Min(16, P.ViewerItems.Count)), CellWidth = 46, CellHeight = 46, FontSize = 8f
        };
        grid.SetCells(P.ViewerItems.Select(k =>
        {
            var label = RoteCatalog.Label(k);
            var letter = PapelKeys.Letter(k);
            bool icon = P.ShowsIcon(true, k);
            return new BoxCell
            {
                Key = k, Text = icon ? label : letter ?? label, On = k == _picked, ShowIcon = icon,
                Tip = letter != null ? $"{label}  ·  {letter}" : label
            };
        }));
        grid.CellClick += (_, e) =>
        {
            var k = e.Cell.Key;
            if (e.Button == MouseButtons.Right)
            {
                Pick(k);
                return;
            }
            if (P.ShowsIcon(true, k))
            {
                P.ViewerDisplay[k] = "text";
            }
            else
            {
                P.ViewerItems.Remove(k);
                P.ViewerDisplay.Remove(k);
                if (_picked == k) _picked = null;
            }
            Save();
            Build();
        };
        Add(grid);
    }

    private void Pick(string key)
    {
        _picked = _picked == key ? null : key;
        Build();
    }

    /// <summary>Order, icon or text, and the replacement icon for the picked box; then the all-boxes switches.</summary>
    private void BuildPickedControls(bool viewer)
    {
        var items = viewer ? P.ViewerItems : P.RoteItems;
        var display = viewer ? P.ViewerDisplay : P.RoteDisplay;
        bool has = _picked != null;
        bool custom = has && P.CustomIcons.ContainsKey(_picked!);
        Heading(viewer ? "Picked box · right-click one in the strip" : "Picked box · pick one in the Rote");
        Grid(5, 92, 46, 9f,
        [
            new BoxCell { Key = "earlier", Text = "Earlier", Enabled = has },
            new BoxCell { Key = "later", Text = "Later", Enabled = has },
            new BoxCell { Key = "replace", Text = "Replace icon", Enabled = has },
            new BoxCell { Key = "resetIcon", Text = "Reset icon", Enabled = custom },
            new BoxCell { Key = "remove", Text = "Remove", Enabled = has, Fore = Blanco.Seal }
        ], k =>
        {
            if (_picked == null) return;
            var key = _picked;
            switch (k)
            {
                case "earlier":
                case "later":
                {
                    int i = items.IndexOf(key), j = i + (k == "earlier" ? -1 : 1);
                    if (i >= 0 && j >= 0 && j < items.Count) (items[i], items[j]) = (items[j], items[i]);
                    break;
                }
                case "icon":
                case "text":
                    display[key] = k;
                    break;
                case "replace":
                    ReplaceIcon(key);
                    break;
                case "resetIcon":
                    P.CustomIcons.Remove(key);
                    CadGlyphs.ForgetCustomIcons();
                    break;
                case "remove":
                    items.Remove(key);
                    _picked = null;
                    break;
            }
            Save();
            Build();
        });
        Heading("Every box");
        Grid(3, 124, 46, 9f,
        [
            new BoxCell { Key = "allIcons", Text = "All icons" },
            new BoxCell { Key = "allText", Text = "All text" },
            new BoxCell { Key = "defaults", Text = "Default set" }
        ], k =>
        {
            switch (k)
            {
                case "allIcons":
                case "allText":
                    display.Clear();
                    if (viewer) P.ViewerDefaultDisplay = k == "allIcons" ? "icon" : "text";
                    else P.RoteDefaultDisplay = k == "allIcons" ? "icon" : "text";
                    break;
                case "defaults":
                    if (viewer) P.ViewerItems = PapelSettings.DefaultViewerItems();
                    else P.RoteItems = PapelSettings.DefaultRoteItems();
                    _picked = null;
                    break;
            }
            Save();
            Build();
        });
        int count = items.Count;
        Note(_picked != null && items.Contains(_picked)
            ? $"{RoteCatalog.Label(_picked)} is picked, {items.IndexOf(_picked) + 1} of {count}." +
              (P.CustomIcons.TryGetValue(_picked, out var path) ? $"  Icon: {Path.GetFileName(path)}" : "")
            : $"{count} boxes. A replaced icon is used everywhere that action shows as an icon.");
    }

    private void ReplaceIcon(string key)
    {
        using var dialog = new OpenFileDialog
        {
            Title = $"ICON FOR {Blanco.Caps(RoteCatalog.Label(key))}",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            // Keep a copy, so the icon survives the original being moved
            var dir = Path.Combine(Paths.AppData, "icons");
            Directory.CreateDirectory(dir);
            var dest = Path.Combine(dir, key + Path.GetExtension(dialog.FileName).ToLowerInvariant());
            foreach (var old in Directory.GetFiles(dir, key + ".*")) File.Delete(old);
            File.Copy(dialog.FileName, dest, true);
            P.CustomIcons[key] = dest;
            // Showing the new icon only makes sense in icon mode
            (_section == "viewer" ? P.ViewerDisplay : P.RoteDisplay)[key] = "icon";
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not copy the icon", ex);
            P.CustomIcons[key] = dialog.FileName;
        }
        CadGlyphs.ForgetCustomIcons();
    }

    // ---- Font ----

    private static readonly int[] TextSizes = [90, 100, 115, 130, 150, 175];

    private void BuildFont()
    {
        Heading("Text size · percent");
        Grid(6, 60, 52, 11f, TextSizes.Select(v => new BoxCell { Key = v.ToString(), Text = v.ToString(), On = v == P.TextSize }),
            k => { P.TextSize = int.Parse(k); Save(false); Build(); });
        Heading("Font");
        Grid(3, 300, 40, 12f, Blanco.AllFamilies().Select(f => new BoxCell
        {
            Key = f, Text = f, FontFamily = f, On = string.Equals(f, P.FontFamily, StringComparison.OrdinalIgnoreCase)
        }), k => { P.FontFamily = k; Save(false); Build(); }, true);
        Note(FontWasChanged ? "The new font and size are used once this window closes." : "Every word in Papel is set in this font.");
    }

    // ---- P.D.F. ----

    private PdfSettings Pdf => _config.Get(c => c.PdfSettings);

    private void SetPdf(PdfSettings settings)
    {
        var run = _config.Run.BeginTransaction();
        run.Remove(c => c.PdfSettings);
        run.Commit();
        var user = _config.User.BeginTransaction();
        user.Set(c => c.PdfSettings, settings);
        user.Set(c => c.RememberPdfSettings, true);
        user.Commit();
    }

    private void BuildPdf()
    {
        var pdf = Pdf;
        if (pdf.Metadata.WithoutLegacy() != pdf.Metadata)
        {
            // Settings carried over from NAPS2 still say "Scanned Image" and "NAPS2"
            SetPdf(pdf with { Metadata = pdf.Metadata.WithoutLegacy() });
            pdf = Pdf;
        }
        Heading("Archive standard");
        (PdfCompat Value, string Label)[] compat =
        [
            (PdfCompat.Default, "Plain"), (PdfCompat.PdfA1B, "P.D.F./A-1b"), (PdfCompat.PdfA2B, "P.D.F./A-2b"),
            (PdfCompat.PdfA3B, "P.D.F./A-3b"), (PdfCompat.PdfA3U, "P.D.F./A-3u")
        ];
        Grid(5, 112, 46, 9f, compat.Select(x => new BoxCell { Key = x.Value.ToString(), Text = x.Label, On = pdf.Compat == x.Value }),
            k => { SetPdf(pdf with { Compat = Enum.Parse<PdfCompat>(k) }); Build(); });
        Heading("Page size · pages are fitted and centred on the sheet");
        Grid(6, 92, 46, 9f, new[] { ("", "Own size") }.Concat(PapelSettings.PageSizes.Select(x => (x.Key, x.Label)))
                .Select(x => new BoxCell
                {
                    Key = x.Item1 == "" ? "own" : x.Item1, Text = x.Item2,
                    On = (x.Item1 == "" ? "" : x.Item1) == P.PdfPageSize
                }),
            k => { P.PdfPageSize = k == "own" ? "" : k; Save(false); Build(); });
        Heading("Saving");
        Toggle("One P.D.F. per page", pdf.SinglePagePdfs, v => SetPdf(pdf with { SinglePagePdfs = v }));
        Toggle("Save without asking", pdf.SkipSavePrompt, v => SetPdf(pdf with { SkipSavePrompt = v }));
        Toggle("JBIG2 for B | W pages", pdf.Compression.AllowJbig2,
            v => SetPdf(pdf with { Compression = pdf.Compression with { AllowJbig2 = v } }));
        Heading("Default file name");
        Field(pdf.DefaultFileName ?? "", v => SetPdf(Pdf with { DefaultFileName = v }));
        Heading("Title · author · subject · keywords");
        Field(pdf.Metadata.Title ?? "", v => SetPdf(Pdf with { Metadata = Pdf.Metadata with { Title = v } }));
        Field(pdf.Metadata.Author ?? "", v => SetPdf(Pdf with { Metadata = Pdf.Metadata with { Author = v } }));
        Field(pdf.Metadata.Subject ?? "", v => SetPdf(Pdf with { Metadata = Pdf.Metadata with { Subject = v } }));
        Field(pdf.Metadata.Keywords ?? "", v => SetPdf(Pdf with { Metadata = Pdf.Metadata with { Keywords = v } }));
        Note("When book info is set, the file name comes from the text section's template.");
    }

    // ---- Images ----

    private ImageSettings Img => _config.Get(c => c.ImageSettings);

    private void SetImg(ImageSettings settings)
    {
        var run = _config.Run.BeginTransaction();
        run.Remove(c => c.ImageSettings);
        run.Commit();
        var user = _config.User.BeginTransaction();
        user.Set(c => c.ImageSettings, settings);
        user.Set(c => c.RememberImageSettings, true);
        user.Commit();
    }

    private void BuildImages()
    {
        var img = Img;
        Heading("J.P.E.G. quality");
        Grid(6, 60, 52, 11f, JpegQualities.Select(q => new BoxCell { Key = q.ToString(), Text = q.ToString(), On = img.JpegQuality == q }),
            k => { SetImg(img with { JpegQuality = int.Parse(k) }); Build(); });
        Heading("T.I.F.F. compression");
        (TiffCompression Value, string Label)[] tiff =
        [
            (TiffCompression.Auto, "Auto"), (TiffCompression.Lzw, "L.Z.W."), (TiffCompression.Ccitt4, "C.C.I.T.T. 4"),
            (TiffCompression.None, "None")
        ];
        Grid(4, 112, 46, 9f, tiff.Select(x => new BoxCell { Key = x.Value.ToString(), Text = x.Label, On = img.TiffCompression == x.Value }),
            k => { SetImg(img with { TiffCompression = Enum.Parse<TiffCompression>(k) }); Build(); });
        Heading("Saving");
        Toggle("One T.I.F.F. per page", img.SinglePageTiff, v => SetImg(img with { SinglePageTiff = v }));
        Toggle("Save without asking", img.SkipSavePrompt, v => SetImg(img with { SkipSavePrompt = v }));
        Heading("Default file name");
        Field(img.DefaultFileName ?? "", v => SetImg(Img with { DefaultFileName = v }));
    }

    // ---- Console ----

    private void BuildConsole()
    {
        Heading("PowerShell · empty = pwsh, else Windows PowerShell");
        Field(P.PowerShellPath, v => { P.PowerShellPath = v; Save(false); });
        Heading("Page commands · they run on the open document");
        Field(string.Join(" ", P.PageCommands), v =>
        {
            P.PageCommands = v.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
            Save(false);
        });
        Toggle("Console open", P.ConsoleVisible, v => { P.ConsoleVisible = v; Save(); });
        Note("Typing a page command with no file runs it on the pages as one P.D.F.; a P.D.F. it writes replaces them. " +
             "{pdf} in any command is that P.D.F.");
    }

    // ---- Text ----

    private void BuildText()
    {
        Heading("Clean text");
        Toggle("Drop running heads, feet and page numbers", P.StripHeadersFooters, v => { P.StripHeadersFooters = v; Save(); });
        Heading("File name from book info · $(author) $(title)");
        Field(P.FileNameTemplate, v => { P.FileNameTemplate = v; Save(false); });
        Heading("White margin, mm");
        Grid(5, 52, 52, 11f, Margins.Select(m => new BoxCell { Key = m.ToString(System.Globalization.CultureInfo.InvariantCulture), Text = m.ToString(System.Globalization.CultureInfo.InvariantCulture), On = Math.Abs(P.MarginMm - m) < 0.01 }),
            k => { P.MarginMm = double.Parse(k, System.Globalization.CultureInfo.InvariantCulture); Save(); Build(); });
        Heading("B | W threshold · offset");
        Grid(6, 52, 52, 11f, new[] { 5, 10, 15, 20, 25, 30 }.Select(v => new BoxCell { Key = v.ToString(), Text = v.ToString(), On = P.ThresholdC == v }),
            k => { P.ThresholdC = int.Parse(k); Save(); Build(); });
        Heading("B | W threshold · block");
        Grid(6, 52, 52, 11f, new[] { 31, 41, 51, 61, 81, 101 }.Select(v => new BoxCell { Key = v.ToString(), Text = v.ToString(), On = P.ThresholdBlock == v }),
            k => { P.ThresholdBlock = int.Parse(k); Save(); Build(); });
        Toggle("Flatten the background first", P.ThresholdFlatten, v => { P.ThresholdFlatten = v; Save(); });
    }

    // ---- More ----

    private void BuildMore()
    {
        Heading("Less used");
        Grid(4, 124, 52, 9f,
        [
            new BoxCell { Key = "general", Text = "General" },
            new BoxCell { Key = "keys", Text = "Keys" },
            new BoxCell { Key = "email", Text = "E-mail" },
            new BoxCell { Key = "about", Text = "About" }
        ], k => _openMore(k));
        Heading("Settings file");
        Grid(2, 160, 46, 9f,
        [
            new BoxCell { Key = "open", Text = "Open papel.json" },
            new BoxCell { Key = "folder", Text = "Show folder" }
        ], k =>
        {
            try
            {
                var target = k == "open" ? PapelSettings.FilePath : Paths.AppData;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.ErrorException("Could not open the settings file", ex);
            }
        });
        Note("Hand edits to papel.json are read the next time Papel starts.");
    }

    // ---- Layout and painting ----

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
        int left = S(40), top = HeaderBottom + S(30);
        _sectionGrid.Location = new Point(left, top);
        int x = _sectionGrid.Right + S(48);
        int right = _rotePreview.Visible ? _rotePreview.Left : ClientSize.Width;
        _content.Bounds = new Rectangle(x, top - S(26), Math.Max(S(100), right - x - S(20)),
            Math.Max(S(100), ClientSize.Height - top + S(26)));
        int y = _content.AutoScrollPosition.Y;
        foreach (var (control, gap) in _flow)
        {
            y += S(gap);
            control.Location = new Point(_content.AutoScrollPosition.X, y);
            y += control.Height;
        }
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
        int right = _rotePreview.Visible ? _rotePreview.Left : ClientSize.Width;
        Blanco.SoftLine(g, Blanco.Ink, x, ruleY, right - x, ruleY);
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
            _note.Dispose();
        }
        base.Dispose(disposing);
    }
}
