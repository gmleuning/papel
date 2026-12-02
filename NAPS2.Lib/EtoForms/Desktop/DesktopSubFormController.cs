using NAPS2.EtoForms.Ui;
using NAPS2.Ocr;

namespace NAPS2.EtoForms.Desktop;

public class DesktopSubFormController : IDesktopSubFormController
{
    private readonly IFormFactory _formFactory;
    private readonly IImageEditorFactory _imageEditorFactory;
    private readonly UiImageList _imageList;
    private readonly DesktopImagesController _desktopImagesController;
    private readonly TesseractLanguageManager _tesseractLanguageManager;

    public DesktopSubFormController(IFormFactory formFactory, IImageEditorFactory imageEditorFactory,
        UiImageList imageList, DesktopImagesController desktopImagesController,
        TesseractLanguageManager tesseractLanguageManager)
    {
        _formFactory = formFactory;
        _imageEditorFactory = imageEditorFactory;
        _imageList = imageList;
        _desktopImagesController = desktopImagesController;
        _tesseractLanguageManager = tesseractLanguageManager;
    }

    private Func<ListSelection<UiImage>>? SelectionFunc { get; init; }

    private Action<ImageEditor>? EditorHost { get; init; }

    private ListSelection<UiImage> Selection => SelectionFunc?.Invoke() ?? _imageList.Selection;

    public IDesktopSubFormController WithSelection(Func<ListSelection<UiImage>> selectionFunc,
        Action<ImageEditor>? editorHost = null)
    {
        return new DesktopSubFormController(_formFactory, _imageEditorFactory, _imageList, _desktopImagesController,
            _tesseractLanguageManager)
        {
            SelectionFunc = selectionFunc,
            EditorHost = editorHost
        };
    }

    public void ShowCropForm() => ShowImageEditor<CropEditor>();
    public void ShowBrightnessContrastForm() => ShowImageEditor<BrightContEditor>();
    public void ShowHueSaturationForm() => ShowImageEditor<HueSatEditor>();
    public void ShowBlackWhiteForm() => ShowImageEditor<BlackWhiteEditor>();
    public void ShowAdaptiveThresholdForm() => ShowImageEditor<AdaptiveThresholdEditor>();
    public void ShowMarginWhitenForm() => ShowImageEditor<MarginWhitenEditor>();
    public void ShowDrawForm() => ShowImageEditor<DrawEditor>();
    public void ShowSharpenForm() => ShowImageEditor<SharpenEditor>();
    public void ShowCompressForm() => ShowImageEditor<CompressEditor>();
    public void ShowSplitForm() => ShowImageEditor<SplitEditor>();
    public void ShowRotateForm() => ShowImageEditor<RotateEditor>();

    public void ShowCombineForm()
    {
        if (_imageList.Images.Count < 2) return;
        ShowImageEditor<CombineEditor>();
    }

    private void ShowImageEditor<T>() where T : ImageEditor
    {
        var selection = Selection;
        if (selection.Any())
        {
            var editor = _imageEditorFactory.Create<T>();
            editor.Image = selection.First();
            editor.SelectedImages = selection.ToList();
            if (EditorHost != null)
            {
                EditorHost(editor);
                return;
            }
            var form = _formFactory.Create<ImageEditorForm>();
            form.Editor = editor;
            form.ShowModal();
        }
    }

    public void ShowOcrForm()
    {
        if (_tesseractLanguageManager.InstalledLanguages.Any())
        {
            _formFactory.Create<OcrSetupForm>().ShowModal();
        }
        else
        {
            _formFactory.Create<OcrDownloadForm>().ShowModal();
            if (_tesseractLanguageManager.InstalledLanguages.Any())
            {
                _formFactory.Create<OcrSetupForm>().ShowModal();
            }
        }
    }

    public void ShowViewerForm()
    {
        var selected = Selection.FirstOrDefault();
        if (selected != null)
        {
            using var viewer = _formFactory.Create<PreviewForm>();
            viewer.CurrentImage = selected;
            viewer.ShowModal();
        }
    }

    /// <summary>Papel's single settings window, by section. Set by the platform desktop form.</summary>
    public static Action<string?>? PapelSettings { get; set; }

    public void ShowPdfSettingsForm() => ShowPapelOr("pdf", ShowSettingsForm<PdfSettingsPanel>);

    public void ShowImageSettingsForm() => ShowPapelOr("images", ShowSettingsForm<ImageSettingsPanel>);

    public void ShowEmailSettingsForm() => ShowSettingsForm<EmailSettingsPanel>();

    public void ShowSettingsForm() => ShowPapelOr(null, ShowSettingsForm<GeneralSettingsPanel>);

    private static void ShowPapelOr(string? section, Action fallback)
    {
        if (PapelSettings != null) PapelSettings(section);
        else fallback();
    }

    /// <summary>The old settings panels, for what Papel's window doesn't cover (general, keys, e-mail).</summary>
    public void ShowLegacySettings(string which)
    {
        switch (which)
        {
            case "keys": ShowSettingsForm<KeyboardShortcutsPanel>(); break;
            case "email": ShowSettingsForm<EmailSettingsPanel>(); break;
            case "about": ShowAboutForm(); break;
            default: ShowSettingsForm<GeneralSettingsPanel>(); break;
        }
    }

    public void ShowToolbarSettingsForm() => ShowSettingsForm<ToolbarSettingsPanel>();

    private void ShowSettingsForm<T>() where T : SettingsPanel
    {
        var form = _formFactory.Create<CombinedSettingsForm>();
        form.SelectPanel<T>();
        form.ShowModal();
    }

    public void ShowAboutForm()
    {
        _formFactory.Create<AboutForm>().ShowModal();
    }
}