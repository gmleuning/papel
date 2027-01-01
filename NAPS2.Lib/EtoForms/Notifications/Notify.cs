namespace NAPS2.EtoForms.Notifications;

public class Notify : INotify
{
    private readonly NotificationManager _notificationManager;
    private readonly UiImageList _imageList;

    public Notify(NotificationManager notificationManager, UiImageList imageList)
    {
        _notificationManager = notificationManager;
        _imageList = imageList;
    }

    public void PdfSaved(string path)
    {
        _notificationManager.Show(new SaveNotification(UiStrings.PdfSaved, path));
    }

    public void ImagesSaved(int imageCount, string path)
    {
        var title = imageCount == 1
            ? UiStrings.ImageSaved
            : string.Format(UiStrings.ImagesSaved, imageCount);
        _notificationManager.Show(new SaveNotification(title, path));
    }

    public void OperationProgress(OperationProgress progress, IOperation op)
    {
        _notificationManager.Show(new ProgressNotification(progress, op));
    }

    public void PagesReordered()
    {
        _notificationManager.Show(new ReorderNotification(_imageList));
    }
}