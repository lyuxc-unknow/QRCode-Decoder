using System.Diagnostics;
using System.Text;
using CodeReasearch.Decoder.DotCode;
using CodeReasearch.Models;

namespace CodeReasearch.Services;

public sealed class DotCodeBarcodeScannerService : IBarcodeScannerService
{
    private static readonly DotCodeDecoder Decoder = new();

    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        var stopwatch = Stopwatch.StartNew();
        var image = DotCodeImageLoader.FromEncoded(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        var decoded = Decoder.Decode(image);
        cancellationToken.ThrowIfCancellationRequested();
        stopwatch.Stop();

        if (decoded is null)
            return new BarcodeScanReport([], stopwatch.Elapsed);

        var text = string.IsNullOrEmpty(decoded.Text) ? "（空内容）" : decoded.Text;
        var byteCount = string.IsNullOrEmpty(decoded.Text) ? 0 : Encoding.UTF8.GetByteCount(decoded.Text);
        var confidence = decoded.CorrectedErrors == 0
            ? "已解码"
            : $"已纠正 {decoded.CorrectedErrors} 个错误";
        var format = decoded.IsGs1 ? "GS1 DotCode" : "DotCode";
        var result = new BarcodeScanResult(
            1,
            format,
            text,
            byteCount,
            0,
            confidence,
            "内置 DotCode 解码器");

        return new BarcodeScanReport([result], stopwatch.Elapsed);
    }
}
