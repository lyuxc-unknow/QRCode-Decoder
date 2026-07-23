# CodeReasearch 多格式条码扫描器

基于 Avalonia 12、ZXing-C++、MuPDF.NET 和 Aspose.BarCode 的本地图像扫码工具，支持：

- QR Code
- Code 128
- Data Matrix
- PDF417
- Aztec Code
- Han Xin Code
- DotCode
- MaxiCode
- Code 16K

## 运行

```powershell
dotnet run
```

选择 PNG、JPEG、BMP、GIF 或 TIFF 图片后，程序会在后台线程中按选择顺序批量扫描，并在右侧按图片分组依次显示全部识别结果。也可以点击“粘贴截图”，或直接按 `Ctrl+V` 识别剪贴板中的截图。

## Aspose.BarCode 许可证

常用格式由 Apache-2.0 许可证的 ZXing-C++ 识别。Code 16K 由 MuPDF.NET 识别，可依据 Artifex Community License 永久用于个人、教育及其他非商业项目。

目前只有 Han Xin、DotCode 仍由 Aspose.BarCode 识别；未配置许可证时这两种格式会以评估模式返回截断内容和评估提示。生产环境请使用以下任一方式提供正式许可证：

1. 设置环境变量 `ASPOSE_BARCODE_LICENSE`，值为许可证文件的绝对路径。
2. 将许可证命名为 `Aspose.BarCode.lic`，放到程序输出目录。

程序启动时会自动加载许可证。

## 非商业许可证说明

本软件的 Code 16K 解码功能基于 Artifex Software, Inc. 开发的 MuPDF.NET，并依据 Artifex Community License 使用。完整许可证会复制到输出目录的 `Licenses/Artifex-Community-License.md`。

## 冒烟测试

仓库内包含一个九格式的生成与识别测试工具：

```powershell
dotnet run --project .\SmokeTest\SmokeTest.csproj
```

测试会分别生成九种条码并调用与桌面程序相同的混合扫描服务验证识别链路。
