namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// 汉信码完整解码器：图像 -> 模块矩阵 -> 版本信息/掩模 -> 码字 -> 去交织 -> RS -> 文本。
/// 布局、交织、RS 与模式解码均移植自 docs/hanxin-decompile 中的反编译说明。
/// </summary>
public sealed class HanXinDecoder
{
    private static readonly int[,] FinderPattern =
    {
        { 1, 1, 1, 1, 1, 1, 1 },
        { 1, 0, 0, 0, 0, 0, 0 },
        { 1, 0, 1, 1, 1, 1, 1 },
        { 1, 0, 1, 0, 0, 0, 0 },
        { 1, 0, 1, 0, 1, 1, 1 },
        { 1, 0, 1, 0, 1, 1, 1 },
        { 1, 0, 1, 0, 1, 1, 1 }
    };

    private readonly bool _verbose;

    public HanXinDecoder(bool verbose = false)
    {
        _verbose = verbose;
    }

    public DecodeResult? Decode(GrayImage gray, int forcedRotation = -1, bool forceMirror = false, int forcedSize = -1)
    {
        var threshold = OtsuThreshold(gray);
        var bbox = FindDarkBounds(gray, threshold);
        if (bbox == null)
        {
            Log("找不到码图区域");
            return null;
        }

        Log($"黑像素范围: x={bbox.Value.Left}..{bbox.Value.Right}, y={bbox.Value.Top}..{bbox.Value.Bottom}");
        var candidates = new List<GridCandidate>();
        for (var size = 23; size <= 189; size += 2)
        {
            if (forcedSize > 0 && size != forcedSize)
                continue;
            var pitchX = (bbox.Value.Right - bbox.Value.Left + 1.0) / size;
            var pitchY = (bbox.Value.Bottom - bbox.Value.Top + 1.0) / size;
            if (pitchX < 2 || pitchY < 2)
                continue;
            if (Math.Abs(pitchX - pitchY) / Math.Max(pitchX, pitchY) > 0.08)
                continue;

            var matrix = SampleGrid(gray, threshold, bbox.Value, size, pitchX, pitchY);
            var finderScore = FinderScore(matrix);
            var info = ReadVersionInfo(matrix, log: false);
            var versionMatch = info != null && info.Version == (size - 21) / 2;
            candidates.Add(new GridCandidate(size, matrix, finderScore, versionMatch));
        }

        candidates.Sort((a, b) =>
        {
            var byVersion = b.VersionMatch.CompareTo(a.VersionMatch);
            return byVersion != 0 ? byVersion : a.FinderScore.CompareTo(b.FinderScore);
        });
        foreach (var candidate in candidates.Take(24))
        {
            Log($"尝试尺寸 {candidate.Size} (定位图形失配 {candidate.FinderScore}, 版本匹配 {candidate.VersionMatch})");
            var variants = BuildVariants(candidate.Matrix, forcedRotation, forceMirror);
            foreach (var (name, matrix) in variants)
            {
                var result = TryDecodeMatrix(matrix, name);
                if (result != null)
                    return result;
            }
        }

        return null;
    }

