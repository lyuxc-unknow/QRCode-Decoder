using CodeReasearch.Models;

namespace CodeReasearch.Services;

public sealed class CompositeBarcodeScannerService(
    params IBarcodeScannerService[] scanners) : IBarcodeScannerService
{
    public BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken)
    {
        if (scanners.Length == 0)
        {
            return new BarcodeScanReport([], TimeSpan.Zero);
        }

        var reports = new BarcodeScanReport?[scanners.Length];
        var actions = scanners
            .Select<IBarcodeScannerService, Action>((scanner, index) =>
                () => reports[index] = scanner.Scan(imageData, cancellationToken))
            .ToArray();

        Parallel.Invoke(
            new ParallelOptions { CancellationToken = cancellationToken },
            actions);

        var completedReports = reports.Select(report => report!).ToArray();
        var combinedResults = completedReports
            .SelectMany(report => report.Results)
            .Select((result, index) => result with { Index = index + 1 })
            .ToArray();
        var duration = completedReports.Max(report => report.Duration);

        return new BarcodeScanReport(combinedResults, duration);
    }
}
