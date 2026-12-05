# DotCode 解码器

根据 `docs/dotcode-decompile` 中的规格、反编译原文和静态表，用 C# 独立实现的 DotCode 解码器。当前已接入主程序，替代原先的 Aspose.BarCode DotCode 识别路径。

## 已验证样例

| 图片 | 尺寸（行×列） | 掩模 | 结果 |
|---|---:|---:|---|
| `docs/dotcode1.png` | 11×16 | 2 | `123123`（GS1，前置 FNC1） |
| `docs/dotcode2.png` | 23×34 | 0 | `https://tools.2weima.com/` |

两张图片同时覆盖代码集 C 的数字压缩和代码集 B 的 URL 文本；`dotcode1.png` 还覆盖 FNC1/GS1 处理。

## 使用

```csharp
using CodeReasearch.Decoder.DotCode;

var image = DotCodeImageLoader.FromFile(@"docs\dotcode2.png");
var result = new DotCodeDecoder().Decode(image);
if (result != null)
{
    Console.WriteLine($"{result.Rows}×{result.Columns}, {result.Text}, GS1={result.IsGs1}");
}
```

主程序通过 `Services/DotCodeBarcodeScannerService.cs` 接入本解码器。

## 解码流程

1. SkiaSharp 加载图片并合成透明背景；Otsu 二值化。
2. 连通域查找圆形暗点，按尺寸中位数过滤边框、文字和噪点。
3. 对暗点中心做 X/Y 轴聚类，估计点阵列距/行距、行列数并拟合网格。
4. 依次尝试 8 种旋转/镜像方向，按 zint 的棋盘格折叠规则还原位流。
5. 前 2 bit 为掩模号；每 9 bit 查 113 个 3×3 图形表，未知图形作为擦除。
6. 将掩模号作为第 0 个码字，按 112 码字上限做列交织，在 Z113 素域上执行 RS 纠错。
7. 去除掩模，按代码集 A/B/C/二进制状态机解析 FNC1、GS1、ReaderInit 等控制码。

## 代码结构

| 文件 | 作用 |
|---|---|
| `DotCodeDecoder.cs` | 点检测、网格拟合、折叠位流、掩模、交织 RS、方向尝试 |
| `DotCodeTables.cs` | 113 个码字图形与掩模系数 |
| `PrimeField.cs` | Z113（生成元 3）素域 |
| `ReedSolomon.cs` | 伴随式 + Berlekamp-Massey + Chien + 线性方程求解，支持错误与擦除 |
| `TextDecoder.cs` | 代码集 A/B/C、二进制模式、FNC1/GS1 |
| `DotCodeImageLoader.cs` | SkiaSharp 图片加载与灰度转换 |
| `GrayImage.cs` | 与 UI/图像库无关的灰度图 |
| `SelfTest.cs` | 域、RS、交织、文本状态机和两张样例图自测 |
| `data/dotcode_tables.json` | 从逆向资料包复制的静态表，作为嵌入资源编译 |

## 自测

`DotCodeSelfTest.Run()` 覆盖：

- Z113 全量乘法与域表；
- 113 个码字图形（9 bit、恰 5 个暗点、唯一）；
- 300 轮随机错误/擦除 RS 纠错；
- 超过 112 码字的交织 RS；
- GS1 数字与代码集 B URL；
- `docs/dotcode1.png`、`docs/dotcode2.png` 的端到端解码。

在项目根目录运行：

```powershell
dotnet run -- --dotcode-selftest docs
```

## 已知限制

- 点检测当前针对轴对齐或 90° 整数倍旋转/镜像的清晰点阵图片；任意角度旋转、透视和严重污损尚未覆盖。
- 支持单个 DotCode 符号；截图中有多个符号时尚未做空间分组。
- 结构化追加的最终拼接语义仅保留基础文本处理，未实现完整的跨符号合并。

## 来源与用途

实现依据 `docs/dotcode-decompile`（Aspose.BarCode 26.10.0.0 反编译资料）以及 AIM ISS DotCode / ISO/IEC 23634:2022 的公开结构说明，仅用于互操作性、格式理解与安全研究。商业使用请以标准原文为准并自行验证。
