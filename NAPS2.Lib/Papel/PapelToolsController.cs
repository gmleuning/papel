using NAPS2.EtoForms.Desktop;
using NAPS2.EtoForms.Notifications;
using NAPS2.Ocr;
using NAPS2.Pdf;
using NAPS2.Scan;

namespace NAPS2.Papel;

/// <summary>
/// Runs the user's PowerShell tools (repdf, smallit, ...) on pages: the pages are exported to a temp PDF, the
/// command runs in the shared console session, and the PDF it writes replaces the pages it ran on.
/// </summary>
public class PapelToolsController
{
    private readonly ScanningContext _scanningContext;
    private readonly Naps2Config _config;
    private readonly UiImageList _imageList;
    private readonly NotificationManager _notificationManager;
    private readonly DesktopFormProvider _desktopFormProvider;
    private readonly DesktopController _desktopController;
    private readonly PowerShellSession _shell;
    private readonly PapelSession _session;

    public PapelToolsController(ScanningContext scanningContext, Naps2Config config, UiImageList imageList,
        NotificationManager notificationManager, DesktopFormProvider desktopFormProvider,
        DesktopController desktopController, PowerShellSession shell, PapelSession session)
    {
        _scanningContext = scanningContext;
        _config = config;
        _imageList = imageList;
        _notificationManager = notificationManager;
        _desktopFormProvider = desktopFormProvider;
        _desktopController = desktopController;
        _shell = shell;
        _session = session;
        _shell.ImportRequested += (_, path) =>
            Invoker.Current.InvokeDispatch(() => _desktopController.ImportFiles([path]));
    }

