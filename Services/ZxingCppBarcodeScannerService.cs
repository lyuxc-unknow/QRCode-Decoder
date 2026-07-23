using System.Diagnostics;
using CodeReasearch.Models;
using SkiaSharp;
using ZXingCpp;
using ZXingReader = ZXingCpp.BarcodeReader;

namespace CodeReasearch.Services;

public sealed class ZxingCppBarcodeScannerService : IBarcodeScannerService
{
    private static readonly BarcodeFormats SupportedFormats = new(
    [
        BarcodeFormat.QRCode,
        BarcodeFormat.Code128,
        BarcodeFormat.DataMatrix,
        BarcodeFormat.PDF417,
        BarcodeFormat.Aztec,
        BarcodeFormat.MaxiCode
    ]);

    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        using var sourceBitmap = SKBitmap.Decode(imageData)
            ?? throw new InvalidDataException("ZXing-C++ 无法解码所选图片。请尝试 PNG、JPEG、BMP、GIF 或 TIFF 格式。");
        using var grayscaleBitmap = sourceBitmap.Copy(SKColorType.Gray8)
            ?? throw new InvalidOperationException("无法将图片转换为灰度像素格式。");

        var imageView = new ImageView(
            grayscaleBitmap.GetPixels(),
            grayscaleBitmap.Width,
            grayscaleBitmap.Height,
            ImageFormat.Lum);

        var reader = new ZXingReader
        {
            Formats = SupportedFormats,
            TryHarder = true,
            TryRotate = true,
            TryInvert = true,
            TryDownscale = true,
            MaxNumberOfSymbols = 255,
            TextMode = TextMode.Plain
        };

        var stopwatch = Stopwatch.StartNew();
        var barcodes = reader.From(imageView);
        stopwatch.Stop();

        cancellationToken.ThrowIfCancellationRequested();

        var results = new List<BarcodeScanResult>(barcodes.Length);
        foreach (var barcode in barcodes)
        {
            using (barcode)
            {
                results.Add(new BarcodeScanResult(
                    results.Count + 1,
                    NormalizeFormatName(barcode.Format.ToString()),
                    GetDisplayText(barcode),
                    barcode.Bytes?.Length ?? 0,
                    0,
                    "已解码",
                    "ZXing-C++"));
            }
        }

        return new BarcodeScanReport(results, stopwatch.Elapsed);
    }

    private static string GetDisplayText(Barcode barcode)
    {
        if (!string.IsNullOrEmpty(barcode.Text))
        {
            return barcode.Text;
        }

        return barcode.Bytes is { Length: > 0 }
            ? $"0x{Convert.ToHexString(barcode.Bytes)}"
            : "（空内容）";
    }

    private static string NormalizeFormatName(string format) => format switch
    {
        "QRCode" or "QR Code" => "QR",
        "Code 128" => "Code128",
        "Data Matrix" => "DataMatrix",
        "PDF417" => "Pdf417",
        _ => format
    };
}