    public void Dump(GrayImage gray, int forcedSize = -1)
    {
        var threshold = OtsuThreshold(gray);
        var bbox = FindDarkBounds(gray, threshold);
        if (bbox == null)
            return;
        var candidates = new List<GridCandidate>();
        for (var size = 23; size <= 189; size += 2)
        {
            if (forcedSize > 0 && size != forcedSize)
                continue;
            var pitchX = (bbox.Value.Right - bbox.Value.Left + 1.0) / size;
            var pitchY = (bbox.Value.Bottom - bbox.Value.Top + 1.0) / size;
            if (pitchX < 2 || pitchY < 2)
                continue;
            var matrix = SampleGrid(gray, threshold, bbox.Value, size, pitchX, pitchY);
            candidates.Add(new GridCandidate(size, matrix, FinderScore(matrix), false));
        }
        candidates.Sort((a, b) => a.FinderScore.CompareTo(b.FinderScore));
        var best = candidates[0];
        Console.WriteLine($"size={best.Size} score={best.FinderScore}");
        Console.WriteLine("matrix:");
        for (var y = 0; y < best.Size; y++)
        {
            var line = new char[best.Size];
            for (var x = 0; x < best.Size; x++)
                line[x] = best.Matrix[x, y] ? '#' : '.';
            Console.WriteLine(new string(line));
        }
        var version = (best.Size - 21) / 2;
        var map = FunctionMap.Build(version);
        Console.WriteLine("function map (F=10/11, V=20, .=30):");
        for (var y = 0; y < best.Size; y++)
        {
            var line = new char[best.Size];
            for (var x = 0; x < best.Size; x++)
                line[x] = map[x, y] switch
                {
                    FunctionMap.VersionInfo => 'V',
                    FunctionMap.AlignmentDark => 'F',
                    FunctionMap.AlignmentLight => 'f',
                    _ => '.'
                };
            Console.WriteLine(new string(line));
        }
    }