    public async Task RunTool(PapelTool tool)
    {
        if (_shell.IsBusy)
        {
            Notify("PowerShell is still busy with the previous command");
            return;
        }
        var targets = GetTargets(tool.SelectedOnly);
        if (targets.Count == 0)
        {
            Notify("No pages to run on");
            return;
        }

        _desktopFormProvider.DesktopForm.ShowConsole();
        var progress = new PapelProgress(_notificationManager, $"{tool.Name}: exporting {targets.Count} page(s)…");
        try
        {
            var dir = Path.Combine(Paths.Temp, "papel_" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(dir);
            var inPath = Path.Combine(dir, GetBaseName() + ".pdf");
            using (var images = targets.Select(x => x.GetClonedImage()).ToDisposableList())
            {
                var ocrParams = tool.OcrInput ? _config.DefaultOcrParams() : OcrParams.Empty;
                await new PdfExporter(_scanningContext).Export(inPath, images, new PdfExportParams(), ocrParams,
                    progress.Handler);
            }

            string Fill(string s) => s
                .Replace("{in}", inPath)
                .Replace("{dir}", dir)
                .Replace("{name}", Path.GetFileNameWithoutExtension(inPath))
                .Replace("{out}", string.IsNullOrEmpty(tool.Output)
                    ? Path.Combine(dir, "out.pdf")
                    : tool.Output.Replace("{dir}", dir).Replace("{name}", Path.GetFileNameWithoutExtension(inPath)));

            var outPath = string.IsNullOrWhiteSpace(tool.Output) ? null : Fill(tool.Output);
            progress.Update($"{tool.Name}: running…");
            _shell.SetVariable("pdf", inPath);
            await _shell.RunAndWait(Fill(tool.Command));

            if (outPath == null)
            {
                Notify($"{tool.Name} finished");
                return;
            }
            if (!File.Exists(outPath))
            {
                Notify($"{tool.Name} didn't produce {Path.GetFileName(outPath)} - see the console");
                return;
            }
            progress.Update($"{tool.Name}: importing result…");
            await ReplacePages(targets, outPath);
            _shell.SetVariable("out", outPath);
            Notify($"{tool.Name} done - pages replaced (Ctrl+Z to undo)");
        }
        catch (OperationCanceledException)
        {
            Notify($"{tool.Name} was stopped");
        }
        catch (Exception ex)
        {
            Log.ErrorException($"Tool {tool.Name} failed", ex);
            Notify($"{tool.Name} failed: {ex.Message}");
        }
        finally
        {
            progress.Close();
        }
    }

    /// <summary>
    /// Exports the selected pages (or all) to a temp PDF and sets $pdf in the console to its path.
    /// </summary>
    public async Task ExportToVariable()
    {
        var targets = GetTargets(true);
        if (targets.Count == 0) return;
        var dir = Path.Combine(Paths.Temp, "papel_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, GetBaseName() + ".pdf");
        using (var images = targets.Select(x => x.GetClonedImage()).ToDisposableList())
        {
            await new PdfExporter(_scanningContext).Export(path, images, new PdfExportParams(),
                _config.DefaultOcrParams());
        }
        _shell.SetVariable("pdf", path);
    }

    /// <summary>
    /// Runs a line typed into the console. A page command (smallit, repdf, pdfpic, onesize … see papel.json) typed
    /// without a file runs on the open document: the pages are exported to a temp PDF that is passed as the first
    /// argument, and a PDF the command writes (or changes in place) replaces the pages, undoably. Other output files
    /// (e.g. pdfpic's images) are listed and their folder opened. {pdf} anywhere in any command is replaced by the
    /// exported document too.
    /// </summary>
    public async Task RunConsoleCommand(string command)
    {
        var trimmed = command.Trim();
        var name = trimmed.Split((char[]) [' ', '\t'], 2)[0];
        bool hasPlaceholder = trimmed.Contains("{pdf}");
        bool isPageCommand = PapelSettings.Current.PageCommands.Contains(name, StringComparer.OrdinalIgnoreCase) &&
                             !HasFileArgument(trimmed.Substring(name.Length));
        if ((!hasPlaceholder && !isPageCommand) || _imageList.Images.Count == 0)
        {
            _shell.Run(command);
            return;
        }
        if (_shell.IsBusy)
        {
            _shell.Echo("[papel: PowerShell is still busy with the previous command]", ConsoleLineKind.Error);
            return;
        }
        var targets = _imageList.Images.ToList();
        var progress = new PapelProgress(_notificationManager, $"{name}: exporting {targets.Count} page(s)…");
        try
        {
            var dir = Path.Combine(Paths.Temp, "papel_" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(dir);
            var inPath = Path.Combine(dir, GetBaseName() + ".pdf");
            _shell.Echo($"[papel: exporting {targets.Count} page(s) to {inPath}]", ConsoleLineKind.Info);
            using (var images = targets.Select(x => x.GetClonedImage()).ToDisposableList())
            {
                await new PdfExporter(_scanningContext).Export(inPath, images, new PdfExportParams(),
                    OcrParams.Empty, progress.Handler);
            }
            var quoted = PowerShellSession.Quote(inPath);
            var line = hasPlaceholder
                ? trimmed.Replace("'{pdf}'", quoted).Replace("\"{pdf}\"", quoted).Replace("{pdf}", quoted)
                : name + " " + quoted + trimmed.Substring(name.Length);
            var before = Snapshot(dir);
            progress.Update($"{name}: running…");
            _shell.SetVariable("pdf", inPath);
            await _shell.RunAndWait(line);

            var changed = Snapshot(dir)
                .Where(x => !before.TryGetValue(x.Key, out var t) || t != x.Value)
                .OrderByDescending(x => x.Value)
                .Select(x => x.Key)
                .ToList();
            var resultPdf = changed.FirstOrDefault(x =>
                                x.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && x != inPath)
                            ?? changed.FirstOrDefault(x => x == inPath);
            if (resultPdf != null)
            {
                progress.Update($"{name}: importing result…");
                await ReplacePages(targets, resultPdf);
                _shell.SetVariable("out", resultPdf);
                _shell.Echo($"[papel: pages replaced with {Path.GetFileName(resultPdf)} - Ctrl+Z to undo]",
                    ConsoleLineKind.Info);
            }
            else if (changed.Count > 0)
            {
                var folder = Path.GetDirectoryName(changed[0])!;
                _shell.SetVariable("out", folder);
                _shell.Echo($"[papel: {changed.Count} file(s) written to {folder}]", ConsoleLineKind.Info);
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            else
            {
                _shell.Echo($"[papel: {name} wrote nothing - the pages are unchanged]", ConsoleLineKind.Info);
            }
        }
        catch (OperationCanceledException)
        {
            _shell.Echo($"[papel: {name} was stopped]", ConsoleLineKind.Error);
        }
        catch (Exception ex)
        {
            Log.ErrorException($"Console command {name} failed", ex);
            _shell.Echo($"[papel: {name} failed: {ex.Message}]", ConsoleLineKind.Error);
        }
        finally
        {
            progress.Close();
        }
    }

    private static Dictionary<string, DateTime> Snapshot(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .ToDictionary(x => x, File.GetLastWriteTimeUtc, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the arguments already name a file (a path, a file name with an extension, or a variable).</summary>
    private static bool HasFileArgument(string args)
    {
        var tokens = System.Text.RegularExpressions.Regex.Matches(args, @"'[^']*'|""[^""]*""|\S+")
            .Select(m => m.Value.Trim('\'', '"'))
            .ToList();
        for (int i = 0; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.StartsWith('-'))
            {
                // A switch's value (-Optimize 2, -Out jpg) is not a file
                if (i + 1 < tokens.Count && !tokens[i + 1].StartsWith('-') && !LooksLikeFile(tokens[i + 1])) i++;
                continue;
            }
            if (LooksLikeFile(t)) return true;
        }
        return false;

        static bool LooksLikeFile(string t) =>
            t.StartsWith('$') || t.Contains('\\') || t.Contains('/') ||
            System.Text.RegularExpressions.Regex.IsMatch(t, @"\.[A-Za-z0-9]{2,5}$");
    }

    private List<UiImage> GetTargets(bool selectedOnly) =>
        selectedOnly && _imageList.Selection.Any()
            ? _imageList.Images.Where(_imageList.Selection.Contains).ToList()
            : _imageList.Images.ToList();

    private async Task ReplacePages(List<UiImage> targets, string pdfPath)
    {
        var importer = new PdfImporter(_scanningContext);
        var newImages = new List<UiImage>();
        await foreach (var image in importer.Import(pdfPath))
        {
            newImages.Add(new UiImage(image));
        }
        if (newImages.Count == 0) throw new InvalidOperationException("The result PDF has no pages");
        Invoker.Current.Invoke(() =>
            _imageList.Mutate(new ReplacePagesMutation(newImages), ListSelection.From(targets)));
    }

    private string GetBaseName()
    {
        var name = _session.GetFileName()
                   ?? _imageList.Images
                       .Select(x => x.GetImageWeakReference().ProcessedImage.PostProcessingData.OriginalFilePath)
                       .Where(x => x != null)
                       .Select(Path.GetFileNameWithoutExtension)
                       .FirstOrDefault()
                   ?? "pages";
        // Keep it shell- and WSL-friendly
        foreach (var c in Path.GetInvalidFileNameChars().Concat(['\'', '`', '$']))
        {
            name = name!.Replace(c, '_');
        }
        return name!;
    }

    private void Notify(string message) =>
        Invoker.Current.InvokeDispatch(() => _notificationManager.Show(new PapelMessageNotification(message)));
}

/// <summary>
/// Removes the selected pages and inserts the new ones where the first selected page was. Undoable.
/// </summary>
public class ReplacePagesMutation(IReadOnlyList<UiImage> newImages) : ListMutation<UiImage>
{
    public override void Apply(List<UiImage> list, ref ListSelection<UiImage> selection)
    {
        var toRemove = selection.ToHashSet();
        int index = list.FindIndex(toRemove.Contains);
        if (index < 0) index = list.Count;
        int before = list.Take(index).Count(x => !toRemove.Contains(x));
        list.RemoveAll(toRemove.Contains);
        list.InsertRange(before, newImages);
        selection = ListSelection.From(newImages);
    }
}

/// <summary>
/// Swaps each given page for its replacement, as a single undo step.
/// </summary>
public class ReplaceEachPageMutation(IReadOnlyDictionary<UiImage, UiImage> replacements) : ListMutation<UiImage>
{
    public override void Apply(List<UiImage> list, ref ListSelection<UiImage> selection)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (replacements.TryGetValue(list[i], out var replacement)) list[i] = replacement;
        }
        selection = ListSelection.From(replacements.Values);
    }
}
