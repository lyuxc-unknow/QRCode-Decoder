namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// 功能图形布局。机械移植自 docs/hanxin-decompile/src/30_codec/_0006_0019_001B_0016.cs。
/// 10/11 = 定位/对齐图形，20 = 版本信息，30 = 数据区。
/// </summary>
public static class FunctionMap
{
    public const byte AlignmentLight = 10;
    public const byte AlignmentDark = 11;
    public const byte VersionInfo = 20;
    public const byte Data = 30;

    public static byte[,] Build(int version)
    {
        var size = HanXinTables.SymbolSize(version);
        var map = new byte[size, size];
        var last = size - 1;

        for (var i = 0; i < 7; i++)
        {
            Set(map, 0, i, AlignmentDark);
            Set(map, i, 0, AlignmentDark);
            Set(map, last, i, AlignmentDark);
            Set(map, last - i, 0, AlignmentDark);
            Set(map, 6, last - i, AlignmentDark);
            Set(map, i, last - 6, AlignmentDark);
            Set(map, last, last - i, AlignmentDark);
            Set(map, last - i, last, AlignmentDark);
        }

        for (var i = 1; i < 7; i++)
        {
            Set(map, 1, i, AlignmentLight);
            Set(map, i, 1, AlignmentLight);
            Set(map, last - 1, i, AlignmentLight);
            Set(map, last - i, 1, AlignmentLight);
            Set(map, 5, last - i + 1, AlignmentLight);
            Set(map, i - 1, last - 5, AlignmentLight);
            Set(map, last - 1, last - i, AlignmentLight);
            Set(map, last - i, last - 1, AlignmentLight);
        }

        for (var i = 2; i < 7; i++)
        {
            Set(map, 2, i, AlignmentDark);
            Set(map, i, 2, AlignmentDark);
            Set(map, last - 2, i, AlignmentDark);
            Set(map, last - i, 2, AlignmentDark);
            Set(map, 4, last - i + 2, AlignmentDark);
            Set(map, i - 2, last - 4, AlignmentDark);
            Set(map, last - 2, last - i, AlignmentDark);
            Set(map, last - i, last - 2, AlignmentDark);
        }

        for (var i = 3; i < 7; i++)
        {
            Set(map, 3, i, AlignmentLight);
            Set(map, i, 3, AlignmentLight);
            Set(map, last - 3, i, AlignmentLight);
            Set(map, last - i, 3, AlignmentLight);
            Set(map, 3, last - i + 3, AlignmentLight);
            Set(map, i - 3, last - 3, AlignmentLight);
            Set(map, last - 3, last - i, AlignmentLight);
            Set(map, last - i, last - 3, AlignmentLight);
        }

        for (var y = 4; y < 7; y++)
        {
            for (var x = 4; x < 7; x++)
            {
                Set(map, x, y, AlignmentDark);
                Set(map, last - x, y, AlignmentDark);
                Set(map, x - 4, last - y + 4, AlignmentDark);
                Set(map, last - x, last - y, AlignmentDark);
            }
        }

        for (var i = 0; i < 8; i++)
        {
            Set(map, 7, i, AlignmentLight);
            Set(map, i, 7, AlignmentLight);
            Set(map, last - 7, i, AlignmentLight);
            Set(map, last - i, 7, AlignmentLight);
            Set(map, 7, last - i, AlignmentLight);
            Set(map, i, last - 7, AlignmentLight);
            Set(map, last - 7, last - i, AlignmentLight);
            Set(map, last - i, last - 7, AlignmentLight);
        }

        for (var i = 0; i < 9; i++)
        {
            Set(map, 8, i, VersionInfo);
            Set(map, i, 8, VersionInfo);
            Set(map, last - 8, i, VersionInfo);
            Set(map, last - i, 8, VersionInfo);
            Set(map, 8, last - i, VersionInfo);
            Set(map, i, last - 8, VersionInfo);
            Set(map, last - 8, last - i, VersionInfo);
            Set(map, last - i, last - 8, VersionInfo);
        }

        // 注意映射：反编译源码中的 num10 = _000E = JSON align_param_B，
        // num11 = _0003 = JSON align_param_A，num12 = _000F = align_param_C。
        var alignA = HanXinTables.AlignParam(version, 1);
        var alignB = HanXinTables.AlignParam(version, 0);
        var alignC = HanXinTables.AlignParam(version, 2);
        if (alignC > 0)
        {
            if (alignB == 0)
            {
                var x = 0;
                var y = 9;
                MarkVertical(map, AlignmentDark, ref x, ref y, size - alignA - 8);
                MarkHorizontal(map, AlignmentDark, ref x, ref y, alignA);
                MarkVertical(map, AlignmentDark, ref x, ref y, alignA);
                MarkHorizontal(map, AlignmentDark, ref x, ref y, size - alignA - 8);
                x = 0;
                y = size - (alignA - 1);
                MarkHorizontal(map, AlignmentLight, ref x, ref y, alignA - 1);
                MarkVertical(map, AlignmentLight, ref x, ref y, alignA - 1);
                MarkAlignPattern(map, 0, alignA);
                MarkAlignPattern(map, 1, alignA);
            }
            else if (alignC % 2 == 0)
            {
                var x1 = 9;
                var y1 = 0;
                var x2 = 9;
                var y2 = 1;
                MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignA - 9);
                MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignA - 10);
                for (var i = 0; i < alignC; i++)
                {
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                }
                MarkVertical(map, AlignmentLight, ref x2, ref y2, alignA - 10);
                MarkVertical(map, AlignmentDark, ref x1, ref y1, alignA - 9);
                for (var i = 0; i < alignC / 2; i++)
                {
                    x1 = 0;
                    y1 = (2 * i + 1) * alignB + 2;
                    x2 = 0;
                    y2 = (2 * i + 2) * alignB + 1;
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignA);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                    for (var j = 0; j < alignC - 2 * (i + 1); j++)
                    {
                        MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                        MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    }
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignA);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                }
                for (var i = 0; i < alignC / 2 - 1; i++)
                {
                    x1 = alignA + (2 * i + 1) * alignB + 1;
                    y1 = 0;
                    x2 = alignA + (2 * i + 1) * alignB + 1;
                    y2 = 1;
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB - 2);
                    for (var j = 0; j < alignC - 2 * (i + 1); j++)
                    {
                        MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                        MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    }
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB - 2);
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                }
                for (var i = 0; i < alignC / 2; i++)
                {
                    MarkAlignPattern(map, 0, alignA + (2 * i + 1) * alignB);
                    MarkAlignPattern(map, 1, alignA + (2 * i + 1) * alignB);
                    MarkAlignPattern(map, 2, alignA + (2 * i + 1) * alignB);
                    MarkAlignPattern(map, 3, alignA + (2 * i + 1) * alignB);
                }
            }
            else
            {
                var x1 = 0;
                var y1 = 9;
                var x2 = 0;
                var y2 = alignB + 1;
                MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 8);
                MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignA);
                MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                for (var i = 0; i < alignC - 1; i++)
                {
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                }
                MarkVertical(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                MarkVertical(map, AlignmentDark, ref x1, ref y1, alignA);
                MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB - 8);
                for (var i = 0; i < alignC / 2; i++)
                {
                    x1 = 0;
                    y1 = 2 * (i + 1) * alignB + 2;
                    x2 = 0;
                    y2 = (2 * i + 3) * alignB + 1;
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignA);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                    for (var j = 0; j < alignC - 2 * (i + 1) - 1; j++)
                    {
                        MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                        MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    }
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignA - 1);
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignA);
                    MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                }
                for (var i = 0; i < alignC / 2; i++)
                {
                    x1 = alignA + 2 * i * alignB + 1;
                    y1 = 0;
                    x2 = alignA + 2 * i * alignB + 1;
                    y2 = 1;
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                    MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB - 2);
                    for (var j = 0; j < alignC - 2 * (i + 1) + 1; j++)
                    {
                        MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkHorizontal(map, AlignmentDark, ref x1, ref y1, alignB + 1);
                        MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                        MarkHorizontal(map, AlignmentLight, ref x2, ref y2, alignB + 1);
                    }
                    MarkVertical(map, AlignmentLight, ref x2, ref y2, alignB - 2);
                    MarkVertical(map, AlignmentDark, ref x1, ref y1, alignB - 1);
                }
                for (var i = 0; i < alignC / 2 + 1; i++)
                {
                    MarkAlignPattern(map, 0, alignA + 2 * i * alignB);
                    MarkAlignPattern(map, 1, alignA + 2 * i * alignB);
                }
                for (var i = 0; i < alignC / 2; i++)
                {
                    MarkAlignPattern(map, 2, alignA + (2 * i + 1) * alignB);
                    MarkAlignPattern(map, 3, alignA + (2 * i + 1) * alignB);
                }
            }
        }

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                if (map[x, y] == 0)
                    map[x, y] = Data;
            }
        }

        return map;
    }

    private static void Set(byte[,] map, int x, int y, byte type)
    {
        if ((uint)x < (uint)map.GetLength(0) && (uint)y < (uint)map.GetLength(1))
            map[x, y] = type;
    }

    private static void MarkHorizontal(byte[,] map, byte type, ref int x, ref int y, int count)
    {
        if (count <= 0)
            return;
        for (var i = 0; i < count; i++)
        {
            Set(map, x, y, type);
            x++;
        }
        x--;
    }

    private static void MarkVertical(byte[,] map, byte type, ref int x, ref int y, int count)
    {
        if (count <= 0)
            return;
        for (var i = 0; i < count; i++)
        {
            Set(map, x, y, type);
            y++;
        }
        y--;
    }

    private static void MarkAlignPattern(byte[,] map, int corner, int position)
    {
        var size = map.GetLength(0);
        switch (corner)
        {
            case 0:
                Set(map, position - 2, 0, AlignmentLight);
                Set(map, position - 1, 0, AlignmentDark);
                Set(map, position, 0, AlignmentLight);
                Set(map, position - 2, 1, AlignmentLight);
                Set(map, position - 1, 1, AlignmentLight);
                Set(map, position, 1, AlignmentLight);
                break;
            case 1:
                Set(map, size - 1, size - position - 1, AlignmentLight);
                Set(map, size - 1, size - position, AlignmentDark);
                Set(map, size - 1, size - position + 1, AlignmentLight);
                Set(map, size - 2, size - position - 1, AlignmentLight);
                Set(map, size - 2, size - position, AlignmentLight);
                Set(map, size - 2, size - position + 1, AlignmentLight);
                break;
            case 2:
                Set(map, position - 2, size - 1, AlignmentLight);
                Set(map, position - 1, size - 1, AlignmentDark);
                Set(map, position, size - 1, AlignmentLight);
                Set(map, position - 2, size - 2, AlignmentLight);
                Set(map, position - 1, size - 2, AlignmentLight);
                Set(map, position, size - 2, AlignmentLight);
                break;
            case 3:
                Set(map, 0, size - position - 1, AlignmentLight);
                Set(map, 0, size - position, AlignmentDark);
                Set(map, 0, size - position + 1, AlignmentLight);
                Set(map, 1, size - position - 1, AlignmentLight);
                Set(map, 1, size - position, AlignmentLight);
                Set(map, 1, size - position + 1, AlignmentLight);
                break;
        }
    }
}
