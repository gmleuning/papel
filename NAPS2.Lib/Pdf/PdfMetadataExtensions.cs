using NAPS2.ImportExport;

namespace NAPS2.Pdf;

internal static class PdfMetadataExtensions
{
    public static PdfMetadata Substitute(this PdfMetadata metadata, NameManager nameManager,
        DateTime? dateTime = null)
    {
        var context = new NameContext { DateTime = dateTime ?? DateTime.Now, IsFilePath = false };
        metadata = metadata.WithoutLegacy();
        return metadata with
        {
            Author = nameManager.Get(metadata.Author, context),
            Creator = nameManager.Get(metadata.Creator, context),
            Keywords = nameManager.Get(metadata.Keywords, context),
            Subject = nameManager.Get(metadata.Subject, context),
            Title = nameManager.Get(metadata.Title, context)
        };
    }

    /// <summary>Clears the values saved by older (NAPS2) settings: "Scanned Image", "NAPS2" and the like.</summary>
    public static PdfMetadata WithoutLegacy(this PdfMetadata metadata) => metadata with
    {
        Title = Legacy(metadata.Title, ""),
        Subject = Legacy(metadata.Subject, ""),
        Author = Legacy(metadata.Author, ""),
        Creator = Legacy(metadata.Creator, "Papel")
    };

    private static string Legacy(string? value, string replacement) =>
        value is "Scanned Image" or "NAPS2" or "Not Another PDF Scanner" ? replacement : value ?? "";
}
