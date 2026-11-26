namespace NAPS2.Images.Bitwise;

public enum DrawShape
{
    Rectangle,
    Ellipse,
    Line,
    Brush
}

public readonly record struct DrawColor(byte R, byte G, byte B)
{
    public static readonly DrawColor White = new(255, 255, 255);
    public static readonly DrawColor Black = new(0, 0, 0);

    public bool IsGray => R == G && G == B;
    public bool IsBlackOrWhite => IsGray && R is 0 or 255;
    public byte Luma => (byte) ((R * 299 + G * 587 + B * 114) / 1000);
}

/// <summary>
/// One shape drawn on a page, in the page's pixel coordinates. Rectangle and Ellipse use the first two points as
/// opposite corners; Line uses the first two points; Brush is a freehand path through all points.
/// </summary>
public record DrawOp(
    DrawShape Shape,
    IReadOnlyList<(float X, float Y)> Points,
    DrawColor? Fill,
    DrawColor? Stroke,
    float StrokeWidth);

/// <summary>
/// Paints shapes directly into an image's pixels (no anti-aliasing), so the result is a plain raster page with
/// nothing layered on top. Works with every image backend and pixel format.
/// </summary>
public static class PapelDrawing
{
    /// <summary>
    /// Draws the ops onto the image. The image's pixel format is raised (BW1 → Gray8 → RGB24) only when a color
    /// needs it, in which case the original is disposed and a new image is returned.
    /// </summary>
    public static IMemoryImage Draw(IMemoryImage image, IReadOnlyCollection<DrawOp> ops)
    {
        if (ops.Count == 0) return image;
        image = EnsureFormat(image, ops);
        foreach (var op in ops)
        {
            DrawOne(image, op);
        }
        // The colour content may have changed
        image.LogicalPixelFormat = ImagePixelFormat.Unknown;
        return image;
    }

    private static IMemoryImage EnsureFormat(IMemoryImage image, IReadOnlyCollection<DrawOp> ops)
    {
        var colors = ops.SelectMany(op => new[] { op.Fill, op.Stroke }).OfType<DrawColor>().ToList();
        var needed = colors.All(c => c.IsBlackOrWhite) ? ImagePixelFormat.BW1
            : colors.All(c => c.IsGray) ? ImagePixelFormat.Gray8
            : ImagePixelFormat.RGB24;
        if (image.PixelFormat == ImagePixelFormat.Unknown || image.PixelFormat >= needed)
        {
            return image;
        }
        var copy = image.CopyBlankWithPixelFormat(needed);
        new CopyBitwiseImageOp().Perform(image, copy);
        copy.OriginalFileFormat = image.OriginalFileFormat;
        image.Dispose();
        return copy;
    }

