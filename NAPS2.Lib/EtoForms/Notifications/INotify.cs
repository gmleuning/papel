namespace NAPS2.EtoForms.Notifications;

public interface INotify : ISaveNotify
{
    void OperationProgress(OperationProgress progress, IOperation op);
    void PagesReordered();
}