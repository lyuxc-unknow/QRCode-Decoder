namespace CodeReasearch.Decoder.Hanxin;

public static class HanXinSelfTest
{
    public static int Run()
    {
        try
        {
            TestGf256();
            TestRs(GaloisField.Gf256, 200, 4, 30);
            TestRs(GaloisField.Gf16, 200, 4, 7);
            TestTables();
            TestFunctionMaps();
            TestModes();
            Console.WriteLine("全部自测通过。");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("自测失败: " + ex);
            return 1;
        }
    }

    private static void TestGf256()
    {
        static int Naive(int a, int b)
        {
            var result = 0;
            while (b != 0)
            {
                if ((b & 1) != 0)
                    result ^= a;
                b >>= 1;
                a <<= 1;
                if ((a & 0x100) != 0)
                    a ^= 0x163;
            }
            return result;
        }

        for (var a = 0; a < 256; a++)
        {
            for (var b = 0; b < 256; b++)
            {
                if (GaloisField.Gf256.Mul(a, b) != Naive(a, b))
                    throw new InvalidOperationException($"GF256 乘法不一致: {a} * {b}");
            }
        }
        Console.WriteLine("[ok] GF(256)/0x163 乘法");
    }

    private static void TestRs(GaloisField gf, int trials, int ecLength, int dataLength)
    {
        var random = new Random(7);
        for (var trial = 0; trial < trials; trial++)
        {
            var data = Enumerable.Range(0, dataLength).Select(_ => random.Next(gf.Size)).ToArray();
            var encoded = ReedSolomon.Encode(data, ecLength, gf);
            if (ReedSolomon.Syndromes(encoded, ecLength, gf).Any(v => v != 0))
                throw new InvalidOperationException("RS 编码后伴随式非零");

            var received = encoded.ToArray();
            var errors = random.Next(ecLength / 2 + 1);
            var positions = Enumerable.Range(0, received.Length).OrderBy(_ => random.Next()).Take(errors).ToArray();
            foreach (var position in positions)
                received[position] ^= random.Next(1, gf.Size);

            var corrected = ReedSolomon.Decode(received, ecLength, gf);
            if (!corrected.SequenceEqual(encoded))
                throw new InvalidOperationException("RS 纠错结果不一致");
        }
        Console.WriteLine($"[ok] RS GF({gf.Size}) {trials} 轮");
    }

    private static void TestTables()
    {
        if (HanXinTables.SymbolSize(1) != 23 || HanXinTables.SymbolSize(84) != 189)
            throw new InvalidOperationException("版本尺寸表错误");
        for (var version = 1; version <= 84; version++)
        {
            var totals = Enumerable.Range(1, 4).Select(level => HanXinTables.TotalCodewords(version, level)).ToArray();
            if (totals.Distinct().Count() != 1)
                throw new InvalidOperationException($"版本 {version} 的总码字数不一致");
            for (var level = 1; level <= 4; level++)
            {
                var data = HanXinTables.EcBlocks(version, level).Sum(g => g.Blocks * g.DataCodewords);
                if (data != HanXinTables.DataCodewords(version, level))
                    throw new InvalidOperationException($"版本 {version} L{level} 数据码字数不一致");
            }
        }
        Console.WriteLine("[ok] 84 版本 × 4 等级静态表");
    }

    private static void TestModes()
    {
        TestMode("0001" + Enc(123, 10) + Enc(456, 10) + Enc(1023, 10) + "0000", "123456");
        TestMode("0010" + Enc(10, 6) + Enc(11, 6) + Enc(63, 6) + "0000", "AB");
        TestMode("0011" + Enc(5, 13) + Bytes("Hello") + "0000", "Hello");
        var chinese = System.Text.Encoding.GetEncoding(54936).GetBytes("中");
        var chineseValue = (chinese[0] - 0xB0) * 94 + (chinese[1] - 0xA1);
        TestMode("0100" + Enc(chineseValue, 12) + Enc(4095, 12) + "0000", "中");

        var gb2 = System.Text.Encoding.GetEncoding(54936).GetBytes("中");
        var gb2Value = (gb2[0] - 0x81) * 190 + (gb2[1] - 0x40 <= 62 ? gb2[1] - 0x40 : gb2[1] - 0x41);
        TestMode("0110" + Enc(gb2Value, 15) + Enc(0x7FFF, 15) + "0000", "中");

        var gb4 = System.Text.Encoding.GetEncoding(54936).GetBytes("\U00020000");
        var gb4Value = (((gb4[0] - 0x81) * 10 + (gb4[1] - 0x30)) * 126 + (gb4[2] - 0x81)) * 10 + (gb4[3] - 0x30);
        TestMode("0111" + Enc(gb4Value, 21) + Enc(0x1FFFFF, 21) + "0000", "\U00020000");

        TestMode("1000" + Enc(26, 8) + "0011" + Enc(2, 13) + Bytes("é") + "0000", "é");
        Console.WriteLine("[ok] 数据模式");
    }

    private static void TestFunctionMaps()
    {
        for (var version = 1; version <= 84; version++)
        {
            var map = FunctionMap.Build(version);
            var dataModules = 0;
            foreach (var type in map)
            {
                if (type == FunctionMap.Data)
                    dataModules++;
            }
            var codewordBits = HanXinTables.TotalCodewords(version, 1) * 8;
            var remainder = dataModules - codewordBits;
            if (remainder < 0 || remainder > 15)
                throw new InvalidOperationException($"版本 {version} 数据模块数异常: {dataModules}, 码字位 {codewordBits}, 余 {remainder}");
        }
        Console.WriteLine("[ok] 84 个版本的功能图形布局与数据模块数");
    }

    private static void TestMode(string bits, string expected)
    {
        var data = bits.Select(c => (byte)(c - '0')).ToList();
        var result = ModeDecoder.Decode(data);
        if (result == null || result.Text != expected)
            throw new InvalidOperationException($"模式解码不一致: 期望 {expected}, 实际 {result?.Text}");
    }

    private static string Enc(int value, int width) =>
        new(Enumerable.Range(0, width).Select(i => ((value >> (width - 1 - i)) & 1) == 0 ? '0' : '1').ToArray());

    private static string Bytes(string value) =>
        string.Concat(System.Text.Encoding.UTF8.GetBytes(value).Select(b => Enc(b, 8)));
}
