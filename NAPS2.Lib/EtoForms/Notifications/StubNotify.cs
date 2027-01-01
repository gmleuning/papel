namespace NAPS2.EtoForms.Notifications;

public class StubNotify : INotify
{
    public void PdfSaved(string path)
    {
    }

    public void ImagesSaved(int imageCount, string path)
    {
    }

    public void OperationProgress(OperationProgress progress, IOperation op)
    {
    }

    public void PagesReordered()
    {
    }
}
