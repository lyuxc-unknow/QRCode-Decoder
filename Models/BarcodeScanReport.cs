namespace CodeReasearch.Models;

public sealed record BarcodeScanReport(
    IReadOnlyList<BarcodeScanResult> Results,
    TimeSpan Duration);
