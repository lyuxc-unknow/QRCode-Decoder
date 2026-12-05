namespace CodeReasearch.Decoder.DotCode;

public sealed class DotCodeTextResult
{
    public required string Text { get; init; }

    public required bool IsGs1 { get; init; }

    public bool IsReaderInitialization { get; init; }
}

/// <summary>
/// DotCode 代码集 A/B/C 与二进制模式状态机。输入是 RS 纠错并去除掩模后的
/// 数据码字（0..112），输出文本及 GS1/ReaderInit 标志。
/// </summary>
internal static class DotCodeTextDecoder
{
    private const char Fnc1Marker = '\uffff';
    private const char Fnc2Marker = '\u0102';
    private const char Fnc3Marker = '\u0101';

    private enum CodeSet
    {
        A = 1,
        B = 2,
        C = 3,
        Binary = 4
    }

    public static bool TryDecode(IReadOnlyList<byte> data, out DotCodeTextResult result)
    {
        result = null!;
        if (data.Count == 0)
            return false;

        var output = new List<char>(data.Count * 2);
        var codeSet = CodeSet.C;
        var index = 0;
        long binaryValue = 0;
        var binaryCount = 0;

        while (index < data.Count)
        {
            var value = data[index];

            if (codeSet == CodeSet.Binary)
            {
                HandleBinary(value, data, ref index, ref codeSet, output, ref binaryValue, ref binaryCount);
                index++;
                continue;
            }

            if (value < 96)
            {
                Append(output, Map(value, codeSet));
                index++;
                continue;
            }

            if (codeSet == CodeSet.C && value < 100)
            {
                Append(output, value.ToString("00"));
                index++;
                continue;
            }

            switch (value)
            {
                case 96:
                    if (codeSet == CodeSet.A)
                        Shift(data, ref index, 1, CodeSet.B, output);
                    else if (codeSet == CodeSet.B)
                        output.Add(Fnc3Marker);
                    break;
                case 97:
                    if (codeSet == CodeSet.A)
                        Shift(data, ref index, 2, CodeSet.B, output);
                    else if (codeSet == CodeSet.B)
                        output.Add(output.Count == 0 ? Fnc2Marker : '\t');
                    break;
                case 98:
                    if (codeSet == CodeSet.A)
                        Shift(data, ref index, 3, CodeSet.B, output);
                    else if (codeSet == CodeSet.B)
                        output.Add(output.Count == 0 ? Fnc2Marker : '\u001c');
                    break;
                case 99:
                    if (codeSet == CodeSet.A)
                        Shift(data, ref index, 4, CodeSet.B, output);
                    else if (codeSet == CodeSet.B)
                        output.Add(output.Count == 0 ? Fnc2Marker : '\u001d');
                    break;
                case 100:
                    if (codeSet == CodeSet.A)
                    {
                        Shift(data, ref index, 5, CodeSet.B, output);
                    }
                    else if (codeSet == CodeSet.B)
                    {
                        output.Add(output.Count == 0 ? Fnc2Marker : '\u001e');
                    }
                    else if (codeSet == CodeSet.C && index + 3 < data.Count)
                    {
                        Append(output, "17");
                        Append(output, data[index + 1].ToString("00"));
                        Append(output, data[index + 2].ToString("00"));
                        Append(output, data[index + 3].ToString("00"));
                        Append(output, "10");
                        index += 3;
                    }
                    break;
                case 101:
                    if (codeSet == CodeSet.A)
                        Shift(data, ref index, 6, CodeSet.B, output);
                    else
                        codeSet = CodeSet.A;
                    break;
                case 102:
                    if (codeSet == CodeSet.C)
                        Shift(data, ref index, 2, CodeSet.B, output);
                    else
                        codeSet = codeSet == CodeSet.A ? CodeSet.B : CodeSet.A;
                    break;
                case 103:
                    Shift(data, ref index, 2, codeSet == CodeSet.C ? CodeSet.B : CodeSet.C, output);
                    break;
                case 104:
                    Shift(data, ref index, 3, codeSet == CodeSet.C ? CodeSet.B : CodeSet.C, output);
                    break;
                case 105:
                    Shift(data, ref index, 4, codeSet == CodeSet.C ? CodeSet.B : CodeSet.C, output);
                    break;
                case 106:
                    codeSet = codeSet == CodeSet.C ? CodeSet.B : CodeSet.C;
                    break;
                case 107:
                    output.Add(Fnc1Marker);
                    break;
                case 108:
                    output.Add(Fnc3Marker);
                    break;
                case 109:
                    output.Add(Fnc2Marker);
                    break;
                case 110:
                    if (index + 1 < data.Count)
                    {
                        Append(output, Map(data[++index], CodeSet.A, 128));
                    }
                    break;
                case 111:
                    if (index + 1 < data.Count)
                    {
                        Append(output, Map(data[++index], CodeSet.B, 128));
                    }
                    break;
                case 112:
                    codeSet = CodeSet.Binary;
                    binaryValue = 0;
                    binaryCount = 0;
                    break;
            }

            index++;
        }

        if (binaryCount > 0)
            FlushBinary(output, ref binaryValue, ref binaryCount);

        var text = new string(output.ToArray());
        var isReaderInitialization = text.StartsWith(Fnc3Marker);
        if (isReaderInitialization)
            text = text[1..];

        var isGs1 = text.StartsWith(Fnc1Marker);
        if (isGs1)
            text = text[1..];

        text = text
            .Replace(Fnc1Marker.ToString(), "\u001d", StringComparison.Ordinal)
            .Replace(Fnc2Marker.ToString(), string.Empty, StringComparison.Ordinal)
            .Replace(Fnc3Marker.ToString(), string.Empty, StringComparison.Ordinal);

        if (string.IsNullOrEmpty(text) || text.Contains('\0'))
            return false;

        result = new DotCodeTextResult
        {
            Text = text,
            IsGs1 = isGs1,
            IsReaderInitialization = isReaderInitialization
        };
        return true;
    }

