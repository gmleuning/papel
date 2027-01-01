namespace NAPS2.Images;

/// <summary>
/// An undo element that may put images back in the list. The images it holds must not be disposed while it can still be
/// undone or redone.
/// </summary>
public interface IImageHoldingUndoElement : IUndoElement
{
    IEnumerable<UiImage> HeldImages { get; }
}
