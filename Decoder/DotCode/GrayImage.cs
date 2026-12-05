namespace CodeReasearch.Decoder.DotCode;

/// <summary>
/// 与 UI/图像库无关的 8 位灰度图，行优先存储。
/// </summary>
public sealed class DotCodeGrayImage
{
    private readonly byte[] _pixels;

    public DotCodeGrayImage(int width, int height, byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != width * height)
            throw new ArgumentException("像素缓冲区长度与图像尺寸不匹配", nameof(pixels));

        Width = width;
        Height = height;
        _pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte this[int x, int y] => _pixels[y * Width + x];

    public ReadOnlySpan<byte> Pixels => _pixels;
}
