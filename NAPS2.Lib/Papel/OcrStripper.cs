using NAPS2.EtoForms.Notifications;
using NAPS2.Pdf.Pdfium;
using NAPS2.Scan;

namespace NAPS2.Papel;

/// <summary>
/// "Strip OCR": removes the invisible text layer (what OCR adds) from pages that are kept as original PDF pages.
/// Visible text in born-digital PDFs is left alone; only text drawn in the invisible render mode is removed.
/// </summary>
public class OcrStripper
{
    private readonly ScanningContext _scanningContext;
    private readonly Naps2Config _config;
    private readonly UiImageList _imageList;
    private readonly NotificationManager _notificationManager;

    public OcrStripper(ScanningContext scanningContext, Naps2Config config, UiImageList imageList,
        NotificationManager notificationManager)
    {
        _scanningContext = scanningContext;
        _config = config;
        _imageList = imageList;
        _notificationManager = notificationManager;
    }

    public async Task StripSelected()
    {
        var targets = _imageList.Images.Where(_imageList.Selection.Contains).ToList();
        if (targets.Count == 0) targets = _imageList.Images.ToList();
        if (targets.Count == 0) return;

        var progress = new PapelProgress(_notificationManager, $"Stripping OCR from {targets.Count} page(s)…");
        try
        {
            var results = await Task.Run(() =>
            {
                var list = new List<(UiImage original, UiImage stripped)>();
                foreach (var target in targets)
                {
                    using var processed = target.GetClonedImage();
                    var stripped = StripPage(_scanningContext, processed);
                    if (stripped != null)
                    {
                        list.Add((target, new UiImage(stripped)));
                    }
                }
                return list;
            });

            if (results.Count > 0)
            {
                Invoker.Current.Invoke(() =>
                {
                    foreach (var (original, stripped) in results)
                    {
                        _imageList.Mutate(new ReplacePagesMutation([stripped]), ListSelection.Of(original));
                    }
                    _imageList.UpdateSelection(ListSelection.From(results.Select(r => r.stripped)));
                });
            }

            var message = results.Count == 0
                ? "No OCR text found on these pages"
                : $"Stripped OCR text from {results.Count} page(s)";
            if (_config.DefaultOcrParams().LanguageCode != null)
            {
                message += ". OCR on save is still on, so saving will add it back (turn it off under OCR)";
            }
            Notify(message);
        }
        catch (Exception ex)
        {
            Log.ErrorException("Strip OCR failed", ex);
            Notify("Strip OCR failed: " + ex.Message);
        }
        finally
        {
            progress.Close();
        }
    }

    /// <summary>
    /// Returns a copy of the page with its invisible text removed, or null if the page isn't a PDF page or has no
    /// invisible text.
    /// </summary>
    internal static ProcessedImage? StripPage(ScanningContext scanningContext, ProcessedImage image)
    {
        MemoryStream output;
        lock (PdfiumNativeLibrary.Instance)
        {
            PdfDocument doc;
            switch (image.Storage)
            {
                case ImageFileStorage fileStorage
                    when Path.GetExtension(fileStorage.FullPath).Equals(".pdf", StringComparison.OrdinalIgnoreCase):
                    doc = PdfDocument.Load(fileStorage.FullPath);
                    break;
                case ImageMemoryStorage { TypeHint: ".pdf" } memoryStorage:
                    doc = PdfDocument.Load(memoryStorage.Stream);
                    break;
                default:
                    return null;
            }
            using (doc)
            {
                int removed = 0;
                for (int p = 0; p < doc.PageCount; p++)
                {
                    using var page = doc.GetPage(p);
                    int pageRemoved = 0;
                    for (int i = page.ObjectCount - 1; i >= 0; i--)
                    {
                        var obj = page.GetObject(i);
                        if (obj.IsText && obj.TextRenderMode == TextRenderMode.Invisible)
                        {
                            page.RemoveObject(obj);
                            pageRemoved++;
                        }
                    }
                    if (pageRemoved > 0) page.GenerateContent();
                    removed += pageRemoved;
                }
                if (removed == 0) return null;
                output = new MemoryStream();
                doc.Save(output);
            }
        }

        var storage = new ImageMemoryStorage(output, ".pdf");
        var stripped = scanningContext.CreateProcessedImage(storage, image.Metadata.Lossless,
            image.Metadata.Quality, image.Metadata.PageSize, image.TransformState.Transforms);
        return stripped.WithPostProcessingData(image.PostProcessingData, true);
    }

    private void Notify(string message) =>
        Invoker.Current.InvokeDispatch(() => _notificationManager.Show(new PapelMessageNotification(message)));
}
