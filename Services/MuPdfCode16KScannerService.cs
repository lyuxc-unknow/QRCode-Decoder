using System.Diagnostics;
using CodeReasearch.Models;
using SkiaSharp;

namespace CodeReasearch.Services;

public sealed class MuPdfCode16KScannerService : IBarcodeScannerService
{
    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        using var bitmap = SKBitmap.Decode(imageData)
            ?? throw new InvalidDataException("MuPDF.NET 无法解码所选图片。请尝试 PNG、JPEG、BMP、GIF 或 TIFF 格式。");

        var reader = new MuPDF.NET.BarcodeReader("CODE16K", null!);
        var stopwatch = Stopwatch.StartNew();
        var found = reader.Decode(bitmap);
        stopwatch.Stop();

        cancellationToken.ThrowIfCancellationRequested();

        if (!found)
        {
            if (reader.GotException && !string.IsNullOrWhiteSpace(reader.ExceptionMessage))
            {
                throw new InvalidOperationException(reader.ExceptionMessage);
            }

            return new BarcodeScanReport([], stopwatch.Elapsed);
        }

        var results = reader.GetFoundBarcodesAsStrings()
            .Select((text, index) => new BarcodeScanResult(
                index + 1,
                "Code16K",
                string.IsNullOrEmpty(text) ? "（空内容）" : text,
                string.IsNullOrEmpty(text) ? 0 : System.Text.Encoding.UTF8.GetByteCount(text),
                0,
                "已解码",
                "MuPDF.NET"))
            .ToArray();

        return new BarcodeScanReport(results, stopwatch.Elapsed);
    }
}
