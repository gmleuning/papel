using System.ComponentModel;
using System.Drawing;
using System.Linq.Expressions;
using Eto.Forms;
using Eto.WinForms;
using Eto.WinForms.Forms.ToolBar;
using NAPS2.EtoForms.Desktop;
using NAPS2.EtoForms.Layout;
using NAPS2.EtoForms.Notifications;
using NAPS2.EtoForms.Widgets;
using NAPS2.EtoForms.WinForms;
using NAPS2.Papel;
using NAPS2.WinForms;
using WF = System.Windows.Forms;

namespace NAPS2.EtoForms.Ui;

public class WinFormsDesktopForm : DesktopForm
{
    private readonly Dictionary<DesktopToolbarMenuType, WF.ToolStripSplitButton> _menuButtons = new();
    private readonly ToolbarFormatter _toolbarFormatter = new(new StringWrapper(), wrapText: false);
    private readonly WF.Form _form;
    private WF.ToolStrip _mainToolStrip = null!;
    private WF.ToolStrip _profilesToolStrip = null!;
    private WF.ToolStripContainer _container = null!;
    private readonly PapelServices _papel;
    private WF.SplitContainer _consoleSplit = null!;
    private PapelConsoleView? _consoleView;
    private readonly UiImageList _uiImageList;
    private readonly Font _toolbarFont = Blanco.Font(10.5f);
    private readonly Font _wordmarkFont = Blanco.Font(13f);
    private readonly Font _menuFont = Blanco.Font(10f);
    private WF.ToolStripLabel? _infoLabel;

    public WinFormsDesktopForm(
        Naps2Config config,
        DesktopKeyboardShortcuts keyboardShortcuts,
        NotificationManager notificationManager,
        CultureHelper cultureHelper,
        ColorScheme colorScheme,
        UiImageList imageList,
        ThumbnailController thumbnailController,
        UiThumbnailProvider thumbnailProvider,
        DesktopController desktopController,
        ImageListActions imageListActions,
        ImageListViewBehavior imageListViewBehavior,
        DesktopFormProvider desktopFormProvider,
        IDesktopSubFormController desktopSubFormController,
        Lazy<DesktopCommands> commands,
        IIconProvider iconProvider,
        EditWithController editWithController,
        PapelServices papel)
        : base(config, keyboardShortcuts, notificationManager, cultureHelper, colorScheme, imageList,
            thumbnailController, thumbnailProvider, desktopController, imageListActions,
            imageListViewBehavior, desktopFormProvider, desktopSubFormController, commands, iconProvider,
            editWithController)
    {
        _papel = papel;
        _uiImageList = imageList;
        _form = this.ToNative();
        _form.FormClosing += OnFormClosing;
        // Every way into settings (the Rote box, the commands, the shortcuts) opens Papel's one window
        DesktopSubFormController.PapelSettings = section => Invoker.Current.Invoke(() => ShowPapelSettings(section));

        // TODO: Remove this if https://github.com/picoe/Eto/issues/2601 is fixed
        NativeListView.KeyDown += (_, e) => OnKeyDown(new KeyEventArgs(e.KeyData.ToEto(), KeyEventType.KeyDown));

        Load += (_, _) => colorScheme.ColorSchemeChanged += ColorSchemeChanged;
        UnLoad += (_, _) => colorScheme.ColorSchemeChanged -= ColorSchemeChanged;
        Load += (_, _) =>
        {
            _uiImageList.ImagesUpdated += OnImagesUpdated;
            UpdateInfoLabel();
        };
        UnLoad += (_, _) => _uiImageList.ImagesUpdated -= OnImagesUpdated;
    }

    private void OnImagesUpdated(object? sender, ImageListEventArgs e) =>
        Invoker.Current.InvokeDispatch(() =>
        {
            UpdateInfoLabel();
            UpdateOpeningPage();
        });

    private void UpdateInfoLabel()
    {
        // The base constructor builds the toolbar before this class's constructor has set its fields
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (_uiImageList == null || _papel == null) return;
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        _header?.SetInfo(_uiImageList.Images.Count, _papel.Session.Title);
        if (_infoLabel == null) return;
        int count = _uiImageList.Images.Count;
        var pages = count == 0 ? "" : count == 1 ? "1 page" : $"{count} pages";
        var title = _papel.Session.Title.Trim();
        _infoLabel.Text = (title, pages) switch
        {
            ("", _) => pages,
            (_, "") => title,
            _ => $"{title}  ·  {pages}"
        };
    }

