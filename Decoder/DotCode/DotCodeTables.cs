using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodeReasearch.Decoder.DotCode;

internal sealed class DotCodeTablesData
{
    [JsonPropertyName("codeword_patterns_9bit")]
    public string[] CodewordPatterns9Bit { get; set; } = [];

    [JsonPropertyName("mask_multipliers")]
    public int[] MaskMultipliers { get; set; } = [];
}

/// <summary>
/// 113 个 3×3 码字图形、掩模系数和 Z113 参数，数据来自
/// docs/dotcode-decompile/data/dotcode_tables.json。
/// </summary>
internal static class DotCodeTables
{
    private static readonly DotCodeTablesData Data = Load();
    private static readonly Dictionary<string, int> PatternToValue = BuildPatternMap(Data.CodewordPatterns9Bit);

    public static IReadOnlyList<string> Patterns => Data.CodewordPatterns9Bit;

    public static IReadOnlyList<int> MaskMultipliers => Data.MaskMultipliers;

    public static int ValueOf(string pattern) =>
        PatternToValue.TryGetValue(pattern, out var value) ? value : -1;

    private static DotCodeTablesData Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "CodeReasearch.Decoder.DotCode.data.dotcode_tables.json";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"缺少嵌入资源 {resourceName}");
        var data = JsonSerializer.Deserialize<DotCodeTablesData>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("DotCode 静态表为空");

        if (data.CodewordPatterns9Bit.Length != 113 ||
            data.CodewordPatterns9Bit.Distinct(StringComparer.Ordinal).Count() != 113 ||
            data.CodewordPatterns9Bit.Any(pattern => pattern.Length != 9 || pattern.Count(c => c == '1') != 5) ||
            data.MaskMultipliers.Length != 4)
        {
            throw new InvalidDataException("DotCode 静态表不符合预期");
        }

        return data;
    }

    private static Dictionary<string, int> BuildPatternMap(IReadOnlyList<string> patterns)
    {
        var map = new Dictionary<string, int>(patterns.Count, StringComparer.Ordinal);
        for (var index = 0; index < patterns.Count; index++)
            map.Add(patterns[index], index);
        return map;
    }
}
