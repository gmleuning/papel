using System.Collections.Concurrent;
using System.Drawing;
using System.Windows.Forms;
using NAPS2.Papel;
using DockStyle = System.Windows.Forms.DockStyle;

namespace NAPS2.WinForms;

/// <summary>
/// The docked PowerShell pane: output on top, a command line below, and a few buttons in a header strip.
/// </summary>
public class PapelConsoleView : UserControl
{
    private readonly Color Back;
    private readonly Color Fore;
    private readonly Color Strong;
    private readonly Color Muted;
    private readonly Color Hairline;
    private readonly Color ErrorColor;
    private readonly Color CommandColor;
    private readonly Color InfoColor;
    private readonly Color HeaderBack;
    private readonly Font _buttonFont = Blanco.Font(9.75f);

    private readonly PowerShellSession _shell;
    private readonly RichTextBox _output;
    private readonly TextBox _input;
    private readonly Label _status;
    private readonly ConcurrentQueue<ConsoleLine> _pending = new();
    private readonly System.Windows.Forms.Timer _flushTimer;
    private readonly List<string> _history = [];
    private int _historyIndex;
    private readonly Func<string, Task> _runCommand;

    public PapelConsoleView(PowerShellSession shell, Func<Task> pagesToVariable, Func<string, Task> runCommand,
        Color back, Color fore, Action hide)
    {
        _shell = shell;
        _runCommand = runCommand;
        // Blanco: same plain background as the page list, one hairline on top, text-only controls
        Back = back;
        HeaderBack = back;
        Strong = fore;
        Fore = Blanco.Mix(back, fore, 0.82);
        Muted = Blanco.Muted(back, fore);
        Hairline = Blanco.Hairline(back, fore);
        CommandColor = fore;
        InfoColor = Muted;
        bool dark = back.GetBrightness() < 0.5f;
        ErrorColor = dark ? Color.FromArgb(0xf4, 0x87, 0x71) : Color.FromArgb(0xb3, 0x26, 0x1e);
        BackColor = Back;
        Padding = new Padding(24, 1, 24, 0);
        Paint += (_, e) =>
        {
            using var pen = new Pen(Hairline);
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        };
        var mono = new Font("Cascadia Mono", 9.75f);
        if (mono.Name != "Cascadia Mono") mono = new Font("Consolas", 9.75f);

        _output = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Back,
            ForeColor = Fore,
            Font = mono,
            WordWrap = false,
            DetectUrls = false,
            HideSelection = false
        };

