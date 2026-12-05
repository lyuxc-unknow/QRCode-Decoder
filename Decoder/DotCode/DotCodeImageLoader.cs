using SkiaSharp;

namespace CodeReasearch.Decoder.DotCode;

/// <summary>
/// 使用项目已有的 SkiaSharp 将常见图片格式转换为 DotCode 解码器所需的灰度图。
/// 透明像素会先合成到白色背景，避免透明 PNG 被误判为整片暗区。
/// </summary>
public static class DotCodeImageLoader
{
    public static DotCodeGrayImage FromFile(string path) => FromEncoded(File.ReadAllBytes(path));

    public static DotCodeGrayImage FromEncoded(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        using var bitmap = SKBitmap.Decode(data)
            ?? throw new InvalidDataException("无法解码图片");
        return FromBitmap(bitmap);
    }

    public static DotCodeGrayImage FromEncoded(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return FromEncoded(memory.ToArray());
    }

    private static DotCodeGrayImage FromBitmap(SKBitmap bitmap)
    {
        var pixels = new byte[bitmap.Width * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var color = bitmap.GetPixel(x, y);
                var alpha = color.Alpha;
                var red = (color.Red * alpha + 255 * (255 - alpha)) / 255;
                var green = (color.Green * alpha + 255 * (255 - alpha)) / 255;
                var blue = (color.Blue * alpha + 255 * (255 - alpha)) / 255;
                pixels[y * bitmap.Width + x] =
                    (byte)((red * 299 + green * 587 + blue * 114 + 500) / 1000);
            }
        }

        return new DotCodeGrayImage(bitmap.Width, bitmap.Height, pixels);
    }
}
