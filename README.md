# CodeReasearch 多格式条码扫描器

基于 Avalonia 12、ZXing-C++、MuPDF.NET 和内置 Han Xin / DotCode 解码器的本地图像扫码工具，支持：

- QR Code
- Code 128
- Data Matrix
- PDF417
- Aztec Code
- Han Xin Code（内置解码器，支持污损图与截图定位）
- DotCode（内置解码器，支持 GS1、旋转/镜像与随机错误/擦除纠错）
- MaxiCode
- Code 16K

## 运行

```powershell
dotnet run
```

选择 PNG、JPEG、BMP、GIF 或 TIFF 图片后，程序会在后台线程中按选择顺序批量扫描，并在右侧按图片分组依次显示全部识别结果。也可以点击“粘贴截图”，或直接按 `Ctrl+V` 识别剪贴板中的截图。

## 解码器

常用格式由 Apache-2.0 许可证的 ZXing-C++ 识别。Code 16K 由 MuPDF.NET 识别，可依据 Artifex Community License 永久用于个人、教育及其他非商业项目。

Han Xin 与 DotCode 均由本项目内置解码器识别，不需要 Aspose.BarCode 或其他商业许可证。DotCode 的实现说明、样例和自测入口见 `Decoder/DotCode/README.md`。

## 非商业许可证说明

本软件的 Code 16K 解码功能基于 Artifex Software, Inc. 开发的 MuPDF.NET，并依据 Artifex Community License 使用。完整许可证会复制到输出目录的 `Licenses/Artifex-Community-License.md`。