    private void ColorSchemeChanged(object? sender, EventArgs e)
    {
        Invoker.Current.Invoke(WinFormsHacks.ClearCachedBrushesAndPens);
        Invoker.Current.InvokeDispatch(() =>
        {
            if (WF.Application.OpenForms.Count == 1)
            {
                // Reload the form as WinForms dark mode doesn't dynamically switch everything
                SetCulture(Config.Get(c => c.Culture) ?? "en");
            }
        });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Don't do anything here as we have a separate FormClosing event handler
        // That allows us to check the close reason (which Eto doesn't provide)
    }

    internal WF.ToolStrip MainToolStrip => _mainToolStrip;

    private void OnFormClosing(object? sender, WF.FormClosingEventArgs e)
    {
        if (!_desktopController.PrepareForClosing(e.CloseReason == WF.CloseReason.UserClosing))
        {
            e.Cancel = true;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        NativeListView.TabIndex = 7;
        NativeListView.BorderStyle = WF.BorderStyle.None;
        if (NativeListView.ContextMenuStrip is { } contextMenu)
        {
            contextMenu.Renderer = _mainToolStrip.Renderer;
            contextMenu.Font = _menuFont;
            if (contextMenu is WF.ToolStripDropDownMenu dropDownMenu) dropDownMenu.ShowImageMargin = false;
            Blanco.HookMenu(contextMenu);
            // Right-clicking a page opens the box menu instead
            BoxMenu.Replace(contextMenu);
        }
        PageListView.Spreads = PapelSettings.Current.Spreads;
        RefreshRote();
        UpdateInfoLabel();
        UpdateOpeningPage();
    }

    // Zoom lives in the Rote now
    protected override LayoutElement GetControlButtons() => C.Filler();

    private WF.ListView NativeListView => ((WinFormsListView<UiImage>) _listView).NativeControl;

    private WinFormsListView<UiImage> PageListView => (WinFormsListView<UiImage>) _listView;

    // ---- The Rote, the header and the opening page ----

    private RotePanel _rote = null!;
    private PapelHeader _header = null!;
    private OpeningPage _opening = null!;
    private bool _openingDismissed;
    private readonly Dictionary<Command, WF.ToolStripDropDownItem> _menuItems = new();
    private readonly HashSet<Command> _watchedCommands = new();

    /// <summary>What a Rote key does: a plain command, or a command whose menu opens under the box.</summary>
    private Command? RoteCommand(string key) => key switch
    {
        "new" => Commands.ClearAll,
        "open" => Commands.Import,
        "save" => Commands.SaveMenu,
        "ocr" => Commands.Ocr,
        "clean" => Commands.CleanTextMenu,
        "tools" => Commands.ToolsMenu,
        "page" => Commands.PageMenu,
        "reorder" => Commands.ReorderMenu,
        "del" => Commands.Delete,
        "clear" => Commands.ClearAll,
        "zoomOut" => Commands.ZoomOut,
        "zoomIn" => Commands.ZoomIn,
        "view" => Commands.ViewImage,
        "draw" => Commands.Draw,
        "editWith" => Commands.EditWithPick,
        "rotLeft" => Commands.RotateLeft,
        "rotRight" => Commands.RotateRight,
        "flip" => Commands.Flip,
        "deskew" => Commands.Deskew,
        "crop" => Commands.Crop,
        "split" => Commands.Split,
        "combine" => Commands.Combine,
        "bw" => Commands.BlackWhite,
        "margins" => Commands.WhitenMargins,
        "cleanBw" => Commands.CleanBlackWhite,
        "splitSpreads" => Commands.SplitSpreads,
        "savePdf" => Commands.SaveAllPdf,
        "saveImages" => Commands.SaveAllImages,
        "bright" => Commands.BrightCont,
        "hue" => Commands.HueSat,
        "sharpen" => Commands.Sharpen,
        "correct" => Commands.DocumentCorrection,
        "compress" => Commands.Compress,
        "reset" => Commands.ResetImage,
        "console" => Commands.ToggleConsole,
        "undo" => Commands.Undo,
        "redo" => Commands.Redo,
        "selectAll" => Commands.SelectAll,
        _ => null
    };

    private void RefreshRote()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (_rote == null) return;
        var settings = PapelSettings.Current;
        var cells = new List<BoxCell>();
        foreach (var key in settings.RoteItems.Where(RoteCatalog.Exists).Distinct())
        {
            var command = RoteCommand(key);
            if (command != null && _watchedCommands.Add(command))
            {
                command.EnabledChanged += (_, _) => Invoker.Current.InvokeDispatch(RefreshRote);
            }
            cells.Add(new BoxCell
            {
                Key = key,
                Text = RoteCatalog.Label(key),
                ShowIcon = settings.ShowsIcon(false, key),
                Enabled = command?.Enabled ?? true,
                On = key == "spreads" && settings.Spreads
            });
        }
        _rote.ApplySettings();
        _rote.SetCells(cells);
    }

