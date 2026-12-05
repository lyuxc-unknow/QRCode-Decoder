using SkiaSharp;

namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// 使用项目已有的 SkiaSharp 将常见图片格式转换为解码器所需的 8 位灰度图。
/// </summary>
public static class HanXinImageLoader
{
    public static GrayImage FromFile(string path) => FromEncoded(File.ReadAllBytes(path));

    public static GrayImage FromEncoded(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        using var bitmap = SKBitmap.Decode(data)
            ?? throw new InvalidDataException("无法解码图片");
        return FromBitmap(bitmap);
    }

    public static GrayImage FromEncoded(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return FromEncoded(memory.ToArray());
    }

    private static GrayImage FromBitmap(SKBitmap bitmap)
    {
        var pixels = new byte[bitmap.Width * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var color = bitmap.GetPixel(x, y);
                pixels[y * bitmap.Width + x] =
                    (byte)((color.Red * 299 + color.Green * 587 + color.Blue * 114 + 500) / 1000);
            }
        }
        return new GrayImage(bitmap.Width, bitmap.Height, pixels);
    }
}
