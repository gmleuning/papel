using NAPS2.Scan;

namespace NAPS2.ImportExport;

/// <summary>
/// Additional parameters for importing files (e.g. PDF password, barcode detection, thumbnail rendering).
/// </summary>
public class ImportParams
{
    public ImportParams()
    {
        Slice = Slice.Default;
    }

    public string? Password { get; set; }

    public Slice Slice { get; set; }

    public BarcodeDetectionOptions BarcodeDetectionOptions { get; set; } = new BarcodeDetectionOptions();

    public int? ThumbnailSize { get; set; }

    /// <summary>
    /// If true, every PDF page is stored as a PDF page. By default, pages that only have a single image (e.g. scans) are
    /// stored as an image file instead, which is much slower as the image has to be decoded and re-encoded.
    /// </summary>
    public bool KeepPdfPages { get; set; }
}