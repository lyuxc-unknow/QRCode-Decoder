using CodeReasearch.Models;

namespace CodeReasearch.Services;

public interface IBarcodeScannerService
{
    BarcodeScanReport Scan(byte[] imageData, CancellationToken cancellationToken);
}
