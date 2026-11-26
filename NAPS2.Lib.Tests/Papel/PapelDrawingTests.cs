using NAPS2.Images.Bitwise;
using NAPS2.Sdk.Tests;
using Xunit;

namespace NAPS2.Lib.Tests.Papel;

public class PapelDrawingTests : ContextualTests
{
    private System.Drawing.Bitmap SaveAndLoad(IMemoryImage image, string name)
    {
        var path = Path.Combine(FolderPath, name);
        image.Save(path);
        return new System.Drawing.Bitmap(path);
    }

    [Fact]
    public void WhiteBlockIsPaintedIntoPixels()
    {
        using var image = LoadImage(ImageResources.dog);
        var ops = new List<DrawOp>
        {
            new(DrawShape.Rectangle, [(10, 10), (60, 40)], DrawColor.White, null, 1)
        };
        using var result = PapelDrawing.Draw(image.Clone(), ops);
        using var bmp = SaveAndLoad(result, "block.png");

        foreach (var (x, y) in new[] { (10, 10), (59, 39), (35, 25) })
        {
            var px = bmp.GetPixel(x, y);
            Assert.True(px.R == 255 && px.G == 255 && px.B == 255, $"({x},{y}) = {px}");
        }
        // Outside the block is untouched
        using var orig = SaveAndLoad(image, "orig.png");
        Assert.Equal(orig.GetPixel(100, 100), bmp.GetPixel(100, 100));
        Assert.Equal(orig.GetPixel(9, 9), bmp.GetPixel(9, 9));
    }

    [Fact]
    public void ColorOnBlackAndWhitePageBecomesColor()
    {
        using var source = LoadImage(ImageResources.dog);
        using var bw = source.CopyBlankWithPixelFormat(ImagePixelFormat.BW1);
        var ops = new List<DrawOp>
        {
            new(DrawShape.Brush, [(5, 5), (50, 50)], null, new DrawColor(255, 0, 0), 6)
        };
        using var result = PapelDrawing.Draw(bw.Clone(), ops);

        Assert.Equal(ImagePixelFormat.RGB24, result.PixelFormat);
        using var bmp = SaveAndLoad(result, "brush.png");
        var px = bmp.GetPixel(30, 30);
        Assert.True(px.R == 255 && px.G == 0 && px.B == 0, $"{px}");
    }

    [Fact]
    public void WhiteOnBlackAndWhitePageStaysBlackAndWhite()
    {
        using var source = LoadImage(ImageResources.dog);
        using var bw = source.CopyBlankWithPixelFormat(ImagePixelFormat.BW1);
        var ops = new List<DrawOp>
        {
            new(DrawShape.Ellipse, [(0, 0), (40, 40)], DrawColor.White, DrawColor.Black, 2)
        };
        using var result = PapelDrawing.Draw(bw.Clone(), ops);

        Assert.Equal(ImagePixelFormat.BW1, result.PixelFormat);
        using var bmp = SaveAndLoad(result, "ellipse.png");
        Assert.Equal(255, bmp.GetPixel(20, 20).R); // filled white centre
        Assert.Equal(0, bmp.GetPixel(20, 0).R); // black outline at the top edge
    }
}
