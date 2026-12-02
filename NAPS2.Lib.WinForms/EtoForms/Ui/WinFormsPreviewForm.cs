using System.Drawing;
using System.Windows.Forms;
using Eto.WinForms;
using Command = Eto.Forms.Command;
using NAPS2.EtoForms.Desktop;
using NAPS2.Papel;
using NAPS2.WinForms;

namespace NAPS2.EtoForms.Ui;

/// <summary>
/// The page viewer with Papel's box strip over the page instead of the NAPS2 toolbar: every action as a square box,
/// CAD icons by default, in the order and display chosen in settings (VIEWER). Editors open on the page.
/// </summary>
public class WinFormsPreviewForm : PreviewForm
{
    // Which editor each key opens, so its box shows as on while that editor is open
    private static readonly Dictionary<string, string> EditorKeys = new()
    {
        ["crop"] = nameof(CropEditor), ["bright"] = nameof(BrightContEditor), ["hue"] = nameof(HueSatEditor),
        ["bw"] = nameof(BlackWhiteEditor), ["cleanBw"] = nameof(AdaptiveThresholdEditor),
        ["margins"] = nameof(MarginWhitenEditor), ["sharpen"] = nameof(SharpenEditor),
        ["compress"] = nameof(CompressEditor), ["draw"] = nameof(DrawEditor), ["split"] = nameof(SplitEditor),
        ["combine"] = nameof(CombineEditor), ["customRotate"] = nameof(RotateEditor)
    };

    private const int BOX = 50;

    private readonly Panel _stripPanel = new() { BackColor = Blanco.PageWhite };
    private readonly BoxGrid _strip = new() { CellWidth = BOX, CellHeight = BOX, FontSize = 7f };
    private readonly HashSet<Command> _watched = [];

    public WinFormsPreviewForm(Naps2Config config, DesktopCommands desktopCommands, UiImageList imageList,
        IIconProvider iconProvider, ColorScheme colorScheme, EditWithController editWithController) : base(config,
        desktopCommands, imageList, iconProvider, colorScheme, editWithController)
    {
    }

    private Eto.Forms.Control? _stripControl;

    protected override NAPS2.EtoForms.Layout.LayoutElement TopStrip
    {
        get
        {
            if (_stripControl == null)
            {
                _stripPanel.Controls.Add(_strip);
                _stripPanel.Paint += (_, e) =>
                    Blanco.SoftLine(e.Graphics, Blanco.Ink, 0, _stripPanel.Height - 0.5f, _stripPanel.Width,
                        _stripPanel.Height - 0.5f);
                _stripControl = Eto.Forms.WinFormsHelpers.ToEto(_stripPanel);
            }
            return _stripControl;
        }
    }

    protected override void OnLoad(EventArgs eventArgs)
    {
        base.OnLoad(eventArgs);
        var toolStrip = (ToolStrip) ToolBar.ControlObject;
        // The NAPS2 toolbar stays (hidden) only so its commands keep their state
        toolStrip.Visible = false;

        var form = (Form) ControlObject;
        form.BackColor = Blanco.PageWhite;
        form.Resize += (_, _) => LayoutStrip();
        _strip.CellClick += (_, e) =>
        {
            RunViewerKey(e.Cell.Key);
            RefreshStrip();
        };
        RefreshStrip();
    }

    private void RefreshStrip()
    {
        var settings = PapelSettings.Current;
        var active = ActiveEditorType?.Name;
        var cells = new List<BoxCell>();
        foreach (var key in settings.ViewerItems.Where(RoteCatalog.ExistsInViewer).Distinct())
        {
            var command = ViewerCommand(key);
            if (command != null && _watched.Add(command))
            {
                command.EnabledChanged += (_, _) => Invoker.Current.InvokeDispatch(RefreshStrip);
            }
            bool isPage = key == "goto";
            cells.Add(new BoxCell
            {
                Key = key,
                // The page box always tells which page this is
                Text = isPage ? PageNumberText : key == "fit" && ZoomText != "" && !settings.ShowsIcon(true, key)
                    ? ZoomText
                    : RoteCatalog.Label(key),
                ShowIcon = !isPage && settings.ShowsIcon(true, key),
                Enabled = command?.Enabled ?? true,
                On = active != null && EditorKeys.TryGetValue(key, out var editor) && editor == active
            });
        }
        _strip.SetCells(cells);
        LayoutStrip();
    }

    private void LayoutStrip()
    {
        var form = (Form) ControlObject;
        float scale = form.DeviceDpi / 96f;
        int pad = (int) Math.Round(6 * scale);
        int box = (int) Math.Round(BOX * scale);
        int columns = Math.Max(1, (form.ClientSize.Width - 2 * pad) / Math.Max(1, box));
        if (_strip.Columns != columns) _strip.Columns = columns;
        _strip.Location = new Point(pad, pad);
        _stripPanel.Padding = new Padding(0, 0, pad, pad + 1);
        int height = _strip.Height + 2 * pad + 1;
        if (_stripPanel.Height != height)
        {
            _stripPanel.Height = height;
            LayoutController.Invalidate();
        }
        _stripPanel.Invalidate();
    }

    protected override void UpdateActiveEditTool(Type? editorType)
    {
        base.UpdateActiveEditTool(editorType);
        // The editor field is set just after this, so look again once it has settled
        Invoker.Current.InvokeDispatch(RefreshStrip);
    }

    protected override void UpdatePage()
    {
        base.UpdatePage();
        if (_strip.Cells.Count > 0) RefreshStrip();
    }

    protected override void OnZoomTextChanged()
    {
        if (_strip.Cells.Any(c => c.Key == "fit" && !c.ShowIcon)) RefreshStrip();
    }
}
