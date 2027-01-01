namespace NAPS2.ImportExport;

public class ImportOperation : OperationBase
{
    private readonly FileImporter _fileImporter;

    public ImportOperation(FileImporter fileImporter)
    {
        _fileImporter = fileImporter;

        ProgressTitle = UiStrings.ImportProgress;
        AllowCancel = true;
        AllowBackground = true;
    }

    public bool Start(List<string> filesToImport, Action<ProcessedImage> imageCallback, ImportParams importParams)
    {
        bool oneFile = filesToImport.Count == 1;
        Status = new OperationStatus
        {
            MaxProgress = oneFile ? 0 : filesToImport.Count
        };

        RunAsync(async () =>
        {
            try
            {
                // Copying PDF pages is much faster than rendering them, so we avoid the latter here. The thumbnails are
                // filled in afterwards by the ThumbnailRenderQueue.
                var pdfImportParams = new ImportParams
                {
                    Password = importParams.Password,
                    Slice = importParams.Slice,
                    BarcodeDetectionOptions = importParams.BarcodeDetectionOptions,
                    KeepPdfPages = true
                };
                foreach (var fileName in filesToImport)
                {
                    try
                    {
                        Status.StatusText = string.Format(UiStrings.ImportingFormat, Path.GetFileName(fileName));
                        InvokeStatusChanged();
                        var images = _fileImporter.Import(fileName,
                            IsPdf(fileName) ? pdfImportParams : importParams, oneFile ? ProgressHandler : CancelToken);
                        await foreach (var image in images)
                        {
                            imageCallback(image);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.ErrorException(string.Format(UiStrings.ImportErrorCouldNot, Path.GetFileName(fileName)), ex);
                        InvokeError(string.Format(UiStrings.ImportErrorCouldNot, Path.GetFileName(fileName)), ex);
                    }
                    if (!oneFile)
                    {
                        Status.CurrentProgress++;
                        InvokeStatusChanged();
                    }
                }
                return true;
            }
            finally
            {
                GC.Collect();
            }
        });
        return true;
    }

    private static bool IsPdf(string fileName) =>
        Path.GetExtension(fileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
}