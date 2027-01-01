using System.Threading;
using Eto.Forms;
using NAPS2.EtoForms.Layout;
using NAPS2.EtoForms.Widgets;

namespace NAPS2.EtoForms.Ui;

public abstract class UnaryImageEditor(
    Naps2Config config,
    UiImageList imageList,
    ThumbnailController thumbnailController)
    : ImageEditor(config, imageList, thumbnailController)
{
    private readonly CheckBox _applyToSelected = new();
    private readonly Button _revert = C.Button(UiStrings.Revert);

    private static readonly TimeSpan OverlayRefreshInterval = TimeSpan.FromMilliseconds(300);

    private readonly object _previewLock = new();
    private CancellationTokenSource? _overlayCts;
    private IMemoryImage? _overlay;

    protected IMemoryImage? WorkingImage { get; set; }

    protected int RealImageWidth { get; private set; }

    protected int RealImageHeight { get; private set; }

    protected SliderWithTextBox[] Sliders { get; set; } = [];

    protected bool CanScaleWorkingImage { get; set; } = true;

    /// <summary>
    /// Papel: whether, when applying to several pages at once, the preview shows all of them laid over each other (the
    /// darkest ink wins). That way a crop or split that suits every page can be seen even if they aren't aligned.
    /// </summary>
    protected bool OverlaySelectedPages { get; init; }

    protected abstract List<Transform> Transforms { get; }

    protected override void OnInitialize()
    {
        _applyToSelected.Text = string.Format(UiStrings.ApplyToSelected, SelectedImages.Count);
        _applyToSelected.Checked = Config.Get(c => c.ApplyToAllSelected);
        _applyToSelected.CheckedChanged +=
            (_, _) =>
            {
                Config.User.Set(c => c.ApplyToAllSelected, _applyToSelected.IsChecked());
                if (!OverlaySelectedPages) return;
                MaybeStartOverlay();
                UpdatePreviewBox();
            };
        _revert.Click += (_, _) =>
        {
            Revert();
            UpdatePreviewBox();
        };
        foreach (var slider in Sliders)
        {
            slider.ValueChanged += UpdatePreviewBox;
        }
        base.OnInitialize();
        MaybeStartOverlay();
    }

    public override void Dispose()
    {
        _overlayCts?.Cancel();
        base.Dispose();
        lock (_previewLock)
        {
            _overlay?.Dispose();
            _overlay = null;
            WorkingImage?.Dispose();
            WorkingImage = null;
        }
    }

    protected override void SetDefaultFocus()
    {
        if (!Sliders.Any())
        {
            base.SetDefaultFocus();
        }
    }

    protected override LayoutElement CreateControls()
    {
        return L.Column([
            ..Sliders.Select(x => (LayoutElement) x),
            ApplyToSelectedControl
        ]);
    }

    protected LayoutElement ApplyToSelectedControl => SelectedImages.Count > 1 ? _applyToSelected : C.None();

    protected override LayoutElement CreateExtraButtons() => _revert;

    protected List<UiImage> ImagesToTransform => _applyToSelected.IsChecked() ? SelectedImages : [Image];

    protected override IMemoryImage RenderPreview()
    {
        var result = WorkingImage!.Clone();
        return result.PerformAllTransforms(Transforms);
    }

    /// <summary>
    /// Gets the untransformed preview: the selected pages laid over each other if applicable, or else just the page.
    /// </summary>
    protected IMemoryImage CloneSelectedPagesPreview()
    {
        lock (_previewLock)
        {
            return (ImagesToTransform.Count > 1 && _overlay != null ? _overlay : WorkingImage!).Clone();
        }
    }

    private void MaybeStartOverlay()
    {
        if (!OverlaySelectedPages || _overlayCts != null || ImagesToTransform.Count < 2 || WorkingImage == null) return;
        _overlayCts = new CancellationTokenSource();
        var cancelToken = _overlayCts.Token;
        IMemoryImage overlay;
        lock (_previewLock)
        {
            overlay = WorkingImage.CopyWithPixelFormat(ImagePixelFormat.RGB24);
        }
        var others = SelectedImages.Where(x => x != Image).ToList();
        // Rendering every page can take a while, so pages are added to the preview as they're ready
        Task.Run(() => BuildOverlay(overlay, others, cancelToken));
    }

    private void BuildOverlay(IMemoryImage overlay, List<UiImage> others, CancellationToken cancelToken)
    {
        using var ownedOverlay = overlay;
        var lastRefresh = Stopwatch.StartNew();
        for (int i = 0; i < others.Count; i++)
        {
            if (cancelToken.IsCancellationRequested) return;
            try
            {
                using var cloned = others[i].GetClonedImage();
                using var rendered = cloned.Render();
                using var rgb = rendered.CopyWithPixelFormat(ImagePixelFormat.RGB24);
                double factor = overlay.Width / (double) rgb.Width;
                using var scaled = factor < 0.999 ? rgb.Clone().PerformTransform(new ScaleTransform(factor)) : rgb.Clone();
                Darken(overlay, scaled);
            }
            catch (Exception ex)
            {
                Log.ErrorException("Could not add a selected page to the preview", ex);
            }
            if (i < others.Count - 1 && lastRefresh.Elapsed < OverlayRefreshInterval) continue;
            lastRefresh.Restart();
            lock (_previewLock)
            {
                // Disposal cancels the token before taking the lock
                if (cancelToken.IsCancellationRequested) return;
                _overlay?.Dispose();
                _overlay = overlay.Clone();
            }
            Invoker.Current.InvokeDispatch(() =>
            {
                if (!cancelToken.IsCancellationRequested) UpdatePreviewBox();
            });
        }
    }

    /// <summary>Keeps the darker of each pixel, stretching the other page to the same size.</summary>
    private static unsafe void Darken(IMemoryImage target, IMemoryImage other)
    {
        using var targetLock = target.Lock(LockMode.ReadWrite, out var t);
        using var otherLock = other.Lock(LockMode.ReadOnly, out var o);
        for (int y = 0; y < t.h; y++)
        {
            int oy = Math.Min(o.h - 1, (int) ((long) y * o.h / t.h));
            byte* tRow = t.ptr + y * t.stride;
            byte* oRow = o.ptr + oy * o.stride;
            for (int x = 0; x < t.w; x++)
            {
                int ox = Math.Min(o.w - 1, (int) ((long) x * o.w / t.w));
                byte* tp = tRow + x * t.bytesPerPixel;
                byte* op = oRow + ox * o.bytesPerPixel;
                if (op[o.rOff] < tp[t.rOff]) tp[t.rOff] = op[o.rOff];
                if (op[o.gOff] < tp[t.gOff]) tp[t.gOff] = op[o.gOff];
                if (op[o.bOff] < tp[t.bOff]) tp[t.bOff] = op[o.bOff];
            }
        }
    }

    protected override void InitDisplayImage()
    {
        using var imageToRender = Image.GetClonedImage();
        WorkingImage = imageToRender.Render();
        RealImageWidth = WorkingImage.Width;
        RealImageHeight = WorkingImage.Height;
        OnFullSizeImageRendered(WorkingImage);

        if (CanScaleWorkingImage)
        {
            // Scale down the image to the screen size for better efficiency without losing much fidelity
            var workingArea = GetScreenWorkingArea();
            var widthRatio = WorkingImage.Width / workingArea.Width;
            var heightRatio = WorkingImage.Height / workingArea.Height;
            if (widthRatio > 1 || heightRatio > 1)
            {
                WorkingImage = WorkingImage.PerformTransform(new ScaleTransform(1 / Math.Max(widthRatio, heightRatio)));
            }
        }

        DisplayImage = WorkingImage.Clone();
    }

    /// <summary>
    /// Called with the full-size rendered image, before it may be scaled down for display.
    /// </summary>
    protected virtual void OnFullSizeImageRendered(IMemoryImage realImage)
    {
    }

    protected override void Apply()
    {
        ImageList.Mutate(CreateMutation(), ListSelection.From(ImagesToTransform));
    }

    /// <summary>
    /// Creates the mutation to apply to the images being transformed. By default this adds the transforms.
    /// </summary>
    protected virtual ListMutation<UiImage> CreateMutation()
    {
        IMemoryImage? firstImageThumb = null;
        if (WorkingImage != null)
        {
            // Optimize thumbnail rendering for the first (or only) image since we already have it loaded into memory
            var transformed = WorkingImage.Clone().PerformAllTransforms(Transforms);
            firstImageThumb =
                transformed.PerformTransform(new ThumbnailTransform(ThumbnailController.RenderSize));
        }
        return new ImageListMutation.AddTransforms(
            Transforms.ToList(),
            new Dictionary<UiImage, IMemoryImage?> { [Image] = firstImageThumb });
    }

    protected virtual void Revert()
    {
        foreach (var slider in Sliders)
        {
            slider.IntValue = 0;
        }
    }
}
