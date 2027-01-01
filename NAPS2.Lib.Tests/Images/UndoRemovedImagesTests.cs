using NAPS2.Papel;
using NAPS2.Sdk.Tests;
using Xunit;

namespace NAPS2.Lib.Tests.Images;

public class UndoRemovedImagesTests : ContextualTests
{
    private UiImage Page() => new(CreateScannedImage());

    private static UiImageList ListOf(params UiImage[] pages)
    {
        var list = new UiImageList();
        foreach (var page in pages)
        {
            list.Mutate(new ListMutation<UiImage>.Append(page), isPassiveInteraction: true);
        }
        return list;
    }

    [Fact]
    public async Task UndoRedoDelete()
    {
        UiImage a = Page(), b = Page(), c = Page();
        var list = ListOf(a, b, c);
        Assert.False(list.CanUndo);

        list.Mutate(new ListMutation<UiImage>.DeleteSelected(), ListSelection.Of(b));
        Assert.Equal([a, c], list.Images);

        await list.Undo();
        Assert.Equal([a, b, c], list.Images);
        Assert.False(b.IsDisposed);
        using (var image = b.GetClonedImage()) image.Render().Dispose();
        Assert.Equal(ListSelection.Of(b), list.Selection);

        await list.Redo();
        Assert.Equal([a, c], list.Images);
        await list.Undo();
        Assert.Equal([a, b, c], list.Images);
    }

    [Fact]
    public async Task UndoReplace()
    {
        UiImage a = Page(), b = Page(), n1 = Page(), n2 = Page();
        var list = ListOf(a, b);

        list.Mutate(new ReplacePagesMutation([n1, n2]), ListSelection.Of(a));
        Assert.Equal([n1, n2, b], list.Images);
        await list.Undo();
        Assert.Equal([a, b], list.Images);
        await list.Redo();
        Assert.Equal([n1, n2, b], list.Images);
    }

    [Fact]
    public async Task UndoKeepsPagesImportedSince()
    {
        UiImage a = Page(), b = Page(), c = Page(), imported = Page();
        var list = ListOf(a, b, c);

        list.Mutate(new ListMutation<UiImage>.DeleteSelected(), ListSelection.Of(b));
        list.Mutate(new ListMutation<UiImage>.Append(imported), isPassiveInteraction: true);
        await list.Undo();
        Assert.Equal([a, b, c, imported], list.Images);
        await list.Redo();
        Assert.Equal([a, c, imported], list.Images);
    }

    [Fact]
    public async Task UndoClearKeepsPagesImportedSince()
    {
        UiImage a = Page(), b = Page(), imported = Page();
        var list = ListOf(a, b);

        list.Mutate(new ListMutation<UiImage>.DeleteAll());
        list.Mutate(new ListMutation<UiImage>.Append(imported), isPassiveInteraction: true);
        await list.Undo();
        Assert.Equal([a, b, imported], list.Images);
        await list.Redo();
        Assert.Equal([imported], list.Images);
    }

    [Fact]
    public async Task ReplaceEachIsOneUndoStep()
    {
        var pages = Enumerable.Range(0, 30).Select(_ => Page()).ToArray();
        var list = ListOf(pages);

        list.Mutate(new ReplaceEachPageMutation(pages.ToDictionary(x => x, _ => Page())));
        Assert.Empty(list.Images.Intersect(pages));
        await list.Undo();
        Assert.Equal(pages, list.Images);
        Assert.False(list.CanUndo);
    }

    [Fact]
    public void RemovedImagesDisposedOnceUnreachable()
    {
        UiImage a = Page(), b = Page();
        var list = ListOf(a, b);

        list.Mutate(new ListMutation<UiImage>.DeleteSelected(), ListSelection.Of(a));
        Assert.False(a.IsDisposed);
        for (int i = 1; i < 20; i++)
        {
            list.Mutate(new ImageListMutation.RotateFlip(90), ListSelection.Of(b));
        }
        Assert.False(a.IsDisposed);
        list.Mutate(new ImageListMutation.RotateFlip(90), ListSelection.Of(b));
        Assert.True(a.IsDisposed);
        Assert.False(b.IsDisposed);
    }

    [Fact]
    public async Task UndoneReplacementDisposedWhenRedoIsLost()
    {
        UiImage a = Page(), replacement = Page();
        var list = ListOf(a);

        list.Mutate(new ReplacePagesMutation([replacement]), ListSelection.Of(a));
        await list.Undo();
        Assert.False(replacement.IsDisposed);
        list.Mutate(new ImageListMutation.RotateFlip(90), ListSelection.Of(a));
        Assert.True(replacement.IsDisposed);
        Assert.False(a.IsDisposed);
    }

    [Fact]
    public void ClearUndoStackDisposesRemoved()
    {
        UiImage a = Page(), b = Page();
        var list = ListOf(a, b);
        list.Mutate(new ListMutation<UiImage>.DeleteSelected(), ListSelection.Of(a));
        list.ClearUndoStack();
        Assert.True(a.IsDisposed);
        Assert.False(b.IsDisposed);
    }

    [Fact]
    public async Task DeleteSplitPageThenUndoBoth()
    {
        UiImage left = Page(), page = Page();
        var list = ListOf(page);
        var old = page.TransformState;
        CropTransform t1 = new(0, 50, 0, 0, 100, 100), t2 = new(50, 0, 0, 0, 100, 100);
        left.AddTransform(t1);
        page.AddTransform(t2);
        list.Mutate(new ListMutation<UiImage>.InsertBefore(left, page), updateUndoStack: false);
        list.PushUndoElement(new SplitUndoElement(list, left, page, old, t1, t2));

        list.Mutate(new ListMutation<UiImage>.DeleteSelected(), ListSelection.Of(left));
        await list.Undo();
        Assert.Equal([left, page], list.Images);
        await list.Undo();
        Assert.Equal([page], list.Images);
        Assert.Equal(old, page.TransformState);
        await list.Redo();
        Assert.Equal([left, page], list.Images);
        await list.Redo();
        Assert.Equal([page], list.Images);
    }
}