    private static void DrawOne(IMemoryImage image, DrawOp op)
    {
        if (op.Points.Count == 0) return;
        float half = Math.Max(op.StrokeWidth, 1) / 2f;
        switch (op.Shape)
        {
            case DrawShape.Rectangle when op.Points.Count >= 2:
            {
                var (x0, y0, x1, y1) = Normalize(op.Points[0], op.Points[1]);
                if (op.Fill is { } fill)
                {
                    FillWhere(image, fill, x0, y0, x1, y1, (x, y) => x >= x0 && x < x1 && y >= y0 && y < y1);
                }
                if (op.Stroke is { } stroke)
                {
                    FillWhere(image, stroke, x0 - half, y0 - half, x1 + half, y1 + half, (x, y) =>
                        !(x >= x0 + half && x < x1 - half && y >= y0 + half && y < y1 - half));
                }
                break;
            }
            case DrawShape.Ellipse when op.Points.Count >= 2:
            {
                var (x0, y0, x1, y1) = Normalize(op.Points[0], op.Points[1]);
                float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
                float rx = (x1 - x0) / 2, ry = (y1 - y0) / 2;
                if (op.Fill is { } fill && rx > 0 && ry > 0)
                {
                    FillWhere(image, fill, x0, y0, x1, y1, (x, y) => InEllipse(x, y, cx, cy, rx, ry));
                }
                if (op.Stroke is { } stroke)
                {
                    float ox = rx + half, oy = ry + half, ix = rx - half, iy = ry - half;
                    FillWhere(image, stroke, cx - ox, cy - oy, cx + ox, cy + oy, (x, y) =>
                        InEllipse(x, y, cx, cy, ox, oy) && !(ix > 0 && iy > 0 && InEllipse(x, y, cx, cy, ix, iy)));
                }
                break;
            }
            case DrawShape.Line or DrawShape.Brush:
            {
                if (op.Stroke is not { } stroke) break;
                var points = op.Shape == DrawShape.Line ? op.Points.Take(2).ToList() : op.Points.ToList();
                if (points.Count == 1) points.Add(points[0]);
                for (int i = 1; i < points.Count; i++)
                {
                    var a = points[i - 1];
                    var b = points[i];
                    FillWhere(image, stroke,
                        Math.Min(a.X, b.X) - half, Math.Min(a.Y, b.Y) - half,
                        Math.Max(a.X, b.X) + half, Math.Max(a.Y, b.Y) + half,
                        (x, y) => DistSqToSegment(x, y, a, b) <= half * half);
                }
                break;
            }
        }
    }

    private static (float, float, float, float) Normalize((float X, float Y) a, (float X, float Y) b) =>
        (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    private static bool InEllipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1;
    }

    private static float DistSqToSegment(float x, float y, (float X, float Y) a, (float X, float Y) b)
    {
        float vx = b.X - a.X, vy = b.Y - a.Y;
        float lenSq = vx * vx + vy * vy;
        float t = lenSq == 0 ? 0 : Math.Clamp(((x - a.X) * vx + (y - a.Y) * vy) / lenSq, 0, 1);
        float dx = x - (a.X + t * vx), dy = y - (a.Y + t * vy);
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Sets every pixel within the bounds whose centre passes the test.
    /// </summary>
    private static unsafe void FillWhere(IMemoryImage image, DrawColor color, float left, float top, float right,
        float bottom, Func<float, float, bool> test)
    {
        int w = image.Width, h = image.Height;
        int xStart = Math.Max(0, (int) Math.Floor(left));
        int xEnd = Math.Min(w, (int) Math.Ceiling(right));
        int yStart = Math.Max(0, (int) Math.Floor(top));
        int yEnd = Math.Min(h, (int) Math.Ceiling(bottom));
        if (xStart >= xEnd || yStart >= yEnd) return;

        using var lockState = image.Lock(LockMode.ReadWrite, out var data);
        for (int y = yStart; y < yEnd; y++)
        {
            int physY = data.invertY ? h - 1 - y : y;
            byte* row = data.ptr + data.stride * physY;
            for (int x = xStart; x < xEnd; x++)
            {
                if (test(x + 0.5f, y + 0.5f))
                {
                    SetPixel(data, row, x, color);
                }
            }
        }
    }

    private static unsafe void SetPixel(BitwiseImageData data, byte* row, int x, DrawColor color)
    {
        if (data.bitsPerPixel == 1)
        {
            byte mask = (byte) (0x80 >> (x & 7));
            bool bitOn = (color.Luma >= 128) != data.invertColorSpace;
            if (bitOn) row[x >> 3] |= mask;
            else row[x >> 3] &= (byte) ~mask;
            return;
        }
        byte* p = row + x * data.bytesPerPixel;
        if (data.bytesPerPixel == 1)
        {
            *p = data.invertColorSpace ? (byte) (255 - color.Luma) : color.Luma;
            return;
        }
        p[data.rOff] = color.R;
        p[data.gOff] = color.G;
        p[data.bOff] = color.B;
        if (data.hasAlpha) p[data.aOff] = 255;
    }
}
