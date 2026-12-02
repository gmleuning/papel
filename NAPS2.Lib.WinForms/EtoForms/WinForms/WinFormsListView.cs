using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Eto.WinForms;
using Eto.WinForms.Forms.Menu;
using NAPS2.EtoForms.Widgets;
using NAPS2.WinForms;
using ContextMenu = Eto.Forms.ContextMenu;

namespace NAPS2.EtoForms.WinForms;

public class WinFormsListView<T> : IListView<T> where T : notnull
{
    private const int PageNumberTextPadding = 6;
    private static readonly StringFormat PageNumberLabelFormat = new()
        { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

    private readonly ListView _view;
    private readonly Eto.Forms.Control _viewEtoControl;
    private readonly ListViewBehavior<T> _behavior;

    private ListSelection<T> _selection = ListSelection.Empty<T>();
    private bool _refreshing;
    private ContextMenu? _contextMenu;
    private float _dpiScale = 1f;
    private Eto.Drawing.Size _imageSize = new(48, 48);
    // Blanco: a hairline around each page, a 1px foreground outline when selected, no fills
    private Pen? _defaultPen;
    private Pen? _selectedPen;
    private SolidBrush? _labelBrush;
    private SolidBrush? _mutedLabelBrush;
    private Font? _labelFont;

    public WinFormsListView(ListViewBehavior<T> behavior)
    {
        _behavior = behavior;
        _view = behavior.ScrollOnDrag ? new DragScrollListView() : new ListView();
        _view.MultiSelect = behavior.MultiSelect;

        if (_behavior.Checkboxes)
        {
            _view.View = View.List;
            _view.CheckBoxes = true;
            _view.ItemChecked += OnSelectedIndexChanged;
        }
        else
        {
            _view.View = View.LargeIcon;
            _view.LargeImageList = new ImageList
            {
                ColorDepth = ColorDepth.Depth32Bit,
                TransparentColor = Color.Transparent
            };
            WinFormsHacks.SetControlStyle(_view,
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint,
                true);
            _view.SelectedIndexChanged += OnSelectedIndexChanged;
        }

        _view.AllowDrop = _behavior.AllowDragDrop;
        _view.ItemActivate += OnItemActivate;
        _view.ItemDrag += OnItemDrag;
        _view.DragEnter += OnDragEnter;
        _view.DragDrop += OnDragDrop;
        _view.DragOver += OnDragOver;
        _view.DragLeave += OnDragLeave;
        _view.MouseMove += OnMouseMove;
        _view.MouseLeave += OnMouseLeave;

        _viewEtoControl = Eto.Forms.WinFormsHelpers.ToEto(_view);
        ImageList = UseCustomRendering
            ? new WinFormsImageList<T>.Custom(this, _behavior)
            : !_behavior.Checkboxes
                ? new WinFormsImageList<T>.Native(this, _behavior)
                : new WinFormsImageList<T>.Stub(this, _behavior);
        if (UseCustomRendering)
        {
            _view.OwnerDraw = true;
            _view.DrawItem += CustomRenderItem;
        }

        EtoPlatform.Current.AttachDpiDependency(_viewEtoControl, scale =>
        {
            _dpiScale = scale;
            // Reset internal size based on new scale
            ImageSize = ImageSize;
        });

        UpdateColors();
        _view.ClientSizeChanged += (_, _) => Rearrange();
        _view.HandleCreated +=(_, _) => _behavior.ColorScheme.ColorSchemeChanged += OnColorSchemeChanged;
        _view.HandleDestroyed += (_, _) => _behavior.ColorScheme.ColorSchemeChanged -= OnColorSchemeChanged;
        _view.Disposed += (_, _) => DisposeColors();
    }

    private void OnColorSchemeChanged(object? sender, EventArgs e) => Invoker.Current.Invoke(() =>
    {
        UpdateColors();
        _view.Invalidate();
    });

    private void UpdateColors()
    {
        DisposeColors();
        var colorScheme = _behavior.ColorScheme;
        var back = colorScheme.BackgroundColor.ToSD();
        var fore = colorScheme.ForegroundColor.ToSD();
        _defaultPen = new Pen(Blanco.Mix(back, fore, 0.7), 1);
        _selectedPen = new Pen(Blanco.Mix(back, fore, 0.7), 1);
        _kentoPen = new Pen(Blanco.Seal, Math.Max(1f, (float) Math.Round(1.5f * _dpiScale)));
        _labelBrush = new SolidBrush(fore);
        _mutedLabelBrush = new SolidBrush(fore);
        _labelFont = Blanco.Font(9f);
    }

    private Pen? _kentoPen;

    private void DisposeColors()
    {
        _defaultPen?.Dispose();
        _selectedPen?.Dispose();
        _kentoPen?.Dispose();
        _labelBrush?.Dispose();
        _mutedLabelBrush?.Dispose();
        _labelFont?.Dispose();
    }

    private bool UseCustomRendering => !_behavior.ShowLabels && !_behavior.Checkboxes;

    // Spreads: the back cover is paired with the front cover, then 2·3, 4·5 … Each pair touches at the spine.
    private bool _spreads;
    private int _cellW;
    private int _cellH;

    /// <summary>Lay the pages out as facing pairs (back cover first, then front cover, 2·3, 4·5 …).</summary>
    public bool Spreads
    {
        get => _spreads;
        set
        {
            if (_spreads == value) return;
            _spreads = value;
            _view.AutoArrange = !value;
            if (!value) _view.ArrangeIcons(ListViewAlignment.Top);
            RelayoutSpreads();
            _view.Invalidate();
        }
    }

    private int _thumbPx;
    private int _padPx;
    // Width / height of the widest page seen so far; cells are sized to it so portrait pages sit close together
    private float _pageAspect = 0.7f;

    /// <summary>Sizes each cell to the page shape: the thumbnail height, and the width of the widest page.</summary>
    public void SetPageSpacing(int thumbPx, int padPx)
    {
        _thumbPx = thumbPx;
        _padPx = padPx;
        ApplyPageSpacing();
    }

    private void ApplyPageSpacing()
    {
        if (_thumbPx <= 0) return;
        int labelH = (int) Math.Round((14 + PageNumberTextPadding) * _dpiScale);
        int pageW = (int) Math.Round(Math.Min(_thumbPx, (_thumbPx - labelH) * _pageAspect));
        SetSpacing(pageW + _padPx, _thumbPx + _padPx);
    }

    private void NotePageAspect(float aspect)
    {
        aspect = Math.Clamp(aspect, 0.3f, 1.6f);
        if (aspect <= _pageAspect + 0.01f) return;
        _pageAspect = aspect;
        _view.BeginInvoke(ApplyPageSpacing);
    }

    /// <summary>Sets the size of each item's cell (scaled pixels).</summary>
    public void SetSpacing(int hSpacing, int vSpacing)
    {
        _cellW = hSpacing;
        _cellH = vSpacing;
        WinFormsHacks.SetListSpacing(_view, hSpacing, vSpacing);
        Rearrange();
    }

    /// <summary>
    /// Lays the pages out again for the current cell size and width. Windows keeps the old positions when the
    /// spacing changes, which let a row run on under the Rote.
    /// </summary>
    private void Rearrange()
    {
        if (_spreads)
        {
            RelayoutSpreads();
        }
        else if (_view.IsHandleCreated && _view.Items.Count > 0)
        {
            _view.ArrangeIcons(ListViewAlignment.Top);
        }
    }

    /// <summary>The order pages are shown in as spreads: the last page (back cover) first, then 1, 2, 3 …</summary>
    private int SlotOf(int index, int count) => count <= 1 ? index : index == count - 1 ? 0 : index + 1;

    private void RelayoutSpreads()
    {
        if (!_spreads || _cellW <= 0 || _cellH <= 0) return;
        int count = Items.Count;
        if (count == 0) return;
        int margin = (int) Math.Round(14 * _dpiScale);
        int pairGap = (int) Math.Round(18 * _dpiScale);
        int pairW = 2 * _cellW;
        int perRow = Math.Max(1, (_view.ClientSize.Width - 2 * margin + pairGap) / (pairW + pairGap));
        _view.BeginUpdate();
        for (int i = 0; i < count; i++)
        {
            int slot = SlotOf(i, count);
            int pair = slot / 2, side = slot % 2;
            int x = margin + pair % perRow * (pairW + pairGap) + side * _cellW;
            int y = margin / 2 + pair / perRow * _cellH;
            var pos = new Point(x, y);
            if (Items[i].Position != pos) Items[i].Position = pos;
        }
        _view.EndUpdate();
        _view.Invalidate();
    }

    /// <summary>
    /// The red selection frame: one square box around the page and its number, with a little air on every side.
    /// </summary>
    private void DrawSelectionFrame(Graphics g, Rectangle page, float labelBottom, float labelRight)
    {
        float pad = 5 * _dpiScale;
        float left = page.Left - pad, top = page.Top - pad;
        float right = Math.Max(page.Right, labelRight) + pad;
        float bottom = Math.Max(page.Bottom, labelBottom) + pad;
        var old = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        g.DrawRectangle(_kentoPen!, left, top, right - left, bottom - top);
        g.SmoothingMode = old;
    }

    private void CustomRenderItem(object? sender, DrawListViewItemEventArgs e)
    {
        var image = ImageList.Get(e.Item);
        int imageSizeW = (int) Math.Round(_imageSize.Width * _dpiScale);
        int imageSizeH = (int) Math.Round(_imageSize.Height * _dpiScale);
        if (_behavior.ShowPageNumbers)
        {
            int tp = (int) Math.Round(PageNumberTextPadding * _dpiScale);
            int count = Items.Count;

            // Page numbers sit small at the bottom left, so the image is offset to make room for them
            int n = e.ItemIndex + 1;
            int slot = _spreads ? SlotOf(e.ItemIndex, count) : 0;
            bool rightPage = _spreads && slot % 2 == 1;
            // One label per spread, under its left page
            string label;
            if (!_spreads) label = n.ToString();
            else if (rightPage) label = "";
            else if (slot == 0 && count > 1) label = $"{count} · 1   BACK · FRONT";
            else if (slot + 1 < count) label = $"{n} · {n + 1}";
            else label = n.ToString();
            SizeF textSize = e.Graphics.MeasureString("0", _labelFont!);
            int textOffset = (int) (textSize.Height + tp);

            NotePageAspect(image.Width / (float) image.Height);
            float scaleHeight = (float) (imageSizeH - textOffset) / image.Height;
            float scaleWidth = (float) imageSizeW / image.Width;

            float scale = Math.Min(scaleWidth, scaleHeight);
            int height = (int) Math.Round(image.Height * scale);
            int width = (int) Math.Round(image.Width * scale);

            int cellLeft = e.Bounds.Left;
            int cellW = _spreads && _cellW > 0 ? _cellW : e.Bounds.Width;
            // In spreads the two pages meet at the spine: the left page hugs its right edge and vice versa
            var x = !_spreads ? e.Bounds.Left + (e.Bounds.Width - width) / 2
                : rightPage ? cellLeft
                : cellLeft + cellW - width;
            var y = e.Bounds.Top + (e.Bounds.Height - height - textOffset) / 2;

            e.Graphics.DrawImage(image, new Rectangle(x, y, width, height));
            e.Graphics.DrawRectangle(_defaultPen!, x, y, width - 1, height - 1);
            float labelRight = x, labelBottom = y + height;
            if (label != "")
            {
                var labelSize = e.Graphics.MeasureString(label, _labelFont!);
                var labelRect = new RectangleF(x, y + height + tp, labelSize.Width + 2, textSize.Height);
                e.Graphics.DrawString(label, _labelFont!, _labelBrush!, labelRect,
                    new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.None });
                labelRight = labelRect.Right;
                labelBottom = labelRect.Bottom;
            }
            if (e.Item.Selected)
            {
                DrawSelectionFrame(e.Graphics, new Rectangle(x, y, width, height), labelBottom, labelRight);
            }
        }
        else
        {
            // The basic no-page-numbers drawing path
            int width, height;
            if (image.Width > image.Height)
            {
                width = imageSizeW;
                height = (int) Math.Round(width * (image.Height / (double) image.Width));
            }
            else
            {
                height = imageSizeH;
                width = (int) Math.Round(height * (image.Width / (double) image.Height));
            }
            var x = e.Bounds.Left + (e.Bounds.Width - width) / 2;
            var y = e.Bounds.Top + (e.Bounds.Height - height) / 2;

            e.Graphics.DrawImage(image, new Rectangle(x, y, width, height));
            e.Graphics.DrawRectangle(e.Item.Selected ? _selectedPen! : _defaultPen!, x - 1, y - 1, width + 1,
                height + 1);
        }
    }

