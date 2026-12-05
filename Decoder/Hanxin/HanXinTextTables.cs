using System.Text.Json;

namespace CodeReasearch.Decoder.Hanxin;

public sealed record HanXinTextTables(string[] Uri0, string[] Uri1, string[] Uri2)
{
    public static HanXinTextTables Load()
    {
        using var stream = OpenResource("hanxin_text_tables.json");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        return new HanXinTextTables(
            ReadStringArray(root, "uri_dict_0_62"),
            ReadStringArray(root, "uri_dict_1_62"),
            ReadStringArray(root, "uri_dict_2_125"));
    }

    private static string[] ReadStringArray(JsonElement root, string name) =>
        root.GetProperty(name).EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToArray();

    private static Stream OpenResource(string suffix)
    {
        var assembly = typeof(HanXinTextTables).Assembly;
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (name == null)
            throw new InvalidOperationException($"找不到嵌入资源: {suffix}");
        return assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"无法打开嵌入资源: {name}");
    }
}
