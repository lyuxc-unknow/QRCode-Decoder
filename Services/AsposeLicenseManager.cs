using Aspose.BarCode;

namespace CodeReasearch.Services;

public sealed record BarcodeLicenseState(bool IsLicensed, string Description);

public static class AsposeLicenseManager
{
    private const string LicenseEnvironmentVariable = "ASPOSE_BARCODE_LICENSE";
    private const string DefaultLicenseFileName = "Aspose.BarCode.lic";

    public static BarcodeLicenseState TryApplyLicense()
    {
        var candidates = new[]
        {
            Environment.GetEnvironmentVariable(LicenseEnvironmentVariable),
            Path.Combine(AppContext.BaseDirectory, DefaultLicenseFileName),
            Path.Combine(Environment.CurrentDirectory, DefaultLicenseFileName)
        };

        var licensePath = candidates.FirstOrDefault(path =>
            !string.IsNullOrWhiteSpace(path) && File.Exists(path));

        if (licensePath is null)
        {
            return new BarcodeLicenseState(
                false,
                "评估模式 · 可通过 ASPOSE_BARCODE_LICENSE 或程序目录许可证启用正式授权");
        }

        try
        {
            var license = new License();
            license.SetLicense(licensePath);
            return new BarcodeLicenseState(true, "Aspose.BarCode 正式授权已加载");
        }
        catch (Exception exception)
        {
            return new BarcodeLicenseState(
                false,
                $"许可证加载失败，当前为评估模式：{exception.Message}");
        }
    }
}
