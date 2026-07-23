using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using Avalonia.Media.Imaging;
using CodeReasearch.Models;
using CodeReasearch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CodeReasearch.ViewModels;

public sealed class MainWindowViewModel : ObservableObject, IDisposable
{
    private const int MaximumImageSize = 100 * 1024 * 1024;

    private readonly IBarcodeScannerService _scannerService;
    private IReadOnlyList<ImageScanInput> _batchInputs = [];
    private CancellationTokenSource? _scanCancellation;
    private byte[]? _imageData;
    private Bitmap? _previewImage;
    private string _fileName = "尚未选择图片";
    private string _fileSizeText = "—";
    private string _statusTitle = "等待扫描";
    private string _statusDetail = "选择一张或多张条码图片，也可以直接粘贴截图。";
    private string _scanDurationText = "—";
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private bool _hasError;

    public MainWindowViewModel(
        IBarcodeScannerService scannerService,
        BarcodeLicenseState licenseState)
    {
        _scannerService = scannerService;
        LicenseStatus = licenseState.Description;
        IsLicensed = licenseState.IsLicensed;

        RescanCommand = new AsyncRelayCommand(RescanAsync, CanRescan);
        ClearCommand = new RelayCommand(Clear, CanClear);
    }

    public ObservableCollection<ImageScanGroup> ScanGroups { get; } = [];

    public IAsyncRelayCommand RescanCommand { get; }

    public IRelayCommand ClearCommand { get; }

    public string LicenseStatus { get; }

    public bool IsLicensed { get; }

    public bool IsEvaluationMode => !IsLicensed;

    public Bitmap? PreviewImage
    {
        get => _previewImage;
        private set => SetProperty(ref _previewImage, value);
    }

    public string FileName
    {
        get => _fileName;
        private set => SetProperty(ref _fileName, value);
    }

    public string FileSizeText
    {
        get => _fileSizeText;
        private set => SetProperty(ref _fileSizeText, value);
    }

    public string StatusTitle
    {
        get => _statusTitle;
        private set => SetProperty(ref _statusTitle, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    public string ScanDurationText
    {
        get => _scanDurationText;
        private set => SetProperty(ref _scanDurationText, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value))
            {
                return;
            }

            NotifyStateChanged();
            RescanCommand.NotifyCanExecuteChanged();
            ClearCommand.NotifyCanExecuteChanged();
        }
    }

    public bool HasError
    {
        get => _hasError;
        private set
        {
            if (SetProperty(ref _hasError, value))
            {
                NotifyStateChanged();
            }
        }
    }

    public bool HasImage => _batchInputs.Count > 0;

    public bool HasScanGroups => ScanGroups.Count > 0;

    public bool HasResults => ScanGroups.Any(group => group.HasResults);

    public bool ShowEmptyState => !HasImage && !IsBusy;

    public bool ShowNoResultsState => HasImage && !IsBusy && !HasScanGroups && !HasError;

    public string ResultCountText
    {
        get
        {
            var resultCount = ScanGroups.Sum(group => group.Results.Count);
            return HasScanGroups
                ? $"{ScanGroups.Count} 张图片 · {resultCount} 个结果"
                : "暂无结果";
        }
    }

    public async Task LoadAndScanAsync(string fileName, byte[] imageData)
    {
        await LoadAndScanAsync([new ImageScanInput(fileName, imageData)]);
    }

    public async Task LoadAndScanAsync(IReadOnlyList<ImageScanInput> inputs)
    {
        if (inputs.Count == 0)
        {
            return;
        }

        CancelCurrentScan();
        _batchInputs = inputs.ToArray();
        _imageData = null;
        ReplacePreview(null);
        ScanGroups.Clear();
        FileName = inputs.Count == 1 ? inputs[0].FileName : $"已选择 {inputs.Count} 张图片";
        FileSizeText = inputs.Count == 1 ? FormatFileSize(inputs[0].ImageData.LongLength) : "批量";
        ScanDurationText = "—";
        ErrorMessage = string.Empty;
        HasError = false;
        StatusTitle = "准备扫描";
        StatusDetail = $"将按选择顺序扫描 {inputs.Count} 张图片，结果会依次显示在右侧。";
        NotifyResultsChanged();
        NotifyStateChanged();
        RescanCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();

        await ScanBatchAsync();
    }

    public void ShowInputError(string title, string detail)
    {
        StatusTitle = title;
        StatusDetail = detail;
        ErrorMessage = detail;
        HasError = true;
    }

    public string BuildClipboardText()
    {
        var builder = new StringBuilder();

        foreach (var group in ScanGroups)
        {
            if (builder.Length > 0)
            {
                builder.AppendLine().AppendLine();
            }

            builder.Append('[').Append(group.IndexText).Append("] ").AppendLine(group.FileName);
            if (group.HasError)
            {
                builder.Append("错误：").Append(group.ErrorMessage);
                continue;
            }

            foreach (var result in group.Results)
            {
                builder.Append('[').Append(result.Format).AppendLine("]");
                builder.AppendLine(result.Text);
            }
        }

        return builder.ToString().TrimEnd();
    }

    private bool CanRescan() => HasImage && !IsBusy;

    private bool CanClear() => HasImage && !IsBusy;

