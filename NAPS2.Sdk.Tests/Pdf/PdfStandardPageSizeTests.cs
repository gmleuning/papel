using NAPS2.ImportExport;
using NAPS2.Pdf;
using NAPS2.Pdf.Pdfium;
using Xunit;

namespace NAPS2.Sdk.Tests.Pdf;

// StandardPageSize is static, so these can't run at the same time as other export tests
[CollectionDefinition(nameof(PdfStandardPageSizeTests), DisableParallelization = true)]
[Collection(nameof(PdfStandardPageSizeTests))]
public class PdfStandardPageSizeTests : ContextualTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportKeptPdfPageOnStandardSheet(bool keepPdfPages)
    {
        var importPath = CopyResourceToFile(PdfResources.image_pdf, "import.pdf");
        var images = await new PdfImporter(ScanningContext).Import(importPath, new ImportParams { KeepPdfPages = keepPdfPages }).ToListAsync();
        var exportPath = Path.Combine(FolderPath, "export.pdf");
        var oldSize = PdfExporter.StandardPageSize;
        PdfExporter.StandardPageSize = () => (595, 842);
        try
        {
            await new PdfExporter(ScanningContext).Export(exportPath, images);
        }
        finally
        {
            PdfExporter.StandardPageSize = oldSize;
        }
        lock (PdfiumNativeLibrary.Instance)
        {
            using var doc = PdfDocument.Load(exportPath);
            using var page = doc.GetPage(0);
            // The image is landscape so the sheet is turned
            Assert.Equal(842, page.Width, 0);
            Assert.Equal(595, page.Height, 0);
        }
    }
}
