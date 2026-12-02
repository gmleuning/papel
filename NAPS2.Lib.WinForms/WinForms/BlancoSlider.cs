using System.Drawing;
using System.Windows.Forms;

namespace NAPS2.WinForms;

/// <summary>
/// The Blanco slider: a hairline ink track with short ticks and a small square ink thumb. It sits exactly over a
/// stock TrackBar and drives it, so whatever listens to the TrackBar keeps working.
/// </summary>
public class BlancoSlider : Control
{
    private readonly TrackBar _bar;
    private bool _dragging;

    private BlancoSlider(TrackBar bar)
    {
        _bar = bar;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Blanco.PageWhite;
        Cursor = Cursors.Hand;
        TabStop = false;
        bar.ValueChanged += (_, _) => Invalidate();
        bar.EnabledChanged += (_, _) => Invalidate();
        bar.LocationChanged += (_, _) => Follow();
        bar.SizeChanged += (_, _) => Follow();
        bar.VisibleChanged += (_, _) => Follow();
        bar.ParentChanged += (_, _) => Attach();
        bar.Disposed += (_, _) => Dispose();
    }

    /// <summary>Covers a TrackBar with a Blanco slider.</summary>
    public static void Cover(TrackBar bar)
    {
        var slider = new BlancoSlider(bar);
        slider.Attach();
    }

    private void Attach()
    {
        if (_bar.Parent == null || _bar.Parent == Parent) return;
        Parent?.Controls.Remove(this);
        _bar.Parent.Controls.Add(this);
        Follow();
    }

    private void Follow()
    {
        Bounds = _bar.Bounds;
        Visible = _bar.Visible;
        BringToFront();
    }

    private float S => DeviceDpi / 96f;
    private int Inset => (int) Math.Round(8 * S);
    private bool Vertical => _bar.Orientation == Orientation.Vertical;

    private float Fraction
    {
        get
        {
            int range = _bar.Maximum - _bar.Minimum;
            return range <= 0 ? 0 : (_bar.Value - _bar.Minimum) / (float) range;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var ink = _bar.Enabled ? Blanco.Ink : Blanco.Sand;
        int len = (Vertical ? Height : Width) - 2 * Inset;
        if (len <= 0) return;
        float mid = (Vertical ? Width : Height) / 2f;
        // Track and ticks
        int range = _bar.Maximum - _bar.Minimum;
        int step = _bar.TickFrequency > 0 ? _bar.TickFrequency : Math.Max(1, range / 10);
        int tickCount = range > 0 ? Math.Min(40, range / Math.Max(1, step)) : 0;
        float tick = 4 * S;
        if (Vertical)
        {
            Blanco.SoftLine(g, ink, mid, Inset, mid, Inset + len);
            for (int i = 0; i <= tickCount; i++)
            {
                float y = Inset + len - len * i / (float) Math.Max(1, tickCount);
                Blanco.SoftLine(g, Blanco.Mix(BackColor, ink, 0.5), mid + 5 * S, y, mid + 5 * S + tick, y);
            }
        }
        else
        {
            Blanco.SoftLine(g, ink, Inset, mid, Inset + len, mid);
            for (int i = 0; i <= tickCount; i++)
            {
                float x = Inset + len * i / (float) Math.Max(1, tickCount);
                Blanco.SoftLine(g, Blanco.Mix(BackColor, ink, 0.5), x, mid + 5 * S, x, mid + 5 * S + tick);
            }
        }
        // The thumb: a small square, filled ink
        float t = 9 * S;
        float pos = Vertical ? Inset + len * (1 - Fraction) : Inset + len * Fraction;
        var thumb = Vertical
            ? new RectangleF(mid - t / 2, pos - t / 2, t, t)
            : new RectangleF(pos - t / 2, mid - t / 2, t, t);
        using var fill = new SolidBrush(ink);
        g.FillRectangle(fill, thumb);
    }

    private void SetFromPoint(Point p)
    {
        int len = (Vertical ? Height : Width) - 2 * Inset;
        if (len <= 0) return;
        float f = Vertical ? 1 - (p.Y - Inset) / (float) len : (p.X - Inset) / (float) len;
        f = Math.Clamp(f, 0, 1);
        int value = _bar.Minimum + (int) Math.Round(f * (_bar.Maximum - _bar.Minimum));
        if (value != _bar.Value) _bar.Value = value;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!_bar.Enabled || e.Button != MouseButtons.Left) return;
        _dragging = true;
        Capture = true;
        _bar.Focus();
        SetFromPoint(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) SetFromPoint(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
        Capture = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_bar.Enabled) return;
        int step = Math.Max(1, _bar.SmallChange);
        _bar.Value = Math.Clamp(_bar.Value + Math.Sign(e.Delta) * step, _bar.Minimum, _bar.Maximum);
    }
}
