namespace NAPS2.Images;

/// <summary>
/// Undoes/redoes a change that added and/or removed images (e.g. delete, or replacing a page with an edited one).
/// </summary>
internal class ReplaceListUndoElement(
    UiImageList imageList,
    List<UiImage> before,
    List<UiImage> after)
    : IImageHoldingUndoElement
{
    public IEnumerable<UiImage> HeldImages => before.Concat(after);

    public void ApplyUndo() => imageList.Mutate(new RestoreMutation(after, before), updateUndoStack: false);

    public void ApplyRedo() => imageList.Mutate(new RestoreMutation(before, after), updateUndoStack: false);

    /// <summary>
    /// Changes the list from one state to another. Images that are in neither state (i.e. that were scanned or imported
    /// in the meantime, which isn't tracked for undo) are kept after whichever image they currently follow.
    /// </summary>
    private class RestoreMutation(List<UiImage> from, List<UiImage> to) : ListMutation<UiImage>
    {
        public override void Apply(List<UiImage> list, ref ListSelection<UiImage> selection)
        {
            var known = new HashSet<UiImage>(from.Concat(to));
            var target = to.Where(x => !x.IsDisposed).ToList();
            var targetSet = new HashSet<UiImage>(target);
            var current = new HashSet<UiImage>(list);

            var leading = new List<UiImage>();
            var following = new Dictionary<UiImage, List<UiImage>>();
            UiImage? anchor = null;
            foreach (var image in list)
            {
                if (targetSet.Contains(image))
                {
                    anchor = image;
                }
                else if (!known.Contains(image))
                {
                    var extras = anchor == null ? leading : following.GetOrSet(anchor, () => []);
                    extras.Add(image);
                }
            }

            list.Clear();
            // If everything had been deleted, then anything new was added after the restored images
            if (from.Count > 0) list.AddRange(leading);
            foreach (var image in target)
            {
                list.Add(image);
                if (following.TryGetValue(image, out var extras)) list.AddRange(extras);
            }
            if (from.Count == 0) list.AddRange(leading);

            var restored = target.Where(x => !current.Contains(x)).ToList();
            if (restored.Count > 0)
            {
                selection = ListSelection.From(restored);
            }
        }
    }
}
