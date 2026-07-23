namespace CodeReasearch.Models;

public sealed record BarcodeScanResult(
    int Index,
    string Format,
    string Text,
    int ByteCount,
    double ReadingQuality,
    string Confidence,
    string Engine)
{
    public string IndexText => $"#{Index:00}";

    public string ByteCountText => $"{ByteCount:N0} bytes";

    public bool HasQuality => ReadingQuality > 0;

    public string QualityText => ReadingQuality > 0
        ? $"{ReadingQuality:0.#}%"
        : "未提供";

    public string ConfidenceText => string.IsNullOrWhiteSpace(Confidence)
        ? "未知"
        : Confidence;
}
