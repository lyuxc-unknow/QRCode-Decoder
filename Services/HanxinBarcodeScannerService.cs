using System.Diagnostics;
using System.Text;
using CodeReasearch.Decoder.Hanxin;
using CodeReasearch.Models;

namespace CodeReasearch.Services;

public sealed class HanxinBarcodeScannerService : IBarcodeScannerService
{
    private static readonly HanXinDecoder Decoder = new();

    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        var stopwatch = Stopwatch.StartNew();
        var image = HanXinImageLoader.FromEncoded(imageData);
        cancellationToken.ThrowIfCancellationRequested();

        var decoded = Decoder.Decode(image);
        cancellationToken.ThrowIfCancellationRequested();
        stopwatch.Stop();

        if (decoded is null)
        {
            return new BarcodeScanReport([], stopwatch.Elapsed);
        }

        var text = string.IsNullOrEmpty(decoded.Text) ? "（空内容）" : decoded.Text;
        var byteCount = string.IsNullOrEmpty(decoded.Text) ? 0 : Encoding.UTF8.GetByteCount(decoded.Text);
        var confidence = decoded.CorrectedErrors == 0
            ? "已解码"
            : $"已纠正 {decoded.CorrectedErrors} 个错误";
        var result = new BarcodeScanResult(
            1,
            "Han Xin Code",
            text,
            byteCount,
            0,
            confidence,
            "内置 Hanxin 解码器");

        return new BarcodeScanReport([result], stopwatch.Elapsed);
    }
}
