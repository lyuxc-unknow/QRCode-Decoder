using System.Text.Json;

namespace CodeReasearch.Decoder.Hanxin;

public readonly record struct EcBlockGroup(int Blocks, int DataCodewords, int EccCodewords);

/// <summary>
/// 84 个版本 × 4 个纠错等级的静态表。数据来自 docs/hanxin-decompile/data/hanxin_tables.json。
/// </summary>
public static class HanXinTables
{
    public const int VersionCount = 84;
    private static readonly int[] DataL1;
    private static readonly int[] DataL2;
    private static readonly int[] DataL3;
    private static readonly int[] DataL4;
    private static readonly int[] AlignA;
    private static readonly int[] AlignB;
    private static readonly int[] AlignC;
    private static readonly int[] EcRaw;

    static HanXinTables()
    {
        using var stream = OpenResource("hanxin_tables.json");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        DataL1 = ReadIntArray(root, "data_codewords_L1");
        DataL2 = ReadIntArray(root, "data_codewords_L2");
        DataL3 = ReadIntArray(root, "data_codewords_L3");
        DataL4 = ReadIntArray(root, "data_codewords_L4");
        AlignA = ReadIntArray(root, "align_param_A");
        AlignB = ReadIntArray(root, "align_param_B");
        AlignC = ReadIntArray(root, "align_param_C");
        EcRaw = ReadIntArray(root, "ec_blocks_raw_9_per_version_level");

        if (DataL1.Length != VersionCount || DataL2.Length != VersionCount ||
            DataL3.Length != VersionCount || DataL4.Length != VersionCount ||
            AlignA.Length != VersionCount || AlignB.Length != VersionCount ||
            AlignC.Length != VersionCount || EcRaw.Length != VersionCount * 4 * 9)
        {
            throw new InvalidDataException("汉信码静态表尺寸不正确");
        }
    }

    public static int SymbolSize(int version) => 2 * version + 21;

    public static int VersionFromSize(int size)
    {
        if (size < 23 || size > 189 || size % 2 == 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        return (size - 21) / 2;
    }

    public static int DataCodewords(int version, int level) => level switch
    {
        1 => DataL1[version - 1],
        2 => DataL2[version - 1],
        3 => DataL3[version - 1],
        4 => DataL4[version - 1],
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    public static int AlignParam(int version, int table) => table switch
    {
        0 => AlignA[version - 1],
        1 => AlignB[version - 1],
        2 => AlignC[version - 1],
        _ => throw new ArgumentOutOfRangeException(nameof(table))
    };

    public static IReadOnlyList<EcBlockGroup> EcBlocks(int version, int level)
    {
        var offset = 9 * ((version - 1) * 4 + (level - 1));
        var result = new List<EcBlockGroup>(3);
        for (var g = 0; g < 3; g++)
        {
            var blocks = EcRaw[offset + g * 3];
            if (blocks == 0)
                continue;
            result.Add(new EcBlockGroup(
                blocks,
                EcRaw[offset + g * 3 + 1],
                EcRaw[offset + g * 3 + 2]));
        }
        return result;
    }

    public static int TotalCodewords(int version, int level) =>
        EcBlocks(version, level).Sum(g => g.Blocks * (g.DataCodewords + g.EccCodewords));

    private static int[] ReadIntArray(JsonElement root, string name)
    {
        return root.GetProperty(name).EnumerateArray().Select(e => e.GetInt32()).ToArray();
    }

    private static Stream OpenResource(string suffix)
    {
        var assembly = typeof(HanXinTables).Assembly;
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (name == null)
            throw new InvalidOperationException($"找不到嵌入资源: {suffix}");
        return assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"无法打开嵌入资源: {name}");
    }
}
