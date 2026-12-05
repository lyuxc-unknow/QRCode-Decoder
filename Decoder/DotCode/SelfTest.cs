using System.Text;

namespace CodeReasearch.Decoder.DotCode;

public static class DotCodeSelfTest
{
    public static int Run(string? docsDirectory = null)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            TestField();
            TestTables();
            TestReedSolomon();
            TestInterleaving();
            TestTextStateMachine();
            TestSampleImages(docsDirectory);
            Console.WriteLine("DotCode 全部自测通过。");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("DotCode 自测失败: " + exception);
            return 1;
        }
    }

    private static void TestField()
    {
        var field = PrimeField.Z113;
        for (var left = 0; left < field.Size; left++)
        {
            for (var right = 0; right < field.Size; right++)
            {
                if (field.Multiply(left, right) != left * right % field.Size)
                    throw new InvalidOperationException($"Z113 乘法不一致: {left} × {right}");
            }
        }
        Console.WriteLine("[ok] Z113(113, 3) 域表与乘法");
    }

    private static void TestTables()
    {
        if (DotCodeTables.Patterns.Count != 113)
            throw new InvalidOperationException("码字图形数量不是 113");
        if (DotCodeTables.Patterns.Distinct(StringComparer.Ordinal).Count() != 113)
            throw new InvalidOperationException("码字图形重复");
        foreach (var pattern in DotCodeTables.Patterns)
        {
            if (pattern.Length != 9 || pattern.Count(character => character == '1') != 5)
                throw new InvalidOperationException("码字图形不是 9 位、5 暗点");
            if (DotCodeTables.ValueOf(pattern) < 0)
                throw new InvalidOperationException("码字图形反查失败");
        }
        Console.WriteLine("[ok] 113 个 3×3 码字图形");
    }

    private static void TestReedSolomon()
    {
        var random = new Random(17);
        for (var trial = 0; trial < 300; trial++)
        {
            var dataLength = random.Next(2, 40);
            var ecLength = random.Next(4, 21);
            var data = Enumerable.Range(0, dataLength)
                .Select(_ => random.Next(PrimeField.Z113.Size))
                .ToArray();
            var encoded = ReedSolomon.Encode(data, ecLength);

            var received = encoded.ToArray();
            var erasureCount = random.Next(0, ecLength + 1);
            var errorCount = random.Next(0, (ecLength - erasureCount) / 2 + 1);
            var positions = Enumerable.Range(0, encoded.Length)
                .OrderBy(_ => random.Next())
                .Take(errorCount + erasureCount)
                .ToArray();
            var erasures = positions.Skip(errorCount).ToArray();

            for (var index = 0; index < errorCount; index++)
            {
                var position = positions[index];
                received[position] = (received[position] + random.Next(1, 113)) % 113;
            }
            foreach (var position in erasures)
                received[position] = random.Next(113);

            if (!ReedSolomon.TryDecode(received, dataLength, erasures, out var corrected, out _) ||
                !corrected.SequenceEqual(encoded))
            {
                throw new InvalidOperationException(
                    $"Z113 RS 纠错失败: trial={trial}, data={dataLength}, ec={ecLength}, " +
                    $"errors={errorCount}, erasures={erasureCount}, " +
                    $"dataValues=[{string.Join(",", data)}], " +
                    $"received=[{string.Join(",", received)}], " +
                    $"erasures=[{string.Join(",", erasures)}]");
            }
        }
        Console.WriteLine("[ok] Z113 RS 随机错误/擦除纠错 300 轮");
    }

    private static void TestInterleaving()
    {
        var random = new Random(23);
        var data = Enumerable.Range(0, 150).Select(_ => random.Next(113)).ToArray();
        const int ecLength = 30;
        var encoded = EncodeInterleaved(data, ecLength);
        var received = encoded.ToArray();

        var errorPositions = new[] { 0, 2, 4, 1, 3, 5 };
        foreach (var position in errorPositions)
        {
            received[position] = (received[position] + random.Next(1, 113)) % 113;
        }

        if (!ReedSolomon.TryDecodeInterleaved(
                received,
                data.Length,
                [],
                out var corrected,
                out var correctedErrors) ||
            !corrected.SequenceEqual(encoded) ||
            correctedErrors != errorPositions.Length)
        {
            throw new InvalidOperationException("DotCode 交织 RS 纠错失败");
        }
        Console.WriteLine("[ok] DotCode 112 码字交织 RS");
    }

    private static void TestTextStateMachine()
    {
        var gs1 = new byte[] { 107, 12, 31, 23 };
        if (!DotCodeTextDecoder.TryDecode(gs1, out var gs1Result) ||
            gs1Result.Text != "123123" ||
            !gs1Result.IsGs1)
        {
            throw new InvalidOperationException("GS1/C 代码集文本解析失败");
        }

        var url = new byte[]
        {
            106, 72, 84, 84, 80, 83, 26, 15, 15, 84, 79, 79, 76, 83, 14,
            18, 87, 69, 73, 77, 65, 14, 67, 79, 77, 15, 106
        };
        if (!DotCodeTextDecoder.TryDecode(url, out var urlResult) ||
            urlResult.Text != "https://tools.2weima.com/" ||
            urlResult.IsGs1)
        {
            throw new InvalidOperationException("B 代码集文本解析失败");
        }
        Console.WriteLine("[ok] DotCode 代码集 A/B/C 文本状态机");
    }

    private static void TestSampleImages(string? docsDirectory)
    {
        var directory = ResolveDocsDirectory(docsDirectory);
        if (directory is null)
        {
            Console.WriteLine("[skip] 未找到 docs 目录，跳过样例图片");
            return;
        }

        var samples = new[]
        {
            (File: "dotcode1.png", Text: "123123", Rows: 11, Columns: 16, Gs1: true),
            (File: "dotcode2.png", Text: "https://tools.2weima.com/", Rows: 23, Columns: 34, Gs1: false)
        };

        foreach (var sample in samples)
        {
            var path = Path.Combine(directory, sample.File);
            if (!File.Exists(path))
                throw new FileNotFoundException("缺少 DotCode 样例图片", path);

            var image = DotCodeImageLoader.FromFile(path);
            var result = new DotCodeDecoder().Decode(image)
                ?? throw new InvalidOperationException($"{sample.File} 解码失败");

            if (result.Text != sample.Text ||
                result.Rows != sample.Rows ||
                result.Columns != sample.Columns ||
                result.IsGs1 != sample.Gs1)
            {
                throw new InvalidOperationException(
                    $"{sample.File} 结果不一致: {result.Rows}×{result.Columns}, " +
                    $"GS1={result.IsGs1}, [{result.Text}]");
            }

            Console.WriteLine($"[ok] {sample.File}: {result.Rows}×{result.Columns}, mask={result.Mask}, [{result.Text}]");
        }
    }

    private static string? ResolveDocsDirectory(string? supplied)
    {
        if (!string.IsNullOrWhiteSpace(supplied) && Directory.Exists(supplied))
            return supplied;

        var directory = new DirectoryInfo(Environment.CurrentDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "docs");
            if (File.Exists(Path.Combine(candidate, "dotcode1.png")))
                return candidate;
            directory = directory.Parent;
        }

        return null;
    }

    private static int[] EncodeInterleaved(IReadOnlyList<int> data, int ecLength)
    {
        var totalLength = data.Count + ecLength;
        var blocks = (totalLength + 111) / 112;
        var result = new int[totalLength];

        for (var start = 0; start < blocks; start++)
        {
            var blockDataLength = (data.Count - start + blocks - 1) / blocks;
            var blockLength = (totalLength - start + blocks - 1) / blocks;
            var blockEcLength = blockLength - blockDataLength;

            var blockData = new int[blockDataLength];
            for (var index = 0; index < blockDataLength; index++)
                blockData[index] = data[start + index * blocks];

            var encoded = ReedSolomon.Encode(blockData, blockEcLength);
            for (var index = 0; index < blockLength; index++)
                result[start + index * blocks] = encoded[index];
        }

        return result;
    }
}