    private void RoteClick(object? sender, BoxClickEventArgs e)
    {
        var below = new Point(e.ScreenBounds.Left, e.ScreenBounds.Bottom);
        switch (e.Cell.Key)
        {
            case "spreads":
                SetSpreads(!PapelSettings.Current.Spreads);
                return;
            case "settings":
                ShowPapelSettings();
                return;
        }
        var command = RoteCommand(e.Cell.Key);
        if (command == null) return;
        if (_menuItems.TryGetValue(command, out var menuItem) && menuItem.HasDropDownItems)
        {
            BoxMenu.Show(menuItem, below);
        }
        else
        {
            command.Execute();
        }
    }

    private bool _settingsOpen;

    /// <summary>Papel's one settings window, opened at a section (Rote by default).</summary>
    private void ShowPapelSettings(string? section = null)
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        try
        {
            using var form = new PapelSettingsForm(Config, () =>
            {
                RefreshRote();
                SetSpreads(PapelSettings.Current.Spreads);
                if (_consoleSplit.Panel2Collapsed == PapelSettings.Current.ConsoleVisible) SetConsoleVisible(PapelSettings.Current.ConsoleVisible, false);
            }, which => _desktopSubFormController.ShowLegacySettings(which), section);
            form.ShowDialog(_form);
            if (form.FontWasChanged)
            {
                // Every font in the window was made from the old family, so rebuild the window
                Blanco.ResetFamily();
                SetCulture(Config.Get(c => c.Culture) ?? "en");
            }
            else
            {
                RefreshRote();
            }
        }
        finally
        {
            _settingsOpen = false;
        }
    }

    private void SetSpreads(bool spreads)
    {
        if (PapelSettings.Current.Spreads != spreads)
        {
            PapelSettings.Current.Spreads = spreads;
            PapelSettings.Current.Save();
        }
        PageListView.Spreads = spreads;
        RefreshRote();
    }

    private void UpdateOpeningPage()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (_opening == null) return;
        bool empty = _uiImageList.Images.Count == 0;
        if (!empty) _openingDismissed = false;
        bool show = empty && !_openingDismissed;
        if (_opening.Visible != show)
        {
            _opening.Visible = show;
            if (show) _opening.BringToFront();
            else NativeListView.Focus();
        }
    }

    protected override void CreateToolbarsAndMenus()
    {
        if (ToolBar == null)
        {
            ToolBar = new ToolBar();
            ConfigureToolbars();
        }
        _mainToolStrip.SuspendLayout();
        base.CreateToolbarsAndMenus();
        ArrangeBlancoToolbar();
        _mainToolStrip.ResumeLayout();
    }

    /// <summary>
    /// Wordmark and document info on the left, the commands pushed to the right edge.
    /// </summary>
    private void ArrangeBlancoToolbar()
    {
        var commands = _mainToolStrip.Items.Cast<WF.ToolStripItem>()
            .Where(item => item is not WF.ToolStripLabel)
            .ToList();
        _mainToolStrip.Items.Clear();

        _mainToolStrip.Items.Add(new WF.ToolStripLabel("papel")
        {
            Font = _wordmarkFont,
            Tag = BlancoToolStripRenderer.STRONG_TAG,
            Margin = new WF.Padding(0, 0, 18, 0)
        });
        _infoLabel = new WF.ToolStripLabel { Font = _toolbarFont };
        _mainToolStrip.Items.Add(_infoLabel);
        UpdateInfoLabel();

        // Right-aligned items are laid out from the right edge inwards, so add them in reverse
        for (int i = commands.Count - 1; i >= 0; i--)
        {
            commands[i].Alignment = WF.ToolStripItemAlignment.Right;
            _mainToolStrip.Items.Add(commands[i]);
        }
    }

    protected override void RecreateToolbarsAndMenus()
    {
        base.RecreateToolbarsAndMenus();
        _toolbarFormatter.RelayoutToolbar(_mainToolStrip, EtoPlatform.Current.GetScaleFactor(this));
    }

    protected override void ConfigureToolbars()
    {
        _container = new WF.ToolStripContainer();
        _mainToolStrip = ((ToolBarHandler) ToolBar.Handler).Control;
        _profilesToolStrip = new WF.ToolStrip();

        _mainToolStrip.ShowItemToolTips = false;
        _mainToolStrip.TabStop = true;
        _mainToolStrip.GripStyle = WF.ToolStripGripStyle.Hidden;
        var back = _colorScheme.BackgroundColor.ToSD();
        var renderer = new BlancoToolStripRenderer(back, _colorScheme.ForegroundColor.ToSD());
        _mainToolStrip.Renderer = renderer;
        _mainToolStrip.Font = _toolbarFont;
        _mainToolStrip.BackColor = back;
        _mainToolStrip.CanOverflow = true;
        // Fill the row so right-aligned commands sit at the window edge
        _mainToolStrip.Stretch = true;
        _container.TopToolStripPanel.Renderer = renderer;
        _container.ContentPanel.Renderer = renderer;
        foreach (var panel in _container.Controls.OfType<WF.ToolStripPanel>())
        {
            panel.BackColor = back;
            panel.Renderer = renderer;
        }
        EtoPlatform.Current.AttachDpiDependency(this, scale =>
        {
            int h = (int) Math.Round(28 * scale);
            int v = (int) Math.Round(10 * scale);
            _mainToolStrip.Padding = new WF.Padding(h, v, h, v);
        });

        _profilesToolStrip.ShowItemToolTips = false;
        _profilesToolStrip.TabStop = true;
        _profilesToolStrip.Location = new Point(0, 1000);
        EtoPlatform.Current.AttachDpiDependency(this,
            scale => _profilesToolStrip.ImageScalingSize = new Size((int) (16 * scale), (int) (16 * scale)));

        var contextMenu = (WF.ContextMenuStrip) C.ContextMenu(this, GetToolbarContextMenuProvider()).ControlObject;
        _mainToolStrip.ContextMenuStrip = contextMenu;
        _profilesToolStrip.ContextMenuStrip = contextMenu;
        foreach (var panel in _container.Controls.OfType<WF.ToolStripPanel>())
        {
            // Allow tabbing through the toolbar for accessibility
            WinFormsHacks.SetControlStyle(panel, WF.ControlStyles.Selectable, true);
            panel.ContextMenuStrip = contextMenu;
        }

        // We defer this to the Load event because otherwise with RTL languages we get a very weird crash (.NET bug not
        // preset with .NET framework). Ideally I could file an issue but it's very hard to get a minimum reproducible
        // test case.
        // See https://github.com/cyanfish/naps2/issues/586
        Load += (_, _) =>
        {
            _container.TopToolStripPanel.Controls.Add(_mainToolStrip);
            _mainToolStrip.ParentChanged += (_, _) =>
            {
                _toolbarFormatter.RelayoutToolbar(_mainToolStrip, EtoPlatform.Current.GetScaleFactor(this));
                LayoutController.Invalidate();
                SyncToolStripLocation(_mainToolStrip, c => c.DesktopToolStripDock);
            };
            PlaceToolbars();
            // The Rote replaces the toolbar; the strip stays (hidden) as the owner of the menus
            _mainToolStrip.Visible = false;
            _profilesToolStrip.ParentChanged += (_, _) =>
            {
                LayoutController.Invalidate();
                SyncToolStripLocation(_profilesToolStrip, c => c.ProfilesToolStripDock);
            };
        };
    }

    private void SyncToolStripLocation(WF.ToolStrip toolStrip, Expression<Func<CommonConfig, DockStyle>> accessor)
    {
        // Save the position if the user drags the toolbar to a different dock
        if (toolStrip.Parent?.Dock.ToConfig() is { } dock && dock != ToolbarConfig.Get(accessor))
        {
            Config.User.Set(accessor, dock);
        }
    }

    public override void PlaceToolbars()
    {
        // Papel: no scan profiles toolbar
        if (_profilesToolStrip.Parent != null)
        {
            _profilesToolStrip.Parent.Controls.Remove(_profilesToolStrip);
        }
        SetDock(_mainToolStrip, ToolbarConfig.Get(c => c.DesktopToolStripDock));
        if (_profilesToolStrip.Parent != null)
        {
            SetDock(_profilesToolStrip, ToolbarConfig.Get(c => c.ProfilesToolStripDock));
        }
    }

    protected override void BuildLayout()
    {
        base.BuildLayout();

        var wfContent = LayoutController.Container.ToNative();
        wfContent.Dock = WF.DockStyle.Fill;
        // The pages get the room left of the Rote, not the whole window
        LayoutController.UseContainerSize();
        var etoContainer = _container.ToEto();
        Content = etoContainer;

        _consoleSplit = new WF.SplitContainer
        {
            Dock = WF.DockStyle.Fill,
            Orientation = WF.Orientation.Horizontal,
            FixedPanel = WF.FixedPanel.Panel2,
            SplitterWidth = 5,
            Panel2Collapsed = true,
            BackColor = _colorScheme.BackgroundColor.ToSD()
        };
        _consoleSplit.Panel1.BackColor = _colorScheme.BackgroundColor.ToSD();
        _consoleSplit.Panel1.Controls.Add(wfContent);
        // Added after the fill so it docks first, above the pages
        _header = new PapelHeader();
        _header.TitleClick += (_, _) => Commands.BookInfo.Execute();
        _consoleSplit.Panel1.Controls.Add(_header);
        _consoleSplit.SplitterMoved += (_, _) =>
        {
            if (_consoleSplit.Panel2Collapsed) return;
            PapelSettings.Current.ConsoleHeight = _consoleSplit.Height - _consoleSplit.SplitterDistance;
        };
        _container.ContentPanel.Controls.Add(_consoleSplit);
        _consoleSplit.SizeChanged += (_, _) =>
        {
            if (!_consoleSplit.Panel2Collapsed && _consoleSplit.Panel2.Height < MinConsoleHeight) ApplyConsoleHeight();
        };

        // The Rote runs the full height on the right
        _rote = new RotePanel { Dock = WF.DockStyle.Right };
        _rote.CellClick += RoteClick;
        _container.ContentPanel.Controls.Add(_rote);

        // The opening page covers everything until there are pages (or NEW is pressed)
        _opening = new OpeningPage { Visible = false, Dock = WF.DockStyle.None };
        _container.ContentPanel.Resize += (_, _) => _opening.Bounds = _container.ContentPanel.ClientRectangle;
        _opening.NewClick += (_, _) =>
        {
            _openingDismissed = true;
            UpdateOpeningPage();
        };
        _opening.OpenClick += (_, _) => Commands.Import.Execute();
        _container.ContentPanel.Controls.Add(_opening);
        _opening.Bounds = _container.ContentPanel.ClientRectangle;
        _opening.BringToFront();
    }

    protected override void OnShown(EventArgs e)
    {
        EtoPlatform.Current.AttachDpiDependency(this,
            scale => _toolbarFormatter.RelayoutToolbar(_mainToolStrip, scale));
        NativeListView.Focus();
        base.OnShown(e);
        if (PapelSettings.Current.ConsoleVisible)
        {
            SetConsoleVisible(true, focus: false);
        }
    }

    public override void ToggleConsole() => SetConsoleVisible(_consoleSplit.Panel2Collapsed, focus: true);

    public override void ShowConsole()
    {
        if (_consoleSplit.Panel2Collapsed) SetConsoleVisible(true, focus: false);
    }

    private void SetConsoleVisible(bool visible, bool focus)
    {
        if (visible)
        {
            if (_consoleView == null)
            {
                _consoleView = new PapelConsoleView(_papel.Shell, _papel.Tools.ExportToVariable,
                    _papel.Tools.RunConsoleCommand, _colorScheme.BackgroundColor.ToSD(), _colorScheme.ForegroundColor.ToSD(),
                    () => SetConsoleVisible(false, false))
                {
                    Dock = WF.DockStyle.Fill
                };
                _consoleSplit.Panel2.Controls.Add(_consoleView);
            }
            _consoleSplit.Panel2Collapsed = false;
            ApplyConsoleHeight();
            // The opening page would otherwise sit over the console
            _openingDismissed = true;
            UpdateOpeningPage();
            if (focus) _consoleView.FocusInput();
        }
        else
        {
            _consoleSplit.Panel2Collapsed = true;
            NativeListView.Focus();
        }
        if (PapelSettings.Current.ConsoleVisible != visible)
        {
            PapelSettings.Current.ConsoleVisible = visible;
            PapelSettings.Current.Save();
        }
    }

    private int MinConsoleHeight => (int) Math.Round(160 * _form.DeviceDpi / 96f);

    private void ApplyConsoleHeight()
    {
        if (_consoleSplit.Panel2Collapsed) return;
        int total = _consoleSplit.Height;
        // Before the window has its real size, leave it to the resize handler
        if (total < 2 * MinConsoleHeight) return;
        var height = Math.Clamp(Math.Max(PapelSettings.Current.ConsoleHeight, MinConsoleHeight), MinConsoleHeight,
            total - MinConsoleHeight);
        _consoleSplit.SplitterDistance = Math.Max(0, total - height - _consoleSplit.SplitterWidth);
    }

    protected override void SetThumbnailSpacing(int thumbnailSize, float scale)
    {
        // Compact: just enough air for the selection frame between pages
        const int MIN_PADDING = 14;
        const int MAX_PADDING = 30;
        // Linearly scale the padding with the thumbnail size
        int padding = MIN_PADDING + (MAX_PADDING - MIN_PADDING) * (thumbnailSize - ThumbnailSizes.MIN_SIZE) /
            (ThumbnailSizes.MAX_SIZE - ThumbnailSizes.MIN_SIZE);
        PageListView.SetPageSpacing((int) Math.Round(thumbnailSize * scale), (int) Math.Round(padding * scale));
    }

    protected override void CreateToolbarButton(Command command)
    {
        var item = new WF.ToolStripButton
        {
            DisplayStyle = WF.ToolStripItemDisplayStyle.Text
        };
        ApplyCommand(item, command);
        _mainToolStrip.Items.Add(item);
    }

    protected override void CreateToolbarButtonWithMenu(Command command, DesktopToolbarMenuType menuType,
        MenuProvider menu)
    {
        var item = new WF.ToolStripSplitButton
        {
            DisplayStyle = WF.ToolStripItemDisplayStyle.Text
        };
        EtoPlatform.Current.AttachDpiDependency(this, scale => item.DropDownButtonWidth = (int) (scale * 12));
        ApplyCommand(item, command);
        _mainToolStrip.Items.Add(item);
        menu.Handle(subItems => SetUpMenu(item, subItems));
        _menuButtons[menuType] = item;
        _menuItems[command] = item;
    }

    private void SetUpMenu(WF.ToolStripDropDownItem item, List<MenuProvider.Item> subItems)
    {
        item.DropDown.SuspendLayout();
        item.DropDown.Font = _menuFont;
        item.DropDown.Renderer = _mainToolStrip.Renderer;
        item.DropDown.Padding = new WF.Padding(0, 6, 0, 6);
        if (item.DropDown is WF.ToolStripDropDownMenu dropDownMenu)
        {
            dropDownMenu.ShowImageMargin = false;
        }
        item.DropDownItems.Clear();
        foreach (var subItem in subItems)
        {
            switch (subItem)
            {
                case MenuProvider.SeparatorItem:
                    item.DropDownItems.Add(new WF.ToolStripSeparator());
                    break;
                case MenuProvider.CommandItem commandSubItem:
                    item.DropDownItems.Add(ApplyCommand(new WF.ToolStripMenuItem
                    {
                        DisplayStyle = WF.ToolStripItemDisplayStyle.Text,
                        Padding = new WF.Padding(0, 3, 0, 3)
                    }, commandSubItem.Command));
                    break;
                case MenuProvider.SubMenuItem subMenuSubItem:
                    var subMenu = new WF.ToolStripMenuItem
                    {
                        DisplayStyle = WF.ToolStripItemDisplayStyle.Text,
                        Padding = new WF.Padding(0, 3, 0, 3)
                    };
                    ApplyCommand(subMenu, subMenuSubItem.Command);
                    // TODO: If submenus are dynamic this will memory leak or something
                    subMenuSubItem.MenuProvider.Handle(subSubItems => SetUpMenu(subMenu, subSubItems));
                    item.DropDownItems.Add(subMenu);
                    break;
            }
        }
        // Only relayout if the menu is already visible
        item.DropDown.ResumeLayout(item.DropDown.IsHandleCreated);
    }

    protected override void CreateToolbarMenu(Command command, MenuProvider menu)
    {
        var item = new WF.ToolStripDropDownButton
        {
            DisplayStyle = WF.ToolStripItemDisplayStyle.Text,
            ShowDropDownArrow = false
        };
        ApplyCommand(item, command);
        _mainToolStrip.Items.Add(item);
        menu.Handle(subItems => SetUpMenu(item, subItems));
        _menuItems[command] = item;
    }

    protected override void CreateToolbarStackedButtons(Command command1, Command command2)
    {
        // Blanco: two plain words instead of a stacked icon pair
        CreateToolbarButton(command1);
        CreateToolbarButton(command2);
    }

    private WF.ToolStripItem ApplyCommand(WF.ToolStripItem item, Command command)
    {
        // Blanco: text only, no icons anywhere
        void SetItemText() =>
            item.Text = Blanco.Caps(item is WF.ToolStripMenuItem ? command.MenuText : command.ToolBarText);
        SetItemText();
        if (command is ActionCommand actionCommand)
        {
            actionCommand.TextChanged += (_, _) => SetItemText();
        }
        // TODO: We want a better way of determining which keyboard shortcuts are worth showing
        // Ideally we could show them all, but it can be really distracting. So only showing F2/F3 etc. right now.
        if (item is WF.ToolStripMenuItem menuItem && !command.Shortcut.ToString().Contains(","))
        {
            var swfKeys = command.Shortcut.ToSWF();
            if (WF.ToolStripManager.IsValidShortcut(swfKeys))
            {
                menuItem.ShortcutKeys = swfKeys;
            }
        }
        command.EnabledChanged += (_, _) => item.Enabled = command.Enabled;
        if (item is WF.ToolStripSplitButton button)
        {
            button.ButtonClick += (_, _) => command.Execute();
        }
        else
        {
            item.Click += (_, _) => command.Execute();
        }
        return item;
    }

    protected override void CreateToolbarSeparator()
    {
        // Rendered as blank space between groups
        _mainToolStrip.Items.Add(new WF.ToolStripSeparator { Margin = new WF.Padding(6, 0, 6, 0) });
    }

    public override void ShowToolbarMenu(DesktopToolbarMenuType menuType)
    {
        if (_menuButtons.Get(menuType) is not { } item) return;
        // Open it under its Rote box if it has one, otherwise at the pointer
        var key = _menuItems.FirstOrDefault(x => x.Value == item).Key is { } command
            ? PapelSettings.Current.RoteItems.FirstOrDefault(k => RoteCommand(k) == command)
            : null;
        var cellIndex = key == null ? -1 : _rote.Grid.Cells.ToList().FindIndex(c => c.Key == key);
        if (cellIndex >= 0)
        {
            var grid = _rote.Grid;
            float scale = grid.DeviceDpi / 96f;
            int w = (int) Math.Round(grid.CellWidth * scale), h = (int) Math.Round(grid.CellHeight * scale);
            var local = new Point(cellIndex % grid.Columns * w, (cellIndex / grid.Columns + 1) * h);
            BoxMenu.Show(item, grid.PointToScreen(local));
        }
        else
        {
            BoxMenu.Show(item, WF.Cursor.Position);
        }
    }

    private void SetDock(WF.ToolStrip toolStrip, DockStyle dock)
    {
        var wfDock = dock.ToWinForms();
        var panel = _container.Controls.OfType<WF.ToolStripPanel>().FirstOrDefault(x => x.Dock == wfDock);
        if (panel != null)
        {
            toolStrip.Parent = panel;
        }
        toolStrip.Parent!.TabStop = true;
    }
}