# 汉信码解码器（Han Xin Code Decoder）

根据 `docs/hanxin-decompile` 中的 Aspose.BarCode 26.10.0.0 逆向资料，用 C# 还原的汉信码解码实现。

本目录没有独立项目文件，`Decoder/Hanxin/**/*.cs` 由根项目 `CodeReasearch.csproj` 自动编译；`data/*.json` 通过 `EmbeddedResource` 打入同一程序集。

## 目标图片

目标文件：`docs/ed286c84c71bda1873eaf4205caa5195.png`

扫描结果：

```text
DASCTF{380D25C2-B3F8-F0FD-6E52-2DF3B7D8A35C}
```

图片参数：版本 6，33×33 模块，纠错等级 L3，掩模 1，46 个数据码字 + 38 个纠错码字。

> 条码内实际编码的是大写 `DASCTF`，解码器按位流原样输出，没有做大小写转换。

斐泰科技公布的污损样本 `docs/cp_hanxin_2_a.png` 至 `cp_hanxin_2_f.png` 已全部可解码，内容均为：

```text
http://www.efittech.com/cp_hanxin_2.html
```

这些样本是 37×37 模块、L4 纠错，污损类型包括穿图划线、局部白块和局部黑块。为适配样本做了两项增强：

- 纯黑白图片的 Otsu 阈值可能为 0，现将二值化阈值下限钳制为 1；
- 按行/列暗像素密度选取最长连续密集区，既能忽略伸出码图外的污损细线，也能从带工具栏、说明文字的截图中定位码图区域。

带界面或说明文字的两张截图也可直接解码：

```text
docs/PixPin_2026-11-15_19-51-08.png
  -> http://www.gs1.shop/blog/25254

docs/PixPin_2026-11-15_19-51-24.png
  -> 我国自主知识产权二维条码—汉信码
```

## 在项目中使用

```csharp
using CodeReasearch.Decoder.Hanxin;

var image = HanXinImageLoader.FromFile(@"docs\ed286c84c71bda1873eaf4205caa5195.png");
var result = new HanXinDecoder(verbose: true).Decode(image);
if (result != null)
{
    Console.WriteLine(result.Text);
}
```

`HanXinImageLoader` 使用项目已有的 SkiaSharp 将 PNG/JPEG 等常见格式转换为 `GrayImage`。如果图像来自其他框架，可以直接构造 `GrayImage`，解码核心不依赖 UI 或图像库。

主程序通过 `Services/HanxinBarcodeScannerService.cs` 接入本解码器，扫描结果会与其他扫码引擎一起显示。

`Decode` 还支持调试参数：

- `forcedRotation`：强制旋转角度（0/1/2/3 表示 0°/90°/180°/270°）；
- `forceMirror`：只尝试镜像矩阵；
- `forcedSize`：强制模块边长，已知版本时可加快解码。

## 构建与自测

```powershell
dotnet build CodeReasearch.csproj
```

自测入口为 `HanXinSelfTest.Run()`，覆盖：

- GF(256)/0x163 与 GF(16)/0x13；
- RS 编码、随机错误注入与 BM/Chien/Forney 纠错；
- 84 版本 × 4 纠错等级的静态表不变式；
- 数字、文本、二进制、中文一区、ECI 等模式。

根项目已从默认编译项中排除 `docs/**/*.cs`（反编译资料），并嵌入本目录下的静态表 JSON。

## 代码结构

| 文件                     | 作用                                      |
| ---------------------- | --------------------------------------- |
| `HanXinDecoder.cs`     | 图像二值化、网格采样、版本信息、掩模、码字提取、去交织、分块 RS       |
| `GrayImage.cs`         | 与 UI/图像库无关的 8 位灰度图                      |
| `HanXinImageLoader.cs` | 基于 SkiaSharp 的图片加载与灰度转换                 |
| `FunctionMap.cs`       | 功能图形布局（定位图形、对齐图形、版本信息区、数据区）             |
| `GaloisField.cs`       | GF(256)/0x163、GF(16)/0x13               |
| `ReedSolomon.cs`       | 伴随式 + Berlekamp-Massey + Chien + Forney |
| `ModeDecoder.cs`       | 9 种数据模式、URI 模式、扩展模式 0xE1/0xE2           |
| `HanXinTables.cs`      | 84 版本静态表访问器                             |
| `HanXinTextTables.cs`  | URI 字典表                                 |
| `data/*.json`          | 从逆向资料包复制的静态表                            |
| `SelfTest.cs`          | `HanXinSelfTest` 自测入口                   |

## 移植中发现的关键点

- 功能图形表存在命名错位：反编译源码中的 `num10/_000E` 对应 JSON 的 `align_param_B`，`num11/_0003` 对应 `align_param_A`。若直接按 A→num10、B→num11 映射，版本 6 会生成错误的数据区，RS 必然失败。
- 汉信码的四角定位图形不是 QR 那种闭合回字形，而是三层嵌套的 L 形；尺寸判定使用的是该图案的 8 种旋转/镜像变体。
- 版本信息为 28 个模块（3 个数据 nibble + 4 个纠错 nibble），在 GF(16) 上按 RS(7,3) 纠错；前 8 位减 20 得到版本号，随后 2 位为纠错等级，最后 2 位为掩模号。
- 数据码字按行优先收集，再按 13 路交织的逆置换还原；每块 RS 使用 GF(256)/0x163。

## 尚未覆盖

- 任意角度/透视变形的定位检测：当前只做轴对齐图像的自动旋转与镜像；
- 扩展模式 0xE2 的完整 GS1 AI 语义解析：已能解码其中的数字/文本并标记 GS1，未实现完整 AI 校验；
- URI 扩展模式 0xE1 的字典表已载入，但仅按参考实现的子模式分发处理。

## 来源与用途

本目录是依据 `docs/hanxin-decompile` 的规格与反编译资料独立重写的 C# 实现，仅用于互操作性、格式理解与安全研究。静态表数值来源于 GB/T 27766-2011 / ISO/IEC 20830 及相关实现；商业使用请以标准原文为准并自行验证。