        var prompt = new Label
        {
            Text = "›",
            AutoSize = true,
            ForeColor = Muted,
            BackColor = Back,
            Font = mono,
            Dock = DockStyle.Left,
            Padding = new Padding(4, 4, 0, 0)
        };
        _input = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Back,
            ForeColor = Fore,
            Font = mono
        };
        _input.KeyDown += InputKeyDown;
        _output.MouseUp += (_, _) =>
        {
            if (_output.SelectionLength == 0) _input.Focus();
        };
        _output.KeyPress += (_, e) =>
        {
            if (char.IsControl(e.KeyChar)) return;
            _input.Focus();
            _input.SelectedText = e.KeyChar.ToString();
            e.Handled = true;
        };
        int lineH = TextRenderer.MeasureText("Mg", mono).Height;
        var inputPanel = new Panel
        {
            Dock = DockStyle.Bottom, Height = lineH + 16, BackColor = Back, Padding = new Padding(0, 8, 4, 0)
        };
        inputPanel.Controls.Add(_input);
        inputPanel.Controls.Add(prompt);

        _status = new Label
        {
            AutoSize = true,
            ForeColor = Muted,
            Font = _buttonFont,
            BackColor = HeaderBack,
            Dock = DockStyle.Left,
            Padding = new Padding(0, 6, 12, 0),
            Text = "PowerShell"
        };
        int headerH = TextRenderer.MeasureText("Mg", _buttonFont).Height + 14;
        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = headerH,
            BackColor = HeaderBack,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 1, 2, 0)
        };
        header.Controls.Add(MakeButton("Hide", hide));
        header.Controls.Add(MakeButton("Clear", () =>
        {
            _output.Clear();
            _shell.ClearHistory();
        }));
        header.Controls.Add(MakeButton("Restart", () => _shell.Restart()));
        header.Controls.Add(MakeButton("Pages → $pdf", () => _ = pagesToVariable()));
        var headerHost = new Panel { Dock = DockStyle.Top, Height = headerH, BackColor = HeaderBack };
        headerHost.Controls.Add(header);
        headerHost.Controls.Add(_status);
        header.Dock = DockStyle.Fill;

        Controls.Add(_output);
        Controls.Add(inputPanel);
        Controls.Add(headerHost);

        _flushTimer = new System.Windows.Forms.Timer { Interval = 60 };
        _flushTimer.Tick += (_, _) => Flush();

        foreach (var line in _shell.History) _pending.Enqueue(line);
        _shell.LineReceived += OnLineReceived;
        HandleCreated += (_, _) => _flushTimer.Start();
        HandleDestroyed += (_, _) => _flushTimer.Stop();
        _shell.EnsureStarted();
        _status.Text = _shell.ExecutableName;
    }

    private Button MakeButton(string text, Action onClick)
    {
        // Clickable text: no border, no fill on hover or press, the text just darkens
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Font = _buttonFont,
            ForeColor = Muted,
            BackColor = HeaderBack,
            Cursor = Cursors.Hand,
            Margin = new Padding(6, 0, 6, 0),
            Padding = new Padding(0),
            TabStop = false,
            UseMnemonic = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = HeaderBack;
        button.FlatAppearance.MouseDownBackColor = HeaderBack;
        button.MouseEnter += (_, _) => button.ForeColor = Strong;
        button.MouseLeave += (_, _) => button.ForeColor = Muted;
        button.Click += (_, _) => onClick();
        return button;
    }

    public void FocusInput() => _input.Focus();

    private void OnLineReceived(object? sender, ConsoleLine line) => _pending.Enqueue(line);

    private void Flush()
    {
        if (_pending.IsEmpty) return;
        _output.SuspendLayout();
        while (_pending.TryDequeue(out var line))
        {
            _output.SelectionStart = _output.TextLength;
            _output.SelectionLength = 0;
            _output.SelectionColor = line.Kind switch
            {
                ConsoleLineKind.Error => ErrorColor,
                ConsoleLineKind.Command => CommandColor,
                ConsoleLineKind.Info => InfoColor,
                _ => Fore
            };
            _output.AppendText(line.Text + Environment.NewLine);
        }
        // Keep the box from growing without bound
        if (_output.Lines.Length > 4000)
        {
            _output.Select(0, _output.GetFirstCharIndexFromLine(1000));
            _output.ReadOnly = false;
            _output.SelectedText = "";
            _output.ReadOnly = true;
        }
        _output.SelectionStart = _output.TextLength;
        _output.ScrollToCaret();
        _output.ResumeLayout();
        _status.Text = _shell.IsBusy ? _shell.ExecutableName + " - running…" : _shell.ExecutableName;
    }

    private void InputKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Enter:
                var command = _input.Text;
                _input.Clear();
                if (!string.IsNullOrWhiteSpace(command))
                {
                    _history.Remove(command);
                    _history.Add(command);
                }
                _historyIndex = _history.Count;
                _ = _runCommand(command);
                e.Handled = e.SuppressKeyPress = true;
                break;
            case Keys.Up when _history.Count > 0:
                _historyIndex = Math.Max(0, _historyIndex - 1);
                _input.Text = _history[_historyIndex];
                _input.SelectionStart = _input.TextLength;
                e.Handled = e.SuppressKeyPress = true;
                break;
            case Keys.Down when _history.Count > 0:
                _historyIndex = Math.Min(_history.Count, _historyIndex + 1);
                _input.Text = _historyIndex < _history.Count ? _history[_historyIndex] : "";
                _input.SelectionStart = _input.TextLength;
                e.Handled = e.SuppressKeyPress = true;
                break;
            case Keys.Escape:
                _input.Clear();
                e.Handled = e.SuppressKeyPress = true;
                break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _shell.LineReceived -= OnLineReceived;
            _flushTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
