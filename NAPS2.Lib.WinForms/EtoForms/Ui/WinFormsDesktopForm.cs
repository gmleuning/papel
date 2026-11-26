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
using NAPS2.Scan;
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
    private readonly Font _zoomFont = Blanco.Font(15f);
    private WF.ToolStripLabel? _infoLabel;

    public WinFormsDesktopForm(
        Naps2Config config,
        DesktopKeyboardShortcuts keyboardShortcuts,
        NotificationManager notificationManager,
        CultureHelper cultureHelper,
        ColorScheme colorScheme,
        IProfileManager profileManager,
        UiImageList imageList,
        ThumbnailController thumbnailController,
        UiThumbnailProvider thumbnailProvider,
        DesktopController desktopController,
        IDesktopScanController desktopScanController,
        ImageListActions imageListActions,
        ImageListViewBehavior imageListViewBehavior,
        DesktopFormProvider desktopFormProvider,
        IDesktopSubFormController desktopSubFormController,
        Lazy<DesktopCommands> commands,
        Sidebar sidebar,
        IIconProvider iconProvider,
        EditWithController editWithController,
        PapelServices papel)
        : base(config, keyboardShortcuts, notificationManager, cultureHelper, colorScheme, profileManager, imageList,
            thumbnailController, thumbnailProvider, desktopController, desktopScanController, imageListActions,
            imageListViewBehavior, desktopFormProvider, desktopSubFormController, commands, sidebar, iconProvider,
            editWithController)
    {
        _papel = papel;
        _uiImageList = imageList;
        _form = this.ToNative();
        _form.FormClosing += OnFormClosing;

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
        Invoker.Current.InvokeDispatch(UpdateInfoLabel);

    private void UpdateInfoLabel()
    {
        // The base constructor builds the toolbar before this class's constructor has set its fields
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (_infoLabel == null || _uiImageList == null || _papel == null) return;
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
    }

    protected override LayoutElement GetControlButtons()
    {
        // Disabled buttons don't prevent click events from being sent to the listview below the button, so without this
        // "mouse catcher" control you could e.g. spam click zoom out until it's maxed and then accidentally keep
        // clicking and change the listview selection.
        var back = _colorScheme.BackgroundColor.ToSD();
        var mouseCatcher = new WF.Button
        {
            BackColor = back,
            Size = new Size(64, 32),
            FlatStyle = WF.FlatStyle.Flat,
            TabStop = false
        };
        mouseCatcher.FlatAppearance.BorderSize = 0;
        mouseCatcher.FlatAppearance.MouseOverBackColor = back;
        mouseCatcher.FlatAppearance.MouseDownBackColor = back;
        return L.Row(
            GetSidebarButton(),
            L.Overlay(
                L.Row(mouseCatcher.ToEto().AlignTrailing()),
                L.Row(
                    TextButton("−", "Zoom out", Commands.ZoomOut).AlignTrailing(),
                    TextButton("+", "Zoom in", Commands.ZoomIn).AlignTrailing())
            )
        );
    }

    /// <summary>A borderless button that is only a glyph: muted, darkening on hover.</summary>
    private Eto.Forms.Control TextButton(string text, string name, Command command)
    {
        var back = _colorScheme.BackgroundColor.ToSD();
        var fore = _colorScheme.ForegroundColor.ToSD();
        var muted = Blanco.Muted(back, fore);
        var button = new WF.Button
        {
            Text = text,
            AccessibleName = name,
            Font = _zoomFont,
            ForeColor = muted,
            BackColor = back,
            FlatStyle = WF.FlatStyle.Flat,
            Size = new Size(32, 32),
            Cursor = WF.Cursors.Hand,
            TabStop = false,
            Enabled = command.Enabled
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = back;
        button.FlatAppearance.MouseDownBackColor = back;
        button.MouseEnter += (_, _) => button.ForeColor = fore;
        button.MouseLeave += (_, _) => button.ForeColor = muted;
        button.Click += (_, _) => command.Execute();
        command.EnabledChanged += (_, _) => button.Enabled = command.Enabled;
        return button.ToEto();
    }

    private WF.ListView NativeListView => ((WinFormsListView<UiImage>) _listView).NativeControl;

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

    protected override void UpdateProfilesToolbar()
    {
        // Papel: no scan profiles
    }

    protected override void BuildLayout()
    {
        base.BuildLayout();

        var wfContent = LayoutController.Container.ToNative();
        wfContent.Dock = WF.DockStyle.Fill;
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
        _consoleSplit.SplitterMoved += (_, _) =>
        {
            if (_consoleSplit.Panel2Collapsed) return;
            PapelSettings.Current.ConsoleHeight = _consoleSplit.Height - _consoleSplit.SplitterDistance;
        };
        _container.ContentPanel.Controls.Add(_consoleSplit);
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
                    _colorScheme.BackgroundColor.ToSD(), _colorScheme.ForegroundColor.ToSD(),
                    () => SetConsoleVisible(false, false))
                {
                    Dock = WF.DockStyle.Fill
                };
                _consoleSplit.Panel2.Controls.Add(_consoleView);
            }
            _consoleSplit.Panel2Collapsed = false;
            var height = Math.Clamp(PapelSettings.Current.ConsoleHeight, 80,
                Math.Max(80, _consoleSplit.Height - 120));
            _consoleSplit.SplitterDistance = Math.Max(0, _consoleSplit.Height - height - _consoleSplit.SplitterWidth);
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

    protected override void SetThumbnailSpacing(int thumbnailSize, float scale)
    {
        const int MIN_PADDING = 24;
        const int MAX_PADDING = 104;
        // Linearly scale the padding with the thumbnail size
        int padding = MIN_PADDING + (MAX_PADDING - MIN_PADDING) * (thumbnailSize - ThumbnailSizes.MIN_SIZE) /
            (ThumbnailSizes.MAX_SIZE - ThumbnailSizes.MIN_SIZE);
        int hSpacing = thumbnailSize + padding;
        int vSpacing = thumbnailSize + padding * 2;
        WinFormsHacks.SetListSpacing(NativeListView,
            (int) Math.Round(hSpacing * scale),
            (int) Math.Round(vSpacing * scale));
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
        void SetItemText() => item.Text = item is WF.ToolStripMenuItem ? command.MenuText : command.ToolBarText;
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
        _menuButtons.Get(menuType)?.ShowDropDown();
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