    private DecodeResult? TryDecodeMatrix(bool[,] matrix, string orientationName)
    {
        var size = matrix.GetLength(0);
        var version = (size - 21) / 2;
        var info = ReadVersionInfo(matrix);
        if (info == null)
        {
            Log($"{orientationName}: 版本信息不可解码");
            return null;
        }
        if (info.Version != version)
        {
            Log($"{orientationName}: 版本信息={info.Version} 与尺寸版本={version} 不一致");
            return null;
        }

        Log($"{orientationName}: 版本 {info.Version}, 等级 L{info.Level}, 掩模 {info.Mask}");

        var types = FunctionMap.Build(version);
        var dataBits = new List<byte>();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (types[x, y] != FunctionMap.Data)
                    continue;
                var bit = matrix[x, y] ? 1 : 0;
                if (MaskBit(x, y, info.Mask) != 0)
                    bit ^= 1;
                dataBits.Add((byte)bit);
            }
        }

        var totalCodewords = HanXinTables.TotalCodewords(version, info.Level);
        Log($"{orientationName}: 数据模块 {dataBits.Count} bit，总码字 {totalCodewords}");
        if (dataBits.Count < totalCodewords * 8)
        {
            Log($"{orientationName}: 数据模块不足");
            return null;
        }

        var rawCodewords = GroupBits(dataBits.Take(totalCodewords * 8).ToArray(), 8);
        if (_verbose)
            Log($"{orientationName}: 原始码字 {Hex(rawCodewords)}");

        foreach (var inverse in new[] { true, false })
        {
            var deinterleaved = Deinterleave(rawCodewords, inverse);
            var dataCodewords = new List<int>();
            var offset = 0;
            var correctedCount = 0;
            var failed = false;
            foreach (var group in HanXinTables.EcBlocks(version, info.Level))
            {
                for (var block = 0; block < group.Blocks; block++)
                {
                    var length = group.DataCodewords + group.EccCodewords;
                    if (offset + length > deinterleaved.Length)
                    {
                        failed = true;
                        break;
                    }
                    var blockCodewords = deinterleaved.Skip(offset).Take(length).ToArray();
                    offset += length;
                    int[] corrected;
                    try
                    {
                        corrected = ReedSolomon.Decode(blockCodewords, group.EccCodewords, GaloisField.Gf256);
                    }
                    catch (Exception ex)
                    {
                        Log($"{orientationName}: 去交织{(inverse ? "逆置换" : "直接")} RS 块失败: {ex.Message}");
                        failed = true;
                        break;
                    }
                    correctedCount += blockCodewords.Zip(corrected, (a, b) => a != b ? 1 : 0).Sum();
                    dataCodewords.AddRange(corrected.Take(group.DataCodewords));
                }
                if (failed)
                    break;
            }
            if (failed)
                continue;

            var dataBitList = dataCodewords.SelectMany(v => ToBits(v, 8)).ToList();
            if (_verbose)
                Log($"{orientationName}: 去交织{(inverse ? "逆置换" : "直接")}后纠错数据码字 {Hex(dataCodewords)}");
            var decoded = ModeDecoder.Decode(dataBitList, Log);
            if (decoded == null)
            {
                Log($"{orientationName}: 数据模式解码失败");
                continue;
            }

            return new DecodeResult
            {
                Text = decoded.Text,
                Version = version,
                Size = size,
                Level = info.Level,
                Mask = info.Mask,
                DataCodewords = dataCodewords.Count,
                EccCodewords = totalCodewords - dataCodewords.Count,
                IsGs1 = decoded.IsGs1,
                CorrectedErrors = correctedCount
            };
        }

        return null;
    }

    private VersionInfo? ReadVersionInfo(bool[,] matrix, bool log = true)
    {
        var size = matrix.GetLength(0);
        var last = size - 1;
        var bits = new byte[28];
        for (var i = 0; i < 9; i++)
        {
            bits[i] = (byte)(matrix[i, 8] ? 1 : 0);
            bits[i + 17] = (byte)(matrix[last - 8, i] ? 1 : 0);
        }
        for (var i = 0; i < 8; i++)
            bits[i + 9] = (byte)(matrix[8, 7 - i] ? 1 : 0);
        for (var i = 0; i < 2; i++)
            bits[i + 26] = (byte)(matrix[last - 7 + i, 8] ? 1 : 0);

        var nibbles = GroupBits(bits, 4);
        if (log)
            Log($"版本信息原始 nibble: {string.Join(",", nibbles)}");
        int[] corrected;
        try
        {
            corrected = ReedSolomon.Decode(nibbles, 4, GaloisField.Gf16);
        }
        catch (Exception ex)
        {
            if (log)
                Log($"版本信息 RS 失败: {ex.Message}");
            return null;
        }
        if (log)
            Log($"版本信息纠错后 nibble: {string.Join(",", corrected)}");

        var version = ((corrected[0] << 4) | corrected[1]) - 20;
        var level = (corrected[2] >> 2) & 3;
        var mask = corrected[2] & 3;
        if (version < 1 || version > HanXinTables.VersionCount)
            return null;
        return new VersionInfo(version, level + 1, mask);
    }

    private static int[] Deinterleave(IReadOnlyList<int> raw, bool inverse)
    {
        var n = raw.Count;
        var order = new List<int>(n);
        for (var k = 0; k < 13; k++)
        {
            for (var index = k; index < n; index += 13)
                order.Add(index);
        }

        var result = new int[n];
        if (inverse)
        {
            var positionOfValue = new int[n];
            for (var i = 0; i < order.Count; i++)
                positionOfValue[order[i]] = i;
            for (var i = 0; i < n; i++)
                result[i] = raw[positionOfValue[i]];
        }
        else
        {
            for (var i = 0; i < n; i++)
                result[i] = raw[order[i]];
        }
        return result;
    }

    private static int MaskBit(int x, int y, int mask)
    {
        var a = x + 1;
        var b = y + 1;
        return mask switch
        {
            0 => 0,
            1 => ((a + b) & 1) == 0 ? 1 : 0,
            2 => (((a + b) % 3 + a % 3) & 1) == 0 ? 1 : 0,
            3 => ((a % b + b % a + a % 3 + b % 3) & 1) == 0 ? 1 : 0,
            _ => throw new ArgumentOutOfRangeException(nameof(mask))
        };
    }

    private static bool[,] SampleGrid(GrayImage gray, int threshold, Bounds bounds, int size, double pitchX, double pitchY)
    {
        var matrix = new bool[size, size];
        var radiusX = Math.Max(1, (int)Math.Round(pitchX * 0.18));
        var radiusY = Math.Max(1, (int)Math.Round(pitchY * 0.18));
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var cx = bounds.Left + (x + 0.5) * pitchX;
                var cy = bounds.Top + (y + 0.5) * pitchY;
                var dark = 0;
                var total = 0;
                var ix = (int)Math.Round(cx);
                var iy = (int)Math.Round(cy);
                for (var dy = -radiusY; dy <= radiusY; dy++)
                {
                    for (var dx = -radiusX; dx <= radiusX; dx++)
                    {
                        var px = ix + dx;
                        var py = iy + dy;
                        if (px < 0 || py < 0 || px >= gray.Width || py >= gray.Height)
                            continue;
                        total++;
                        if (gray[px, py] < threshold)
                            dark++;
                    }
                }
                matrix[x, y] = total > 0 && dark * 2 > total;
            }
        }
        return matrix;
    }

    private static int FinderScore(bool[,] matrix)
    {
        var size = matrix.GetLength(0);
        var score = 0;
        var patterns = FinderPatternVariants();
        for (var corner = 0; corner < 4; corner++)
        {
            var best = int.MaxValue;
            foreach (var pattern in patterns)
            {
                var mismatches = 0;
                for (var y = 0; y < 7; y++)
                {
                    for (var x = 0; x < 7; x++)
                    {
                        var px = corner is 1 or 3 ? size - 1 - x : x;
                        var py = corner is 2 or 3 ? size - 1 - y : y;
                        if (matrix[px, py] != (pattern[x, y] != 0))
                            mismatches++;
                    }
                }
                best = Math.Min(best, mismatches);
            }
            score += best;
        }
        return score;
    }

    private static List<int[,]> FinderPatternVariants()
    {
        var patterns = new List<int[,]>();
        var current = (int[,])FinderPattern.Clone();
        for (var i = 0; i < 4; i++)
        {
            patterns.Add(current);
            current = RotatePattern(current);
        }
        current = MirrorPattern(FinderPattern);
        for (var i = 0; i < 4; i++)
        {
            patterns.Add(current);
            current = RotatePattern(current);
        }
        return patterns;
    }

    private static int[,] RotatePattern(int[,] source)
    {
        var result = new int[7, 7];
        for (var y = 0; y < 7; y++)
        {
            for (var x = 0; x < 7; x++)
                result[6 - y, x] = source[x, y];
        }
        return result;
    }

    private static int[,] MirrorPattern(int[,] source)
    {
        var result = new int[7, 7];
        for (var y = 0; y < 7; y++)
        {
            for (var x = 0; x < 7; x++)
                result[6 - x, y] = source[x, y];
        }
        return result;
    }

    private static IEnumerable<(string Name, bool[,] Matrix)> BuildVariants(bool[,] matrix, int forcedRotation, bool forceMirror)
    {
        var mirrors = forceMirror ? new[] { true } : new[] { false, true };
        var rotations = forcedRotation >= 0 ? new[] { ((forcedRotation % 4) + 4) % 4 } : new[] { 0, 1, 2, 3 };
        foreach (var mirror in mirrors)
        {
            var source = mirror ? Mirror(matrix) : matrix;
            foreach (var rotation in rotations)
            {
                var name = $"{(mirror ? "镜像+" : "")}{rotation * 90}°";
                yield return (name, Rotate(source, rotation));
            }
        }
    }

    private static bool[,] Rotate(bool[,] source, int quarterTurns)
    {
        var result = source;
        for (var i = 0; i < quarterTurns; i++)
            result = Rotate90(result);
        return result;
    }

    private static bool[,] Rotate90(bool[,] source)
    {
        var size = source.GetLength(0);
        var result = new bool[size, size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
                result[size - 1 - y, x] = source[x, y];
        }
        return result;
    }

    private static bool[,] Mirror(bool[,] source)
    {
        var size = source.GetLength(0);
        var result = new bool[size, size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
                result[size - 1 - x, y] = source[x, y];
        }
        return result;
    }

    private static int OtsuThreshold(GrayImage gray)
    {
        var histogram = new int[256];
        foreach (var value in gray.Pixels)
            histogram[value]++;
        var total = gray.Pixels.Length;

        double sum = 0;
        for (var i = 0; i < 256; i++)
            sum += i * (long)histogram[i];

        double sumB = 0;
        var weightB = 0;
        var bestVariance = -1.0;
        var bestThreshold = 127;
        for (var i = 0; i < 256; i++)
        {
            weightB += histogram[i];
            if (weightB == 0)
                continue;
            var weightF = total - weightB;
            if (weightF == 0)
                break;
            sumB += i * (long)histogram[i];
            var meanB = sumB / weightB;
            var meanF = (sum - sumB) / weightF;
            var variance = (double)weightB * weightF * (meanB - meanF) * (meanB - meanF);
            if (variance > bestVariance)
            {
                bestVariance = variance;
                bestThreshold = i;
            }
        }
        return Math.Max(bestThreshold, 1);
    }

    private static Bounds? FindDarkBounds(GrayImage gray, int threshold)
    {
        var minX = gray.Width;
        var minY = gray.Height;
        var maxX = -1;
        var maxY = -1;
        var rowCounts = new int[gray.Height];
        var columnCounts = new int[gray.Width];
        for (var y = 0; y < gray.Height; y++)
        {
            for (var x = 0; x < gray.Width; x++)
            {
                if (gray[x, y] >= threshold)
                    continue;
                rowCounts[y]++;
                columnCounts[x]++;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX < minX || maxY < minY)
            return null;

        var rowLimit = Math.Max(2, (int)Math.Ceiling(rowCounts.Max() * 0.1));
        var columnLimit = Math.Max(2, (int)Math.Ceiling(columnCounts.Max() * 0.1));
        var (top, bottom) = FindLongestDenseSpan(rowCounts, rowLimit, maxGap: 2);
        var (left, right) = FindLongestDenseSpan(columnCounts, columnLimit, maxGap: 2);
        if (left >= 0 && top >= 0)
        {
            minX = left;
            maxX = right;
            minY = top;
            maxY = bottom;
        }

        return new Bounds(minX, minY, maxX, maxY);
    }

    private static (int Start, int End) FindLongestDenseSpan(int[] counts, int limit, int maxGap)
    {
        var bestStart = -1;
        var bestEnd = -1;
        var start = -1;
        var lastDense = -1;
        for (var i = 0; i <= counts.Length; i++)
        {
            var dense = i < counts.Length && counts[i] >= limit;
            if (dense)
            {
                if (start < 0)
                    start = i;
                lastDense = i;
                continue;
            }

            if (start < 0)
                continue;
            if (i < counts.Length && i - lastDense <= maxGap)
                continue;

            if (lastDense - start > bestEnd - bestStart)
            {
                bestStart = start;
                bestEnd = lastDense;
            }
            start = -1;
        }
        return (bestStart, bestEnd);
    }

    private static List<int> GroupBits(IReadOnlyList<byte> bits, int width)
    {
        var result = new List<int>();
        for (var offset = 0; offset < bits.Count; offset += width)
        {
            var value = 0;
            for (var i = 0; i < width; i++)
            {
                value <<= 1;
                if (offset + i < bits.Count)
                    value |= bits[offset + i] & 1;
            }
            result.Add(value);
        }
        return result;
    }

    private static IEnumerable<byte> ToBits(int value, int width)
    {
        for (var i = width - 1; i >= 0; i--)
            yield return (byte)((value >> i) & 1);
    }

    private static string Hex(IEnumerable<int> values) =>
        string.Join(" ", values.Select(v => v.ToString("X2")));

    private void Log(string message)
    {
        if (_verbose)
            Console.Error.WriteLine("[hanxin] " + message);
    }

    private sealed record VersionInfo(int Version, int Level, int Mask);
    private sealed record GridCandidate(int Size, bool[,] Matrix, int FinderScore, bool VersionMatch);
    private readonly record struct Bounds(int Left, int Top, int Right, int Bottom);
}
