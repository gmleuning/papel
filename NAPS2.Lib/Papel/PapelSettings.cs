using System.Text.Json;
using System.Text.Json.Serialization;

namespace NAPS2.Papel;

/// <summary>
/// A PowerShell command that the Tools menu can run on the current pages.
/// </summary>
public record PapelTool
{
    /// <summary>Menu label.</summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// The PowerShell command. Placeholders: {in} = the pages exported to a temp PDF, {out} = the expected output
    /// path, {dir} = the temp folder, {name} = the input file name without extension.
    /// </summary>
    public string Command { get; init; } = "";

    /// <summary>
    /// The file the command writes, with the same placeholders. If it exists after the command, it replaces the pages
    /// the tool ran on. Leave empty for commands that don't produce a PDF (the output just shows in the console).
    /// </summary>
    public string Output { get; init; } = "";

    /// <summary>Run on the selected pages (true) or all pages (false).</summary>
    public bool SelectedOnly { get; init; } = true;

    /// <summary>Whether NAPS2 should OCR the pages when exporting them for the tool.</summary>
    public bool OcrInput { get; init; }
}

/// <summary>
/// Settings for the Papel additions, kept in their own JSON file (%APPDATA%\NAPS2\papel.json) so they don't
/// interfere with NAPS2's own config and can be edited by hand.
/// </summary>
public class PapelSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static string FilePath => Path.Combine(Paths.AppData, "papel.json");

    /// <summary>Drop running headers, footers and page numbers from clean text.</summary>
    public bool StripHeadersFooters { get; set; } = true;

    /// <summary>File name template used when book info is set. $(author), $(title).</summary>
    public string FileNameTemplate { get; set; } = "$(author) - $(title)";

    /// <summary>The PowerShell executable. Empty = pwsh on PATH, falling back to Windows PowerShell.</summary>
    public string PowerShellPath { get; set; } = "";

    /// <summary>Whether the console pane was open when the app last closed.</summary>
    public bool ConsoleVisible { get; set; }

    public int ConsoleHeight { get; set; } = 220;

    public int ThresholdC { get; set; } = 15;

    public int ThresholdBlock { get; set; } = 61;

    public bool ThresholdFlatten { get; set; } = true;

    public double MarginMm { get; set; } = 3;

    /// <summary>The program font. Only the CAD stroke fonts are offered.</summary>
    public string FontFamily { get; set; } = "Hershey Roman Duplex";

    /// <summary>Text size for the whole program, in percent of normal.</summary>
    public int TextSize { get; set; } = 115;

    /// <summary>Standard page size for saved P.D.F.s: "" keeps each page's own size, else a key of
    /// <see cref="PageSizes"/>.</summary>
    public string PdfPageSize { get; set; } = "";

    /// <summary>Standard page sizes in millimetres.</summary>
    public static readonly (string Key, string Label, double WidthMm, double HeightMm)[] PageSizes =
    [
        ("a3", "A3", 297, 420), ("a4", "A4", 210, 297), ("a5", "A5", 148, 210), ("a6", "A6", 105, 148),
        ("b5", "B5", 176, 250), ("letter", "Letter", 215.9, 279.4), ("legal", "Legal", 215.9, 355.6),
        ("6x9", "6 × 9 in", 152.4, 228.6), ("5x8", "5 × 8 in", 127, 203.2), ("royal", "Royal", 156, 234)
    ];

    /// <summary>How many boxes wide the Rote is.</summary>
    public int RoteColumns { get; set; } = 2;

    /// <summary>Side of one Rote box, in logical pixels.</summary>
    public int RoteBoxSize { get; set; } = 76;

    /// <summary>What goes in the Rote, in order (keys from the Rote catalog).</summary>
    public List<string> RoteItems { get; set; } = DefaultRoteItems();

    /// <summary>Show pages as spreads: back cover with front cover, then 2·3, 4·5 …</summary>
    public bool Spreads { get; set; }

    /// <summary>Per-key display in the Rote: "icon" or "text". Keys not listed use <see cref="RoteDefaultDisplay"/>.</summary>
    public Dictionary<string, string> RoteDisplay { get; set; } = new();

    public string RoteDefaultDisplay { get; set; } = "text";

    /// <summary>What the page viewer's box strip shows, in order (keys from the action catalog).</summary>
    public List<string> ViewerItems { get; set; } = DefaultViewerItems();

    /// <summary>Per-key display in the viewer: "icon" or "text". Keys not listed use <see cref="ViewerDefaultDisplay"/>.</summary>
    public Dictionary<string, string> ViewerDisplay { get; set; } = new();

    public string ViewerDefaultDisplay { get; set; } = "icon";

    /// <summary>Replacement icon images (file paths) by action key, used everywhere the key is shown as an icon.</summary>
    public Dictionary<string, string> CustomIcons { get; set; } = new();

    public static List<string> DefaultViewerItems() =>
    [
        "goto", "prev", "next", "fit", "actual", "zoomOut", "zoomIn", "rotLeft", "rotRight", "flip", "deskew",
        "customRotate", "crop", "bright", "hue", "bw", "cleanBw", "margins", "sharpen", "correct", "compress", "draw",
        "split", "combine", "editWith", "undo", "redo", "reset", "savePdf", "saveImages", "delete"
    ];

    public bool ShowsIcon(bool viewer, string key)
    {
        var map = viewer ? ViewerDisplay : RoteDisplay;
        var mode = map.TryGetValue(key, out var m) ? m : viewer ? ViewerDefaultDisplay : RoteDefaultDisplay;
        return mode == "icon";
    }

    public static List<string> DefaultRoteItems() =>
        ["open", "save", "ocr", "clean", "tools", "page", "reorder", "undo", "redo", "del", "clear", "zoomOut", "zoomIn",
            "spreads", "settings"];

    /// <summary>
    /// Console commands that run on the open document when typed without a file: the pages are exported to a PDF
    /// that becomes the first argument, and a PDF the command writes replaces the pages.
    /// </summary>
    public List<string> PageCommands { get; set; } = ["smallit", "repdf", "pdfpic", "onesize"];

    public List<PapelTool> Tools { get; set; } = DefaultTools();

    public static List<PapelTool> DefaultTools() =>
    [
        new()
        {
            Name = "repdf (clean B/W, keep text)",
            Command = "repdf '{in}' -Force",
            Output = "{dir}\\{name}_repdf.pdf"
        },
        new()
        {
            Name = "repdf -Reocr (fresh OCR)",
            Command = "repdf '{in}' -Reocr -Force",
            Output = "{dir}\\{name}_repdf.pdf"
        },
        new()
        {
            Name = "repdf -Reocr -Fra",
            Command = "repdf '{in}' -Reocr -Fra -Force",
            Output = "{dir}\\{name}_repdf.pdf"
        },
        new()
        {
            Name = "repdf -Reocr -Kor",
            Command = "repdf '{in}' -Reocr -Kor -Force",
            Output = "{dir}\\{name}_repdf.pdf"
        },
        new()
        {
            Name = "smallit (OCR + shrink)",
            Command = "smallit '{in}' '{out}' -Force",
            Output = "{dir}\\{name}_small.pdf"
        }
    ];

    /// <summary>Which changes to the defaults this file has already been given. Missing (0) in older files.</summary>
    public int Version { get; set; }

    private const int CURRENT_VERSION = 1;

    /// <summary>
    /// Brings settings saved by an older version up to date. Each step runs once, so later choices stick.
    /// </summary>
    internal bool Migrate()
    {
        if (Version >= CURRENT_VERSION) return false;
        // "Split spreads" is gone: Split does it, with a preview
        RoteItems = RoteItems.Select(x => x == "splitSpreads" ? "split" : x).Distinct().ToList();
        // Undo and redo used to be missing from the Rote
        var missing = new[] { "undo", "redo" }.Where(x => !RoteItems.Contains(x)).ToList();
        int index = RoteItems.IndexOf("del");
        RoteItems.InsertRange(index < 0 ? RoteItems.Count : index, missing);
        Version = CURRENT_VERSION;
        return true;
    }

    private static PapelSettings? _instance;

    public static PapelSettings Current => _instance ??= Load();

    static PapelSettings()
    {
        // Saved P.D.F.s use the standard page size picked in settings
        NAPS2.Pdf.PdfExporter.StandardPageSize = () =>
        {
            var key = Current.PdfPageSize;
            if (string.IsNullOrEmpty(key)) return null;
            var size = PageSizes.FirstOrDefault(p => p.Key == key);
            if (size.Key == null) return null;
            return (size.WidthMm / 25.4 * 72, size.HeightMm / 25.4 * 72);
        };
    }

    public static PapelSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<PapelSettings>(File.ReadAllText(FilePath), JsonOptions);
                if (settings != null)
                {
                    _instance = settings;
                    if (settings.Migrate()) settings.Save();
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not read papel.json, using defaults", ex);
        }
        _instance = new PapelSettings { Version = CURRENT_VERSION };
        _instance.Save();
        return _instance;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex)
        {
            Log.ErrorException("Could not write papel.json", ex);
        }
    }
}

/// <summary>
/// State for the current document that isn't stored with the pages.
/// </summary>
public class PapelSession
{
    public string Title { get; set; } = "";

    public string Author { get; set; } = "";

    public bool HasBookInfo => !string.IsNullOrWhiteSpace(Title) || !string.IsNullOrWhiteSpace(Author);

    /// <summary>
    /// Builds a file name (without extension) from the template, or null if no book info is set.
    /// </summary>
    public string? GetFileName()
    {
        if (!HasBookInfo) return null;
        var name = PapelSettings.Current.FileNameTemplate
            .Replace("$(author)", Author.Trim())
            .Replace("$(title)", Title.Trim())
            .Trim(' ', '-', '_', '.');
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
