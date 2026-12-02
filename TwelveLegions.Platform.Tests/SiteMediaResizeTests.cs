using SkiaSharp;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

// NET：站点配图的按宽度变体。带宽在这里是真实成本，所以判据不是"能跑"，而是
// "档位吸附稳定 + 真的比原图小 + 解码失败时安全回落"。
public sealed class SiteMediaResizeTests
{
    [Theory]
    [InlineData(1, 480)]
    [InlineData(400, 480)]
    [InlineData(600, 768)]
    [InlineData(1200, 1280)]
    [InlineData(2000, 1920)]
    [InlineData(99999, 1920)]
    public void RequestedWidthsSnapToTheNearestAllowedStep(int requested, int expected)
        => Assert.Equal(expected, L12SiteMediaResizer.NormalizeWidth(requested));

    [Fact]
    public void ResizeDownscalesToTheRequestedWidthAndShrinksThePayload()
    {
        var directory = Path.Combine(Path.GetTempPath(), "l12-media-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "source.webp");
            using (var bitmap = new SKBitmap(new SKImageInfo(2000, 1000, SKColorType.Bgra8888, SKAlphaType.Premul)))
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.SteelBlue);
                canvas.DrawCircle(1000, 500, 400, new SKPaint { Color = SKColors.Gold, IsAntialias = true });
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Webp, 90);
                File.WriteAllBytes(path, data.ToArray());
            }
            var originalBytes = new FileInfo(path).Length;

            var resized = L12SiteMediaResizer.Resize(path, "hash-fixture", 480);
            Assert.NotNull(resized);
            using var decoded = SKBitmap.Decode(resized!);
            Assert.Equal(480, decoded.Width);
            Assert.Equal(240, decoded.Height);
            Assert.True(resized!.Length < originalBytes, $"缩放后应更小：{resized.Length} vs {originalBytes}");

            // 第二次命中缓存，内容必须一致（缓存不得改变输出）。
            var again = L12SiteMediaResizer.Resize(path, "hash-fixture", 480);
            Assert.Equal(resized.Length, again!.Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ResizeRefusesToUpscaleAndFallsBackSafelyOnBadInput()
    {
        var directory = Path.Combine(Path.GetTempPath(), "l12-media-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var small = Path.Combine(directory, "small.webp");
            using (var bitmap = new SKBitmap(new SKImageInfo(200, 100, SKColorType.Bgra8888, SKAlphaType.Premul)))
            using (var image = SKImage.FromBitmap(bitmap))
            using (var data = image.Encode(SKEncodedImageFormat.Webp, 80))
                File.WriteAllBytes(small, data.ToArray());
            Assert.Null(L12SiteMediaResizer.Resize(small, "small-hash", 1280));

            var broken = Path.Combine(directory, "broken.webp");
            File.WriteAllText(broken, "not an image");
            Assert.Null(L12SiteMediaResizer.Resize(broken, "broken-hash", 480));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
