using NAPS2.Papel;
using NAPS2.Ocr;
using NAPS2.Pdf;
using NAPS2.Sdk.Tests.Asserts;
using NAPS2.Sdk.Tests;
using Xunit;

namespace NAPS2.Lib.Tests.Papel;

public class OcrStripperTests(ITestOutputHelper output) : ContextualTests(output)
{
    private static string Resource(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "NAPS2.Sdk.Tests"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "NAPS2.Sdk.Tests", "Resources", name);
    }

    private static int CountLines(string pdfPath) => PdfTextLayout.ReadLines(pdfPath).Sum(p => p.Lines.Count);

    [Fact]
    public async Task StripsOcrLayerFromScannedPdf()
    {
        // A scanned page saved with OCR, as Save PDF writes it: the image plus an invisible text layer
        SetUpFakeOcr(ifNoMatch: "Hello world", delay: 0, splitWords: true);
        var source = Path.Combine(FolderPath, "ocr.pdf");
        using (var scanned = CreateScannedImage())
        {
            await new PdfExporter(ScanningContext).Export(source, [scanned], ocrParams: new OcrParams("eng"));
        }
        Assert.True(CountLines(source) > 0, "fixture should have an OCR text layer");

        var images = await new PdfImporter(ScanningContext).Import(source).ToListAsync();
        var stripped = images.Select(i => OcrStripper.StripPage(ScanningContext, i)).ToList();
        Assert.All(stripped, Assert.NotNull);

        var outPath = Path.Combine(FolderPath, "stripped.pdf");
        await new PdfExporter(ScanningContext).Export(outPath, stripped!);
        Assert.Equal(0, CountLines(outPath));

        // The page itself (the scanned image) is still there and looks the same
        using var before = images[0].Render();
        using var after = stripped[0]!.Render();
        ImageAsserts.Similar(before, after);
    }

    [Fact]
    public async Task LeavesVisibleTextAlone()
    {
        var source = Resource("word_generated_pdf.pdf");
        Assert.True(CountLines(source) > 0);

        var images = await new PdfImporter(ScanningContext).Import(source).ToListAsync();
        Assert.All(images, i => Assert.Null(OcrStripper.StripPage(ScanningContext, i)));
    }
}
