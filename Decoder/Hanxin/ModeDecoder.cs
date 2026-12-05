using System.Text;

namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// 汉信码数据模式解码。移植自 docs/hanxin-decompile/src/30_codec/_0005_0018_000F.cs，
/// 并补上 URI 模式与扩展模式 0xE1/0xE2。
/// </summary>
public static class ModeDecoder
{
    private const char Fnc1 = '\uffff';
    private static readonly Encoding Gb18030;
    private static readonly Encoding Utf8 = new UTF8Encoding(false, false);
    private static readonly string[] UriTable0;
    private static readonly string[] UriTable1;
    private static readonly string[] UriTable2;

    static ModeDecoder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Gb18030 = GetEncoding(54936);
        var tables = HanXinTextTables.Load();
        UriTable0 = tables.Uri0;
        UriTable1 = tables.Uri1;
        UriTable2 = tables.Uri2;
    }

    public static DecodedText? Decode(IReadOnlyList<byte> bits, Action<string>? log = null)
    {
        var reader = new BitReader(bits);
        var output = new StringBuilder();
        var charset = Gb18030;
        var isGs1 = false;

        while (reader.Remaining >= 4)
        {
            var mode = reader.Peek(4);
            if (mode == 0)
            {
                reader.Read(4);
                break;
            }

            if (reader.Remaining >= 8)
            {
                var mode8 = reader.Peek(8);
                if (mode8 == 0xE1)
                {
                    reader.Read(8);
                    var extended = DecodeExtended1(reader);
                    if (extended == null)
                        return null;
                    output.Append(extended);
                    continue;
                }
                if (mode8 == 0xE2)
                {
                    reader.Read(8);
                    var extended = DecodeExtended2(reader);
                    if (extended == null)
                        return null;
                    output.Append(extended);
                    isGs1 = true;
                    continue;
                }
            }

            reader.Read(4);
            switch (mode)
            {
                case 0b0001:
                    output.Append(DecodeNumeric(reader, allowFnc1: false));
                    break;
                case 0b0010:
                    output.Append(DecodeText(reader));
                    break;
                case 0b0011:
                {
                    var data = DecodeBinary(reader);
                    if (data == null)
                        return null;
                    output.Append(charset.GetString(data));
                    break;
                }
                case 0b0100:
                    output.Append(DecodeChinese(reader, region1: true));
                    break;
                case 0b0101:
                    output.Append(DecodeChinese(reader, region1: false));
                    break;
                case 0b0110:
                    output.Append(DecodeGb18030Double(reader));
                    break;
                case 0b0111:
                    output.Append(DecodeGb18030Quad(reader));
                    break;
                case 0b1000:
                {
                    var eci = ReadEci(reader);
                    charset = EciEncoding(eci);
                    break;
                }
                case 0b1001:
                {
                    var data = DecodeUri(reader);
                    if (data == null)
                        return null;
                    output.Append(Utf8.GetString(data));
                    break;
                }
                default:
                    log?.Invoke($"未知模式: {mode:X}");
                    return null;
            }
        }

        return new DecodedText(output.ToString().Replace(Fnc1.ToString(), "\u001d"), isGs1);
    }

    private static string DecodeNumeric(BitReader reader, bool allowFnc1)
    {
        var output = new StringBuilder();
        var previous = -1;
        while (reader.Remaining >= 10)
        {
            var value = reader.Read(10);
            switch (value)
            {
                case 1023:
                    if (previous == 1000)
                        output.Append('\u001d');
                    else if (previous >= 0)
                        output.Append(previous.ToString("D3"));
                    return output.ToString();
                case 1022:
                    if (previous >= 0 && previous < 100)
                        output.Append(previous.ToString("D2"));
                    return output.ToString();
                case 1021:
                    if (previous >= 0 && previous < 10)
                        output.Append(previous.ToString("D1"));
                    return output.ToString();
                case >= 1001 and <= 1020:
                    return output.ToString();
            }

            if (value > 1000 || previous < 0)
            {
                previous = value;
                continue;
            }

            if (value == 1000 && !allowFnc1)
                return output.ToString();

            AppendNumericGroup(output, previous);
            previous = value;
        }
        if (previous >= 0)
            AppendNumericGroup(output, previous);
        return output.ToString();
    }

    private static void AppendNumericGroup(StringBuilder output, int value)
    {
        if (value == 1000)
            output.Append('\u001d');
        else
            output.Append(value.ToString("D3"));
    }

    private static string DecodeText(BitReader reader)
    {
        var output = new StringBuilder();
        var subsetA = true;
        while (reader.Remaining >= 6)
        {
            var value = reader.Read(6);
            if (value == 63)
                break;
            if (value == 62)
            {
                subsetA = !subsetA;
                continue;
            }
            output.Append(TextChar(value, subsetA));
        }
        return output.ToString();
    }

    private static byte[]? DecodeBinary(BitReader reader)
    {
        if (reader.Remaining < 13)
            return null;
        var length = reader.Read(13);
        if (reader.Remaining < length * 8)
            return null;
        var data = new byte[length];
        for (var i = 0; i < length; i++)
            data[i] = (byte)reader.Read(8);
        return data;
    }

    private static string DecodeChinese(BitReader reader, bool region1)
    {
        var output = new StringBuilder();
        while (reader.Remaining >= 12)
        {
            var value = reader.Read(12);
            if (value == 4095)
                break;
            if (value == 4094)
            {
                region1 = !region1;
                continue;
            }
            var bytes = ChineseBytes(value, region1);
            if (bytes != null)
                output.Append(Gb18030.GetString(bytes));
        }
        return output.ToString();
    }

    private static string DecodeGb18030Double(BitReader reader)
    {
        var output = new StringBuilder();
        while (reader.Remaining >= 15)
        {
            var value = reader.Read(15);
            if (value == 0x7FFF)
                break;
            var bytes = Gb18030DoubleBytes(value);
            if (bytes != null)
                output.Append(Gb18030.GetString(bytes));
        }
        return output.ToString();
    }

    private static string DecodeGb18030Quad(BitReader reader)
    {
        var output = new StringBuilder();
        while (reader.Remaining >= 21)
        {
            var value = reader.Read(21);
            if (value == 0x1FFFFF)
                break;
            var bytes = Gb18030QuadBytes(value);
            if (bytes != null)
                output.Append(Gb18030.GetString(bytes));
        }
        return output.ToString();
    }

    private static int ReadEci(BitReader reader)
    {
        if (reader.Peek(1) == 0)
            return reader.Read(8) & 0x7F;
        if (reader.Peek(2) == 0b10)
            return reader.Read(16) & 0x3FFF;
        return reader.Read(24) & 0x1FFFFF;
    }

    private static byte[]? DecodeUri(BitReader reader)
    {
        var output = new List<byte>();
        var streamCount = reader.Read(4);
        var bases = new int[4];
        var widths = new int[4];

        while (streamCount != 15)
        {
            var groupCount = 0;
            if (streamCount >= 1 && streamCount <= 4)
            {
                var unary = 0;
                var terminated = false;
                for (var i = 0; i < 5; i++)
                {
                    unary++;
                    if (reader.Read(1) == 0)
                    {
                        terminated = true;
                        break;
                    }
                }
                if (!terminated)
                    return null;
                var width = 3 * unary;
                groupCount = reader.Read(width);
                for (var i = 0; i < streamCount; i++)
                    widths[i] = reader.Read(4);
                for (var i = 0; i < streamCount; i++)
                    bases[i] = widths[i] < 8 ? reader.Read(8) : 0;
            }
            else if (streamCount == 14)
            {
                groupCount = reader.Read(4);
                streamCount = 1;
                widths[0] = 8;
                bases[0] = 0;
            }
            else
            {
                return null;
            }

            for (var group = 0; group < groupCount; group++)
            {
                for (var i = 0; i < streamCount; i++)
                {
                    var value = reader.Read(widths[i]);
                    if (widths[i] < 8)
                        value += bases[i];
                    if (value is < 0 or > 255)
                        return null;
                    output.Add((byte)value);
                }
            }

            if (reader.Remaining < 4)
                return null;
            streamCount = reader.Read(4);
        }

        return output.ToArray();
    }

    private static string? DecodeExtended1(BitReader reader)
    {
        var output = new StringBuilder();
        var submode = reader.Read(3);
        while (true)
        {
            switch (submode)
            {
                case 1:
                {
                    var restart = false;
                    while (reader.Remaining >= 6)
                    {
                        var value = reader.Read(6);
                        if (value < 62)
                        {
                            output.Append(TextChar(value, subsetA: false));
                            continue;
                        }
                        if (value == 62)
                        {
                            submode = 2;
                            restart = true;
                            break;
                        }
                        if (value == 63)
                        {
                            if (reader.Remaining < 3)
                                return null;
                            submode = reader.Read(3);
                            restart = true;
                            break;
                        }
                    }
                    if (restart)
                        break;
                    return output.ToString();
                }
                case 2:
                {
                    var restart = false;
                    while (reader.Remaining >= 6)
                    {
                        var value = reader.Read(6);
                        if (value < 62)
                        {
                            output.Append(TextChar(value, subsetA: true));
                            continue;
                        }
                        if (value == 62)
                        {
                            submode = 1;
                            restart = true;
                            break;
                        }
                        if (value == 63)
                        {
                            if (reader.Remaining < 3)
                                return null;
                            submode = reader.Read(3);
                            restart = true;
                            break;
                        }
                    }
                    if (restart)
                        break;
                    return output.ToString();
                }
                case 3:
                {
                    var restart = false;
                    while (reader.Remaining >= 7)
                    {
                        var value = reader.Read(7);
                        if (value < 125)
                        {
                            output.Append(UriTable2[value]);
                            continue;
                        }
                        if (value == 125)
                        {
                            submode = 1;
                            restart = true;
                            break;
                        }
                        if (value == 126)
                        {
                            submode = 2;
                            restart = true;
                            break;
                        }
                        if (value == 127)
                        {
                            if (reader.Remaining < 3)
                                return null;
                            submode = reader.Read(3);
                            restart = true;
                            break;
                        }
                    }
                    if (restart)
                        break;
                    return output.ToString();
                }
                case 4:
                {
                    if (reader.Remaining < 8)
                        return null;
                    var count = reader.Read(8);
                    for (var i = 0; i < count; i++)
                    {
                        if (reader.Remaining < 8)
                            return null;
                        output.Append('\u001d');
                        output.Append(reader.Read(8).ToString("D3"));
                    }
                    if (reader.Remaining < 3)
                        return null;
                    submode = reader.Read(3);
                    break;
                }
                case 7:
                    return output.ToString();
                default:
                    return null;
            }
        }
    }

    private static string? DecodeExtended2(BitReader reader)
    {
        var output = new StringBuilder();
        while (reader.Remaining >= 8)
        {
            if (reader.Peek(8) == 0xFF)
            {
                reader.Read(8);
                break;
            }
            if (reader.Peek(4) == 0b0001)
            {
                reader.Read(4);
                output.Append(DecodeNumeric(reader, allowFnc1: true));
                continue;
            }
            if (reader.Peek(4) == 0b0010)
            {
                reader.Read(4);
                output.Append(DecodeText(reader));
                continue;
            }
            return null;
        }
        return output.ToString();
    }

    private static char TextChar(int value, bool subsetA)
    {
        if (subsetA)
        {
            if (value <= 9) return (char)('0' + value);
            if (value <= 35) return (char)('A' + value - 10);
            if (value <= 61) return (char)('a' + value - 36);
        }
        else
        {
            if (value <= 27) return (char)value;
            if (value <= 43) return (char)(value + 4);
            if (value <= 50) return (char)(value + 14);
            if (value <= 56) return (char)(value + 40);
            if (value <= 61) return (char)(value + 66);
        }
        return '!';
    }

    private static byte[]? ChineseBytes(int value, bool region1)
    {
        if (region1)
        {
            if (value <= 3759)
                return new[] { (byte)(value / 94 + 0xB0), (byte)(value % 94 + 0xA1) };
            if (value <= 4041)
            {
                var x = value - 3760;
                return new[] { (byte)(x / 94 + 0xA1), (byte)(x % 94 + 0xA1) };
            }
            if (value <= 4073)
                return new[] { (byte)0xA8, (byte)(value - 4042 + 0xA1) };
        }
        else if (value <= 3007)
        {
            return new[] { (byte)(value / 94 + 0xD8), (byte)(value % 94 + 0xA1) };
        }
        return null;
    }

    private static byte[]? Gb18030DoubleBytes(int value)
    {
        var b1 = value / 190 + 0x81;
        var remainder = value % 190;
        var b2 = remainder + (remainder <= 62 ? 0x40 : 0x41);
        if (b1 > 0xFE || b2 > 0xFF)
            return null;
        return new[] { (byte)b1, (byte)b2 };
    }

    private static byte[]? Gb18030QuadBytes(int value)
    {
        if (value > 1587600)
            return null;
        var b4 = value % 10;
        value /= 10;
        var b3 = value % 126;
        value /= 126;
        var b2 = value % 10;
        value /= 10;
        var b1 = value;
        return new[] { (byte)(b1 + 0x81), (byte)(b2 + 0x30), (byte)(b3 + 0x81), (byte)(b4 + 0x30) };
    }

    private static Encoding EciEncoding(int eci) => eci switch
    {
        3 => GetEncoding(28591),
        4 => GetEncoding(28592),
        5 => GetEncoding(28593),
        6 => GetEncoding(28594),
        7 => GetEncoding(28595),
        8 => GetEncoding(28596),
        9 => GetEncoding(28597),
        10 => GetEncoding(28598),
        11 => GetEncoding(28599),
        12 => GetEncoding(28600),
        13 => GetEncoding(874),
        15 => GetEncoding(28603),
        16 => GetEncoding(28604),
        17 => GetEncoding(28605),
        18 => GetEncoding(28606),
        20 => GetEncoding(932),
        21 => GetEncoding(1250),
        22 => GetEncoding(1251),
        23 => GetEncoding(1252),
        24 => GetEncoding(1256),
        25 => GetEncoding(1201),
        26 => GetEncoding(65001),
        27 => GetEncoding(20127),
        28 => GetEncoding(950),
        29 => GetEncoding(54936),
        30 => GetEncoding(949),
        31 => GetEncoding(936),
        _ => Gb18030
    };

    private static Encoding GetEncoding(int codePage)
    {
        try
        {
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch
        {
            return new UTF8Encoding(false, false);
        }
    }

    public sealed record DecodedText(string Text, bool IsGs1);

    private sealed class BitReader
    {
        private readonly IReadOnlyList<byte> _bits;
        private int _position;

        public BitReader(IReadOnlyList<byte> bits)
        {
            _bits = bits;
        }

        public int Remaining => _bits.Count - _position;

        public int Read(int count)
        {
            if (count < 0 || _position + count > _bits.Count)
                throw new EndOfStreamException("比特流不足");
            var value = 0;
            for (var i = 0; i < count; i++)
                value = (value << 1) | (_bits[_position++] & 1);
            return value;
        }

        public int Peek(int count)
        {
            if (count < 0 || _position + count > _bits.Count)
                return -1;
            var value = 0;
            for (var i = 0; i < count; i++)
                value = (value << 1) | (_bits[_position + i] & 1);
            return value;
        }
    }
}