    private Task RescanAsync() => ScanBatchAsync();

    private async Task ScanBatchAsync()
    {
        if (_batchInputs.Count == 0)
        {
            return;
        }

        CancelCurrentScan();
        var cancellation = new CancellationTokenSource();
        _scanCancellation = cancellation;
        ScanGroups.Clear();
        NotifyResultsChanged();
        HasError = false;
        ErrorMessage = string.Empty;
        IsBusy = true;
        StatusTitle = "正在识别";
        StatusDetail = $"共 { _batchInputs.Count } 张图片，识别结果会逐张追加到右侧。";
        var batchStopwatch = Stopwatch.StartNew();

        try
        {
            for (var index = 0; index < _batchInputs.Count; index++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var input = _batchInputs[index];
                var imageNumber = index + 1;
                FileName = input.FileName;
                FileSizeText = FormatFileSize(input.ImageData.LongLength);
                StatusDetail = $"正在扫描第 {imageNumber}/{_batchInputs.Count} 张：{input.FileName}";

                if (input.ImageData.Length == 0)
                {
                    AddGroup(new ImageScanGroup(imageNumber, input.FileName, 0, [], TimeSpan.Zero, "图片没有可读取的数据。"));
                    continue;
                }

                if (input.ImageData.Length > MaximumImageSize)
                {
                    AddGroup(new ImageScanGroup(imageNumber, input.FileName, input.ImageData.LongLength, [], TimeSpan.Zero, "图片超过 100 MB 限制。"));
                    continue;
                }

                Bitmap preview;
                try
                {
                    using var previewStream = new MemoryStream(input.ImageData, writable: false);
                    preview = new Bitmap(previewStream);
                }
                catch (Exception exception)
                {
                    AddGroup(new ImageScanGroup(imageNumber, input.FileName, input.ImageData.LongLength, [], TimeSpan.Zero, GetFriendlyError(exception)));
                    continue;
                }

                _imageData = input.ImageData;
                ReplacePreview(preview);
                NotifyStateChanged();

                try
                {
                    var report = await Task.Run(
                        () => _scannerService.Scan(input.ImageData, cancellation.Token),
                        cancellation.Token);
                    AddGroup(new ImageScanGroup(imageNumber, input.FileName, input.ImageData.LongLength, report.Results, report.Duration));
                    ScanDurationText = $"{report.Duration.TotalMilliseconds:N0} ms";
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    AddGroup(new ImageScanGroup(imageNumber, input.FileName, input.ImageData.LongLength, [], TimeSpan.Zero, GetFriendlyError(exception)));
                }
            }

            batchStopwatch.Stop();
            ScanDurationText = $"{batchStopwatch.Elapsed.TotalMilliseconds:N0} ms";
            var totalResults = ScanGroups.Sum(group => group.Results.Count);
            StatusTitle = totalResults > 0 ? "批量识别完成" : "批量识别完成，未发现条码";
            StatusDetail = $"已处理 {_batchInputs.Count} 张图片，共识别到 {totalResults} 个结果。";
            NotifyResultsChanged();
        }
        catch (OperationCanceledException)
        {
            // Selecting another batch or closing the window intentionally cancels the old scan.
        }
        finally
        {
            if (ReferenceEquals(_scanCancellation, cancellation))
            {
                IsBusy = false;
                _scanCancellation = null;
                NotifyStateChanged();
            }

            cancellation.Dispose();
        }
    }

    private void AddGroup(ImageScanGroup group)
    {
        ScanGroups.Add(group);
        NotifyResultsChanged();
    }

    private void Clear()
    {
        CancelCurrentScan();
        _batchInputs = [];
        _imageData = null;
        ReplacePreview(null);
        ScanGroups.Clear();
        FileName = "尚未选择图片";
        FileSizeText = "—";
        ScanDurationText = "—";
        StatusTitle = "等待扫描";
        StatusDetail = "选择一张或多张条码图片，也可以直接粘贴截图。";
        ErrorMessage = string.Empty;
        HasError = false;
        NotifyResultsChanged();
        NotifyStateChanged();
        RescanCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }

    private void ReplacePreview(Bitmap? bitmap)
    {
        var previous = PreviewImage;
        PreviewImage = bitmap;
        previous?.Dispose();
    }

    private void CancelCurrentScan()
    {
        var cancellation = _scanCancellation;
        _scanCancellation = null;
        cancellation?.Cancel();
    }

    private void NotifyResultsChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasScanGroups));
        OnPropertyChanged(nameof(ResultCountText));
        OnPropertyChanged(nameof(ShowNoResultsState));
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(HasImage));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ShowNoResultsState));
    }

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

    private static string GetFriendlyError(Exception exception)
    {
        if (exception.Message.Contains("license", StringComparison.OrdinalIgnoreCase))
        {
            return "Aspose.BarCode 许可证不可用或已过期，请检查许可证配置。";
        }

        if (exception.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            return "识别超时，请尝试裁剪图片或降低图片分辨率。";
        }

        return exception.Message;
    }

    public void Dispose()
    {
        CancelCurrentScan();
        _scanCancellation?.Dispose();
        _scanCancellation = null;
        ReplacePreview(null);
    }
}
