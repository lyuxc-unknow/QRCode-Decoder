using System.Diagnostics;
using Aspose.BarCode.BarCodeRecognition;
using CodeReasearch.Models;

namespace CodeReasearch.Services;

public sealed class AsposeBarcodeScannerService(BarcodeLicenseState licenseState) : IBarcodeScannerService
{
    private static readonly BaseDecodeType[] SupportedDecodeTypes =
    [
        DecodeType.HanXin,
        DecodeType.DotCode
    ];

    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        using var imageStream = new MemoryStream(imageData, writable: false);
        using var reader = new BarCodeReader(imageStream, SupportedDecodeTypes)
        {
            Timeout = 20_000,
            QualitySettings = QualitySettings.HighQuality
        };

        reader.BarcodeSettings.DetectEncoding = true;
        reader.BarcodeSettings.OnlyRequestedTypes = true;

        using var cancellationRegistration = cancellationToken.Register(reader.Abort);
        var stopwatch = Stopwatch.StartNew();
        var barcodes = reader.ReadBarCodes();
        stopwatch.Stop();

        cancellationToken.ThrowIfCancellationRequested();

        var results = barcodes
            .Select((barcode, index) => new BarcodeScanResult(
                index + 1,
                barcode.CodeTypeName,
                GetDisplayText(barcode),
                barcode.CodeBytes?.Length ?? 0,
                barcode.ReadingQuality,
                barcode.Confidence.ToString(),
                "Aspose.BarCode"))
            .ToArray();

        return new BarcodeScanReport(results, stopwatch.Elapsed);
    }

    // 评估模式下 Aspose 会用 * 遮挡约 30% 的解码内容；此时在识别内容后追加
    // 许可证描述，向用户说明内容不完整的原因。正式授权时只返回识别内容。
    private string GetDisplayText(BarCodeResult barcode)
    {
        var content = GetRecognizedContent(barcode);

        return licenseState.IsLicensed
            ? content
            : $"{content}\n\n{licenseState.Description}";
    }

    private static string GetRecognizedContent(BarCodeResult barcode)
    {
        if (!string.IsNullOrEmpty(barcode.CodeText))
        {
            return barcode.CodeText;
        }

        return barcode.CodeBytes is { Length: > 0 }
            ? $"0x{Convert.ToHexString(barcode.CodeBytes)}"
            : "（空内容）";
    }
}
