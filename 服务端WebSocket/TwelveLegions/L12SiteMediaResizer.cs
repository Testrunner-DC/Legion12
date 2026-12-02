using System.Collections.Concurrent;
using SkiaSharp;

namespace TwelveLegions.Server;

/// <summary>
/// 站点配图的按宽度变体（NET）。desktop 变体常常是 2000px 以上的原图，
/// 而首页在 1280 视口下只需要一半宽度——直接下发原图等于多传一倍字节。
/// 这里在请求时按档位缩放并编码为 WebP，结果按 (hash,width) 缓存，
/// 目的是省带宽，不改变任何已存文件，也不影响管理端上传流程。
/// </summary>
public static class L12SiteMediaResizer
{
    public static readonly int[] AllowedWidths = [480, 768, 1280, 1920];

    private const int CacheCapacity = 96;
    private const int Quality = 82;
    private static readonly ConcurrentDictionary<string, byte[]> Cache = new(StringComparer.Ordinal);

    /// <summary>
    /// 把请求宽度**向上**吸附到允许档位：宁可多给一点像素，也不下发比显示宽度更小的图
    /// （否则浏览器放大就会糊）。同时避免把缓存打散成无数种尺寸。
    /// </summary>
    public static int NormalizeWidth(int requested)
    {
        if (requested <= 0) return AllowedWidths[0];
        foreach (var width in AllowedWidths)
            if (requested <= width) return width;
        return AllowedWidths[^1];
    }

    public static byte[]? Resize(string path, string hash, int width)
    {
        var key = $"{hash}:{width}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        try
        {
            using var original = SKBitmap.Decode(path);
            if (original is null || original.Width <= 0) return null;
            // 已经不比目标宽就不放大，直接交给调用方回落到原图。
            if (original.Width <= width) return null;
            var height = Math.Max(1, (int)Math.Round(original.Height * (double)width / original.Width));
            using var scaled = new SKBitmap(new SKImageInfo(width, height, original.ColorType, original.AlphaType));
            using (var canvas = new SKCanvas(scaled))
            using (var source = SKImage.FromBitmap(original))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawImage(source, new SKRect(0, 0, width, height),
                    new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            }
            using var image = SKImage.FromBitmap(scaled);
            using var data = image.Encode(SKEncodedImageFormat.Webp, Quality);
            if (data is null) return null;
            var bytes = data.ToArray();
            if (Cache.Count >= CacheCapacity) Cache.Clear();
            Cache[key] = bytes;
            return bytes;
        }
        catch
        {
            // 解码失败就走原图，绝不让配图因为缩放挂掉。
            return null;
        }
    }
}
