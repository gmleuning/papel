namespace NAPS2.Papel;

/// <summary>
/// The one-letter keys of the page viewer's actions. A viewer box set to text shows its letter, and the letter runs
/// it (when no editor is open).
/// </summary>
public static class PapelKeys
{
    private static readonly Dictionary<string, string> Letters = new()
    {
        ["goto"] = "G", ["prev"] = "<", ["next"] = ">", ["first"] = "|<", ["last"] = ">|", ["fit"] = "F",
        ["actual"] = "1", ["zoomOut"] = "-", ["zoomIn"] = "+", ["rotLeft"] = "L", ["rotRight"] = "R",
        ["flip"] = "I", ["deskew"] = "D", ["customRotate"] = "A", ["crop"] = "C", ["bright"] = "B", ["hue"] = "H",
        ["bw"] = "W", ["cleanBw"] = "K", ["margins"] = "M", ["sharpen"] = "S", ["correct"] = "T",
        ["compress"] = "Q", ["draw"] = "P", ["split"] = "V", ["combine"] = "N", ["editWith"] = "E",
        ["undo"] = "^Z", ["redo"] = "^Y", ["reset"] = "X", ["savePdf"] = "PDF", ["saveImages"] = "IMG",
        ["delete"] = "DEL"
    };

    /// <summary>The short text for a viewer key, or null if it has none.</summary>
    public static string? Letter(string key) => Letters.TryGetValue(key, out var l) ? l : null;

    /// <summary>The keyboard key that runs a viewer action (plain letters and the 1 for 1 : 1).</summary>
    public static IEnumerable<(string Key, string Shortcut)> Shortcuts() =>
        Letters.Where(x => x.Value.Length == 1 && char.IsLetterOrDigit(x.Value[0]))
            .Select(x => (x.Key, char.IsDigit(x.Value[0]) ? "D" + x.Value : x.Value));
}
