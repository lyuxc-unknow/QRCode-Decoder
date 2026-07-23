namespace CodeReasearch.Models;

public sealed record ImageScanGroup(
    int Index,
    string FileName,
    long FileSize,
    IReadOnlyList<BarcodeScanResult> Results,
    TimeSpan Duration,
    string? ErrorMessage = null)
{
    public string IndexText => $"图片 {Index:00}";

    public string FileSizeText => FormatFileSize(FileSize);

    public string DurationText => $"{Duration.TotalMilliseconds:N0} ms";

    public bool HasResults => Results.Count > 0;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string SummaryText => HasError
        ? "扫描失败"
        : HasResults
            ? $"识别到 {Results.Count} 个结果"
            : "未识别到条码";

    private static string FormatFileSize(long byteCount)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        var size = (double)byteCount;
        var unitIndex = 0;

        while (size >= 1024 && unitIndex < units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return $"{size:0.##} {units[unitIndex]}";
    }
}
