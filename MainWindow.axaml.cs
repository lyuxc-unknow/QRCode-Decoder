using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CodeReasearch.Models;
using CodeReasearch.Services;
using CodeReasearch.ViewModels;
using System.Runtime.InteropServices;

namespace CodeReasearch;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType BarcodeImageFileType = new("条码图片")
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.tif", "*.tiff"]
    };

    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"
    };

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext!;

    public MainWindow()
    {
        InitializeComponent();
        var licenseState = new BarcodeLicenseState(
            true,
            "内置解码器 · 全部格式本地识别");
        DataContext = new MainWindowViewModel(
            new CompositeBarcodeScannerService(
                new ZxingCppBarcodeScannerService(),
                new MuPdfCode16KScannerService(),
                new HanxinBarcodeScannerService(),
                new DotCodeBarcodeScannerService()),
            licenseState);

        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            DropOverlay.IsVisible = true;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        DropOverlay.IsVisible = false;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        DropOverlay.IsVisible = false;

        if (!e.DataTransfer.Contains(DataFormat.File))
        {
            return;
        }

        var items = e.DataTransfer.TryGetFiles();
        if (items is null)
        {
            return;
        }

        var files = new List<IStorageFile>();
        CollectStorageFiles(items, files);

        if (files.Count == 0)
        {
            ViewModel.ShowInputError("没有可用的图片", "拖入的内容中没有支持的图片文件（PNG、JPEG、BMP、GIF、TIFF）。");
            return;
        }

        await ReadAndScanAsync(files);
    }

    // Flatten dropped folders one level so users can drag a whole directory of images.
    private static void CollectStorageFiles(IEnumerable<IStorageItem> items, List<IStorageFile> destination)
    {
        foreach (var item in items)
        {
            if (item is IStorageFile file && IsSupportedImage(file.Name))
            {
                destination.Add(file);
            }
        }
    }

    private static bool IsSupportedImage(string fileName)
        => SupportedImageExtensions.Contains(Path.GetExtension(fileName));

    private async void OpenImage_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择包含二维码或条形码的图片（可多选）",
            AllowMultiple = true,
            FileTypeFilter = [BarcodeImageFileType]
        });

        if (files.Count == 0)
        {
            return;
        }

        await ReadAndScanAsync(files);
    }

    private async Task ReadAndScanAsync(IReadOnlyList<IStorageFile> files)
    {
        var inputs = new List<ImageScanInput>(files.Count);
        foreach (var file in files)
        {
            try
            {
                await using var source = await file.OpenReadAsync();
                using var buffer = new MemoryStream();
                await source.CopyToAsync(buffer);
                inputs.Add(new ImageScanInput(file.Name, buffer.ToArray()));
            }
            catch (Exception exception)
            {
                ViewModel.ShowInputError("图片读取失败", $"{file.Name}：{exception.Message}");
            }
        }

        if (inputs.Count > 0)
        {
            await ViewModel.LoadAndScanAsync(inputs);
        }
    }

    private async void PasteImage_Click(object? sender, RoutedEventArgs e)
    {
        await PasteClipboardImageAsync();
    }

    private async void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            e.Handled = true;
            await PasteClipboardImageAsync();
        }
    }

    private async Task PasteClipboardImageAsync()
    {
        if (Clipboard is null)
        {
            ViewModel.ShowInputError("无法访问剪贴板", "当前平台没有可用的剪贴板服务。");
            return;
        }

        try
        {
            using var bitmap = await Clipboard.TryGetBitmapAsync();
            if (bitmap is null)
            {
                ViewModel.ShowInputError("剪贴板没有图片", "请先使用系统截图工具复制一张图片，再点击“粘贴截图”或按 Ctrl+V。");
                return;
            }

            using var buffer = new MemoryStream();
            bitmap.Save(buffer);
            var fileName = $"剪贴板截图 {DateTime.Now:yyyyMMdd-HHmmss}.png";
            await ViewModel.LoadAndScanAsync(fileName, buffer.ToArray());
        }
        catch (Exception exception)
        {
            ViewModel.ShowInputError("截图读取失败", exception.Message);
        }
    }

    private async void CopyResult_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: BarcodeScanResult result })
        {
            return;
        }

        if (Clipboard is not null)
        {
            await Clipboard.SetTextAsync(result.Text);
        }
    }

    private async void CopyAll_Click(object? sender, RoutedEventArgs e)
    {
        if (Clipboard is not null && ViewModel.HasResults)
        {
            await Clipboard.SetTextAsync(ViewModel.BuildClipboardText());
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        TryEnableDarkTitleBar();
    }

    // Paint the native Windows caption dark so it matches the blueprint theme
    // instead of leaving a bright title bar seam above the window.
    private void TryEnableDarkTitleBar()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var handle = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var enabled = 1;
        const int dwmwaUseImmersiveDarkMode = 20;
        const int dwmwaUseImmersiveDarkModeLegacy = 19;
        if (DwmSetWindowAttribute(handle, dwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(handle, dwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
        }

        // The caption is already painted by the time OnOpened runs, so force a
        // non-client frame refresh to make the dark attribute take effect now.
        const uint swpNoSize = 0x0001;
        const uint swpNoMove = 0x0002;
        const uint swpNoZOrder = 0x0004;
        const uint swpFrameChanged = 0x0020;
        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, swpNoSize | swpNoMove | swpNoZOrder | swpFrameChanged);
    }

    [DllImport("dwmapi.dll", SetLastError = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.Dispose();
        base.OnClosed(e);
    }
}