    private static void Shift(
        IReadOnlyList<byte> data,
        ref int index,
        int count,
        CodeSet target,
        List<char> output)
    {
        for (var offset = 0; offset < count && index + 1 < data.Count; offset++)
        {
            index++;
            var value = data[index];
            if (value == 108 && index + 1 < data.Count)
            {
                output.Add((char)data[index + 1]);
                if (index + 3 < data.Count && data[index + 1] >= 40)
                {
                    output.Add((char)data[index + 2]);
                    output.Add((char)data[index + 3]);
                    index += 2;
                }
                index++;
                continue;
            }

            Append(output, Map(value, target));
        }
    }

    private static void HandleBinary(
        byte value,
        IReadOnlyList<byte> data,
        ref int index,
        ref CodeSet codeSet,
        List<char> output,
        ref long binaryValue,
        ref int binaryCount)
    {
        if (binaryCount == 6)
            FlushBinary(output, ref binaryValue, ref binaryCount);

        if (value < 103)
        {
            binaryValue = binaryValue * 103 + value;
            binaryCount++;
            return;
        }

        FlushBinary(output, ref binaryValue, ref binaryCount);
        switch (value)
        {
            case 103:
                Shift(data, ref index, 2, CodeSet.C, output);
                break;
            case 104:
                Shift(data, ref index, 3, CodeSet.C, output);
                break;
            case 105:
                Shift(data, ref index, 4, CodeSet.C, output);
                break;
            case 106:
                Shift(data, ref index, 5, CodeSet.C, output);
                break;
            case 107:
                Shift(data, ref index, 6, CodeSet.C, output);
                break;
            case 108:
                Shift(data, ref index, 7, CodeSet.C, output);
                break;
            case 109:
                codeSet = CodeSet.A;
                break;
            case 110:
                codeSet = CodeSet.B;
                break;
            case 111:
                codeSet = CodeSet.C;
                break;
            case 112:
                codeSet = CodeSet.C;
                break;
        }
    }

    private static void FlushBinary(List<char> output, ref long value, ref int count)
    {
        if (value == 0 && count == 0)
            return;

        var characters = new List<char>();
        while (value != 0)
        {
            characters.Add((char)(value % 259));
            value /= 259;
        }
        characters.Reverse();
        output.AddRange(characters);
        count = 0;
    }

    private static string Map(int value, CodeSet codeSet, int offset = 0)
    {
        switch (value)
        {
            case 107:
                return Fnc1Marker.ToString();
            case 108:
                return Fnc3Marker.ToString();
            case 109:
                return Fnc2Marker.ToString();
        }

        if (codeSet == CodeSet.A)
        {
            return value <= 63
                ? ((char)(value + 32 + offset)).ToString()
                : ((char)(value - 64 + offset)).ToString();
        }

        if (codeSet == CodeSet.B)
        {
            if (value <= 95)
                return ((char)(value + 32 + offset)).ToString();

            return value switch
            {
                97 => "\t",
                98 => "\u001c",
                99 => "\u001d",
                100 => "\u001e",
                _ => string.Empty
            };
        }

        return value < 10 ? $"0{value}" : value.ToString();
    }

    private static void Append(List<char> output, string text)
    {
        foreach (var character in text)
            output.Add(character);
    }
}
