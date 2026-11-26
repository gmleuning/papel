using Eto.Drawing;
using Eto.Forms;
using NAPS2.EtoForms.Layout;
using NAPS2.EtoForms.Widgets;
using NAPS2.Images.Bitwise;
using NAPS2.Papel;
using NAPS2.Scan;

namespace NAPS2.EtoForms.Ui;

/// <summary>
/// Draws shapes (rectangle, ellipse, line) and freehand brush strokes on a page. Applying paints them into the page's
/// pixels and replaces the page with the result, so nothing stays layered on top. Undo (Ctrl+Z) restores the
/// original page.
/// </summary>
public class DrawEditor : UnaryImageEditor
{
    private static readonly (DrawShape Shape, string Name)[] Tools =
    [
        (DrawShape.Rectangle, "Rectangle"),
        (DrawShape.Ellipse, "Ellipse"),
        (DrawShape.Line, "Line"),
        (DrawShape.Brush, "Brush")
    ];

    // Remembered for the rest of the session so drawing on several pages in a row keeps the same settings.
    // The first time it's a white block with no outline, for covering things up.
    private static DrawShape _lastShape = DrawShape.Rectangle;
    private static bool _lastFill = true;
    private static bool _lastOutline;
    private static Color _lastFillColor = Colors.White;
    private static Color _lastStrokeColor = Colors.Black;
    private static int _lastSize = 3;

    private readonly ScanningContext _scanningContext;
    private readonly DropDown _tool = C.DropDown(false);
    private readonly CheckBox _fill = C.CheckBox("Fill");
    private readonly ColorPicker _fillColor = new();
    private readonly CheckBox _outline = C.CheckBox("Outline");
    private readonly Label _colorLabel = C.Label("Color");
    private readonly ColorPicker _strokeColor = new();
    private readonly SliderWithTextBox _size = new(new SliderWithTextBox.IntConstraints(1, 40, 5));
    private readonly LayoutVisibility _shapeVis = new(true);
    private readonly LayoutVisibility _lineVis = new(false);
    private readonly Button _undoLast = C.Button("Undo last");

    private readonly List<DrawOp> _ops = [];
    private DrawOp? _current;
    private float _dpi = 300;

    public DrawEditor(Naps2Config config, UiImageList imageList, ThumbnailController thumbnailController,
        ScanningContext scanningContext) :
        base(config, imageList, thumbnailController)
    {
        _scanningContext = scanningContext;
        Title = "Draw";
        IconName = "pencil";
        HelpText = "Drag on the page to draw. Ctrl+Z removes the last shape. " +
                   "Apply paints the shapes into the page itself.";

        foreach (var (_, name) in Tools)
        {
            _tool.Items.Add(name);
        }
        _tool.SelectedIndex = Array.FindIndex(Tools, t => t.Shape == _lastShape);
        _fill.Checked = _lastFill;
        _outline.Checked = _lastOutline;
        _fillColor.Value = _lastFillColor;
        _strokeColor.Value = _lastStrokeColor;
        _size.IntValue = _lastSize;

        _tool.SelectedIndexChanged += (_, _) => UpdateToolControls();
        _fill.CheckedChanged += (_, _) => RememberSettings();
        _outline.CheckedChanged += (_, _) => RememberSettings();
        _fillColor.ValueChanged += (_, _) => RememberSettings();
        _strokeColor.ValueChanged += (_, _) => RememberSettings();
        _size.ValueChanged += RememberSettings;
        _undoLast.Click += (_, _) => UndoLast();
        UpdateToolControls();
    }

    private DrawShape Shape => Tools[Math.Max(_tool.SelectedIndex, 0)].Shape;

    private bool IsShapeTool => Shape is DrawShape.Rectangle or DrawShape.Ellipse;

    protected override List<Transform> Transforms => throw new NotSupportedException();

    protected override void OnFullSizeImageRendered(IMemoryImage realImage)
    {
        _dpi = realImage.HorizontalResolution > 10 ? realImage.HorizontalResolution : 300;
    }