    public Eto.Drawing.Size ImageSize
    {
        get => _imageSize;
        set
        {
            _imageSize = value;
            if (_view.LargeImageList != null)
            {
                int w = (int) Math.Round(_imageSize.Width * _dpiScale);
                int h = (int) Math.Round(_imageSize.Height * _dpiScale);
                WinFormsHacks.SetImageSize(_view.LargeImageList!, new Size(w, h));
            }
        }
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        var data = e.Data.ToEto();
        // TODO: Figure out why .Contains is not working correctly on net9
        try
        {
            if (data.Contains(_behavior.CustomDragDataType) && _behavior.AllowDragDrop)
            {
                e.Effect = _behavior.GetCustomDragEffect(data.GetData(_behavior.CustomDragDataType)).ToSwf();
                return;
            }
        }
        catch (COMException)
        {
        }
        if (data.Contains("FileDrop") && _behavior.AllowFileDrop)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    public Eto.Forms.Control Control => _viewEtoControl;

    public ContextMenu? ContextMenu
    {
        get => _contextMenu;
        set
        {
            _contextMenu = value;
            _view.ContextMenuStrip = (_contextMenu?.Handler as ContextMenuHandler)?.Control;
        }
    }

    public ListView NativeControl => _view;

    public event EventHandler? SelectionChanged;

    public event EventHandler? ItemClicked;

    public event EventHandler<DropEventArgs>? Drop;

    private ListView.ListViewItemCollection Items => _view.Items;

    private WinFormsImageList<T> ImageList { get; }

    public void SetItems(IEnumerable<T> items)
    {
        if (_refreshing)
        {
            throw new InvalidOperationException();
        }
        _refreshing = true;
        Items.Clear();
        ImageList.Clear();
        foreach (var item in items)
        {
            var listViewItem = Items.Add(GetLabel(item));
            listViewItem.Tag = item;
            ImageList.Append(item, listViewItem);
        }
        SetSelectedItems();
        _refreshing = false;
        RelayoutSpreads();
    }

    private void SetSelectedItems()
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (_behavior.Checkboxes)
            {
                Items[i].Checked = Selection.Contains((T) Items[i].Tag!);
            }
            else
            {
                Items[i].Selected = Selection.Contains((T) Items[i].Tag!);
            }
        }
    }

    public void RegenerateImages()
    {
        if (_refreshing || Items.Count == 0)
        {
            return;
        }
        if (!UseCustomRendering)
        {
            // TODO: Not sure why but this gets glitchy unless we reset the items too
            Invoker.Current.InvokeDispatch(() =>
                SetItems(_view.Items.Cast<ListViewItem>().Select(x => (T) x.Tag!).ToList()));
            return;
        }
        _refreshing = true;
        _view.BeginUpdate();
        ImageList.Clear();

        var images = new List<Image>();
        foreach (ListViewItem listViewItem in Items)
        {
            var item = (T) listViewItem.Tag!;
            images.Add(ImageList.PartialAppend(item));
        }
        ImageList.FinishPartialAppends(images);

        _view.EndUpdate();
        _refreshing = false;
    }

    public void ApplyDiffs(ListViewDiffs<T> diffs)
    {
        if (_refreshing)
        {
            throw new InvalidOperationException();
        }
        _refreshing = true;
        _view.BeginUpdate();

        // TODO: We might want to make the differ even smarter. e.g. maybe it can generate an arbitrary order of operations that minimizes update cost
        // example: clear then append 1 instead of delete all but 1
        var originalItemsList = Items.OfType<ListViewItem>().Select(x => (T) x.Tag!).ToList();
        var originalItemsSet = new HashSet<T>(originalItemsList);
        if (!diffs.AppendOperations.Any() && !diffs.ReplaceOperations.Any() &&
            diffs.TrimOperations.Any(x => x.Count == Items.Count))
        {
            ImageList.Clear();
            Items.Clear();
        }
        else
        {
            foreach (var append in diffs.AppendOperations)
            {
                // TODO: We want to use the thumbnail bitmap from the ImageRenderState, though we need to consider lifetime/disposal
                // TODO: Use AddRange instead?
                // TODO: Add this to the new ImageListViewBehavior
                //  _thumbnailProvider.GetThumbnail(append.Image.Source, ThumbnailSize)
                var listViewItem = Items.Add(GetLabel(append.Item));
                listViewItem.Tag = append.Item;
                ImageList.Append(append.Item, listViewItem);
            }
            foreach (var replace in diffs.ReplaceOperations)
            {
                // TODO: This seems to have some race condition (errors when changing languages while thumbnails render)
                Items[replace.Index].Tag = replace.Item;
                ImageList.Replace(replace.Item, replace.Index);
            }
            foreach (var trim in diffs.TrimOperations)
            {
                for (int i = 0; i < trim.Count; i++)
                {
                    Items.RemoveAt(Items.Count - 1);
                    ImageList.DeleteFromEnd();
                }
            }
        }
        SetSelectedItems();
        var newItemsList = Items.OfType<ListViewItem>().Select(x => (T) x.Tag!).ToList();
        var newItemsSet = new HashSet<T>(newItemsList);
        if (originalItemsSet.SetEquals(newItemsSet) && !originalItemsList.SequenceEqual(newItemsList))
        {
            ScrollToSelection();
        }
        _view.EndUpdate();
        _view.Invalidate();
        _refreshing = false;
        // Appending or trimming changes which page is the back cover, so every position moves
        RelayoutSpreads();
    }

    private void ScrollToSelection()
    {
        // If selection is empty (e.g. after interleave), this scrolls to top
        _view.EnsureVisible(_view.SelectedIndices.OfType<int>().LastOrDefault());
        _view.EnsureVisible(_view.SelectedIndices.OfType<int>().FirstOrDefault());
    }

    public ListSelection<T> Selection
    {
        get => _selection;
        set
        {
            if (_selection == value)
            {
                return;
            }
            _selection = value ?? throw new ArgumentNullException(nameof(value));
            if (!_refreshing)
            {
                _refreshing = true;
                SetSelectedItems();
                _refreshing = false;
            }
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private string GetLabel(T item) => _behavior.ShowLabels ? _behavior.GetLabel(item) : "";

    private void OnSelectedIndexChanged(object? sender, EventArgs e)
    {
        if (!_refreshing)
        {
            _refreshing = true;
            var items = _behavior.Checkboxes
                ? _view.CheckedItems.Cast<ListViewItem>()
                : _view.SelectedItems.Cast<ListViewItem>();
            Selection = ListSelection.From(items.Select(x => (T) x.Tag!));
            _refreshing = false;
        }
    }

    private void OnItemActivate(object? sender, EventArgs e)
    {
        ItemClicked?.Invoke(this, EventArgs.Empty);
    }

    private void OnItemDrag(object? sender, ItemDragEventArgs e)
    {
        // A right-button drag would swallow the click that opens the page menu
        if (!_behavior.AllowDragDrop || e.Button != MouseButtons.Left)
        {
            return;
        }
        // Provide drag data
        if (Selection.Count > 0)
        {
            var dataObject = new DataObject();
            dataObject.SetData(_behavior.CustomDragDataType, _behavior.SerializeCustomDragData(Selection.ToArray()));
            _view.DoDragDrop(dataObject, DragDropEffects.Move | DragDropEffects.Copy);
        }
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        var index = GetDragIndex(e);
        _view.InsertionMark.Index = -1;
        if (index != -1)
        {
            var data = e.Data.ToEto();
            // TODO: Figure out why .Contains is not working correctly on net9
            try
            {
                if (data.Contains(_behavior.CustomDragDataType))
                {
                    Drop?.Invoke(this, new DropEventArgs(index, data.GetData(_behavior.CustomDragDataType)));
                }
            }
            catch (COMException)
            {
            }
            try
            {
                if (data.Contains("FileDrop"))
                {
                    var filePaths = (string[]) e.Data!.GetData(DataFormats.FileDrop)!;
                    Drop?.Invoke(this, new DropEventArgs(index, filePaths));
                }
            }
            catch (COMException)
            {
            }
        }
    }

    private void OnDragLeave(object? sender, EventArgs e)
    {
        _view.InsertionMark.Index = -1;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.Effect == DragDropEffects.Move && Items.Count > 0)
        {
            var index = GetDragIndex(e);
            if (index == Items.Count)
            {
                _view.InsertionMark.Index = index - 1;
                _view.InsertionMark.AppearsAfterItem = true;
            }
            else
            {
                _view.InsertionMark.Index = index;
                _view.InsertionMark.AppearsAfterItem = false;
            }
        }
    }

    private int GetDragIndex(DragEventArgs e)
    {
        if (Items.Count == 0)
        {
            return 0;
        }
        Point cp = _view.PointToClient(new Point(e.X, e.Y));
        ListViewItem? dragToItem = _view.GetItemAt(cp.X, cp.Y);
        if (dragToItem == null)
        {
            var items = Items.Cast<ListViewItem>().ToList();
            var minY = items.Select(x => x.Bounds.Top).Min();
            var maxY = items.Select(x => x.Bounds.Bottom).Max();
            if (cp.Y < minY)
            {
                cp.Y = minY;
            }
            if (cp.Y > maxY)
            {
                cp.Y = maxY;
            }
            var row = items.Where(x => x.Bounds.Top <= cp.Y && x.Bounds.Bottom >= cp.Y).OrderBy(x => x.Bounds.X)
                .ToList();
            dragToItem = row.FirstOrDefault(x => x.Bounds.Right >= cp.X) ?? row.LastOrDefault();
        }
        if (dragToItem == null)
        {
            return -1;
        }
        int dragToIndex = dragToItem.Index;
        if (cp.X > (dragToItem.Bounds.X + dragToItem.Bounds.Width / 2))
        {
            dragToIndex++;
        }
        return dragToIndex;
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (_behavior.UseHandCursor)
        {
            _view.Cursor = _view.GetItemAt(e.X, e.Y) == null ? Cursors.Default : Cursors.Hand;
        }
    }

    private void OnMouseLeave(object? sender, EventArgs e)
    {
        if (_behavior.UseHandCursor)
        {
            _view.Cursor = Cursors.Default;
        }
    }
}