    protected override LayoutElement CreateControls()
    {
        return L.Column(
            L.Row(
                C.Label("Tool").AlignCenter(),
                _tool,
                _fill.Visible(_shapeVis),
                _fillColor.Visible(_shapeVis),
                _outline.Visible(_shapeVis),
                _colorLabel.Visible(_lineVis),
                _strokeColor,
                C.Filler()
            ),
            C.Label("Line width (pt)"),
            _size
        );
    }

    protected override LayoutElement CreateExtraButtons() => _undoLast;

    protected override void SetDefaultFocus() => OkButton.Focus();

    protected override IMemoryImage RenderPreview() => WorkingImage!.Clone();

    private void UpdateToolControls()
    {
        _shapeVis.IsVisible = IsShapeTool;
        _lineVis.IsVisible = !IsShapeTool;
        RememberSettings();
    }

    private void RememberSettings()
    {
        _lastShape = Shape;
        _lastFill = _fill.IsChecked();
        _lastOutline = _outline.IsChecked();
        _lastFillColor = _fillColor.Value;
        _lastStrokeColor = _strokeColor.Value;
        _lastSize = _size.IntValue;
        _undoLast.Enabled = _ops.Count > 0;
    }

    private float StrokeWidthPx => (float) (Math.Max(_size.IntValue, 1) * _dpi / 72.0);

    private static DrawColor ToDrawColor(Color c) =>
        new((byte) Math.Round(c.R * 255), (byte) Math.Round(c.G * 255), (byte) Math.Round(c.B * 255));

    private static Color ToEtoColor(DrawColor c) => Color.FromArgb(c.R, c.G, c.B);

    private (float X, float Y) ToReal(PointF p) =>
        ((p.X - ViewL) / ViewW * RealImageWidth, (p.Y - ViewT) / ViewH * RealImageHeight);

    private PointF ToView((float X, float Y) p) =>
        new(ViewL + p.X / RealImageWidth * ViewW, ViewT + p.Y / RealImageHeight * ViewH);

    private DrawOp NewOp((float X, float Y) start)
    {
        var shape = Shape;
        DrawColor? fill = null, stroke = null;
        if (shape is DrawShape.Rectangle or DrawShape.Ellipse)
        {
            if (_fill.IsChecked()) fill = ToDrawColor(_fillColor.Value);
            if (_outline.IsChecked()) stroke = ToDrawColor(_strokeColor.Value);
            // Neither ticked: still draw something rather than an invisible shape
            if (fill == null && stroke == null) fill = ToDrawColor(_fillColor.Value);
        }
        else
        {
            stroke = ToDrawColor(_strokeColor.Value);
        }
        return new DrawOp(shape, [start, start], fill, stroke, StrokeWidthPx);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Buttons != MouseButtons.Primary || ViewW <= 0 || ViewH <= 0) return;
        var p = ToReal(e.Location);
        if (p.X < 0 || p.Y < 0 || p.X > RealImageWidth || p.Y > RealImageHeight) return;
        _current = NewOp(p);
        if (_current.Shape == DrawShape.Brush)
        {
            _current = _current with { Points = [p] };
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = Cursors.Crosshair;
        if (_current == null) return;
        var p = ToReal(e.Location);
        p = (Math.Clamp(p.X, 0, RealImageWidth), Math.Clamp(p.Y, 0, RealImageHeight));
        _current = _current.Shape == DrawShape.Brush
            ? _current with { Points = [.._current.Points, p] }
            : _current with { Points = [_current.Points[0], p] };
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_current == null) return;
        var op = _current;
        _current = null;
        if (op.Shape != DrawShape.Brush)
        {
            var (a, b) = (op.Points[0], op.Points[1]);
            bool tooSmall = op.Shape == DrawShape.Line
                ? Math.Abs(a.X - b.X) < 1 && Math.Abs(a.Y - b.Y) < 1
                : Math.Abs(a.X - b.X) < 1 || Math.Abs(a.Y - b.Y) < 1;
            if (tooSmall)
            {
                Invalidate();
                return;
            }
        }
        _ops.Add(op);
        _undoLast.Enabled = true;
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Z && (e.Modifiers.HasFlag(Keys.Control) || e.Modifiers.HasFlag(Keys.Application)))
        {
            UndoLast();
            e.Handled = true;
        }
    }

    private void UndoLast()
    {
        if (_ops.Count == 0) return;
        _ops.RemoveAt(_ops.Count - 1);
        _undoLast.Enabled = _ops.Count > 0;
        Invalidate();
    }

    protected override void Revert()
    {
        _ops.Clear();
        _current = null;
        _undoLast.Enabled = false;
        Invalidate();
    }

    protected override void PaintOverlay(object? sender, PaintEventArgs e)
    {
        if (ViewW <= 0 || ViewH <= 0 || RealImageWidth <= 0) return;
        float scale = ViewW / RealImageWidth;
        foreach (var op in _ops)
        {
            PaintOp(e.Graphics, op, scale);
        }
        if (_current != null)
        {
            PaintOp(e.Graphics, _current, scale);
        }
    }

    private void PaintOp(Graphics g, DrawOp op, float scale)
    {
        float width = Math.Max(op.StrokeWidth * scale, 1);
        switch (op.Shape)
        {
            case DrawShape.Rectangle or DrawShape.Ellipse:
            {
                var p0 = ToView(op.Points[0]);
                var p1 = ToView(op.Points[1]);
                var rect = new RectangleF(Math.Min(p0.X, p1.X), Math.Min(p0.Y, p1.Y),
                    Math.Abs(p1.X - p0.X), Math.Abs(p1.Y - p0.Y));
                if (op.Fill is { } fill)
                {
                    if (op.Shape == DrawShape.Rectangle) g.FillRectangle(ToEtoColor(fill), rect);
                    else g.FillEllipse(ToEtoColor(fill), rect);
                }
                if (op.Stroke is { } stroke)
                {
                    using var pen = new Pen(ToEtoColor(stroke), width);
                    if (op.Shape == DrawShape.Rectangle) g.DrawRectangle(pen, rect);
                    else g.DrawEllipse(pen, rect);
                }
                // A faint guide so a white block on a white page is still visible while drawing
                if (op == _current)
                {
                    using var guide = new Pen(Colors.DodgerBlue, 1) { DashStyle = DashStyles.Dash };
                    g.DrawRectangle(guide, rect);
                }
                break;
            }
            case DrawShape.Line or DrawShape.Brush:
            {
                if (op.Stroke is not { } stroke) break;
                var points = (op.Shape == DrawShape.Line ? op.Points.Take(2) : op.Points).Select(ToView).ToList();
                if (points.Count == 1 || points.All(p => p == points[0]))
                {
                    g.FillEllipse(ToEtoColor(stroke), points[0].X - width / 2, points[0].Y - width / 2, width, width);
                    break;
                }
                using var pen = new Pen(ToEtoColor(stroke), width)
                {
                    LineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                g.DrawLines(pen, points);
                break;
            }
        }
    }

    protected override void Apply()
    {
        if (_ops.Count == 0) return;

        using var original = Image.GetClonedImage();
        using var drawn = PapelDrawing.Draw(original.Render(), _ops);
        var thumbnail = drawn.Clone().PerformTransform(new ThumbnailTransform(ThumbnailController.RenderSize));
        var postProcessingData = original.PostProcessingData with
        {
            Thumbnail = thumbnail,
            ThumbnailTransformState = TransformState.Empty,
            OcrCts = null
        };
        var flattened = _scanningContext
            .CreateProcessedImage(drawn, original.Metadata.Lossless, original.Metadata.Quality,
                original.Metadata.PageSize)
            .WithPostProcessingData(postProcessingData, true);

        // Swap the page for the flattened one (undoable, keeps its place in the list)
        ImageList.Mutate(new ReplacePagesMutation([new UiImage(flattened)]), ListSelection.Of(Image));
    }
}
