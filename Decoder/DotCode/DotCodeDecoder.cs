namespace CodeReasearch.Decoder.DotCode;

public sealed class DotCodeDecodeResult
{
    public required string Text { get; init; }

    public required int Rows { get; init; }

    public required int Columns { get; init; }

    public required int Mask { get; init; }

    public required int DataCodewords { get; init; }

    public required int EccCodewords { get; init; }

    public required bool IsGs1 { get; init; }

    public int CorrectedErrors { get; init; }

    public bool IsReaderInitialization { get; init; }
}

/// <summary>
/// DotCode 解码器：二值化、连通的圆点检测、网格拟合、折叠位流还原、
/// Z113 Reed-Solomon 纠错和代码集文本解码。
/// </summary>
public sealed class DotCodeDecoder
{
    private const int MinimumGridSize = 5;
    private const int MaximumGridSize = 200;

    public DotCodeDecodeResult? Decode(DotCodeGrayImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!TryFindDots(image, out var dots, out var medianDotWidth, out var medianDotHeight))
            return null;
        if (!TryBuildGrid(dots, medianDotWidth, medianDotHeight, out var grid))
            return null;

        foreach (var variant in BuildGridVariants(grid))
        {
            if (TryDecodeGrid(variant, out var result))
                return result;
        }

        foreach (var variant in BuildGridVariants(grid))
        {
            var inverted = Invert(variant);
            if (TryDecodeGrid(inverted, out var result))
                return result;
        }

        return null;
    }

    private static bool TryDecodeGrid(int[,] grid, out DotCodeDecodeResult result)
    {
        result = null!;
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        if (rows < MinimumGridSize || columns < MinimumGridSize ||
            rows > MaximumGridSize || columns > MaximumGridSize)
        {
            return false;
        }

        var darkCount = 0;
        foreach (var value in grid)
            darkCount += value;
        var cellCount = rows * columns;
        if (darkCount < 20 || darkCount > cellCount * 0.8)
            return false;

        var bits = ExtractBits(grid);
        if (bits.Count < 2 + 9 * 6)
            return false;

        var maskFromBits = (bits[0] << 1) | bits[1];
        var rest = bits.Count - 2;
        var patternCount = rest / 9;
        if ((patternCount + 1) % 3 == 0)
            patternCount--;
        if (patternCount < 6)
            return false;

        var codewords = new int[patternCount];
        var erasures = new List<int>();
        for (var index = 0; index < patternCount; index++)
        {
            var offset = 2 + index * 9;
            var pattern = new string(Enumerable.Range(offset, 9).Select(bit => bits[bit] == 1 ? '1' : '0').ToArray());
            var value = DotCodeTables.ValueOf(pattern);
            if (value < 0)
            {
                erasures.Add(index + 1);
                value = 0;
            }
            codewords[index] = value;
        }

        var dataLength = (patternCount - 3) * 2 / 3;
        if (dataLength + 3 + dataLength / 2 < patternCount)
            dataLength++;
        var ecLength = patternCount - dataLength;
        if (dataLength <= 0 || ecLength < 3)
            return false;

        var received = new int[patternCount + 1];
        received[0] = maskFromBits;
        Array.Copy(codewords, 0, received, 1, patternCount);

        if (!ReedSolomon.TryDecodeInterleaved(
                received,
                dataLength + 1,
                erasures,
                out var corrected,
                out var correctedErrors))
        {
            return false;
        }

        var mask = corrected[0];
        if (mask is < 0 or > 3)
            return false;

        var data = new byte[dataLength];
        var multipliers = DotCodeTables.MaskMultipliers;
        for (var index = 0; index < dataLength; index++)
        {
            var value = corrected[index + 1];
            if (mask != 0)
            {
                var subtract = index * multipliers[mask] % 113;
                value -= subtract;
                if (value < 0)
                    value = (value + 113) % 113;
            }
            data[index] = (byte)value;
        }

        if (!DotCodeTextDecoder.TryDecode(data, out var text))
            return false;

        result = new DotCodeDecodeResult
        {
            Text = text.Text,
            Rows = rows,
            Columns = columns,
            Mask = mask,
            DataCodewords = dataLength,
            EccCodewords = ecLength,
            IsGs1 = text.IsGs1,
            IsReaderInitialization = text.IsReaderInitialization,
            CorrectedErrors = correctedErrors
        };
        return true;
    }

    private static List<int> ExtractBits(int[,] grid)
    {
        var height = grid.GetLength(0);
        var width = grid.GetLength(1);
        var bits = new List<int>((height * width + 1) / 2);

        if ((height & 1) != 0)
        {
            for (var row = height - 1; row >= 0; row--)
            {
                for (var column = 0; column < width; column++)
                {
                    if (((row + column) & 1) == 0 && !IsCorner(column, row, width, height))
                        bits.Add(grid[row, column]);
                }
            }

            bits.Add(grid[0, width - 2]);
            bits.Add(grid[height - 1, width - 2]);
            bits.Add(grid[1, width - 1]);
            bits.Add(grid[height - 2, width - 1]);
            bits.Add(grid[0, 0]);
            bits.Add(grid[height - 1, 0]);
        }
        else
        {
            for (var column = 0; column < width; column++)
            {
                for (var row = 0; row < height; row++)
                {
                    if (((row + column) & 1) == 0 && !IsCorner(column, row, width, height))
                        bits.Add(grid[row, column]);
                }
            }

            bits.Add(grid[height - 1, width - 1]);
            bits.Add(grid[height - 2, 0]);
            bits.Add(grid[height - 1, width - 2]);
            bits.Add(grid[height - 1, 1]);
            bits.Add(grid[0, width - 1]);
            bits.Add(grid[0, 0]);
        }

        return bits;
    }

    private static bool IsCorner(int column, int row, int width, int height)
    {
        if (column == 0 && row == 0)
            return true;

        if ((height & 1) != 0)
        {
            if ((column == width - 2 && row == 0) || (column == width - 1 && row == 1))
                return true;
        }
        else if (column == width - 1 && row == 0)
        {
            return true;
        }

        if ((height & 1) != 0)
        {
            if (column == 0 && row == height - 1)
                return true;
        }
        else if ((column == 0 && row == height - 2) || (column == 1 && row == height - 1))
        {
            return true;
        }

        return (column == width - 2 && row == height - 1) ||
               (column == width - 1 && row == height - 2);
    }

    private static bool TryFindDots(
        DotCodeGrayImage image,
        out List<Dot> dots,
        out double medianWidth,
        out double medianHeight)
    {
        dots = [];
        medianWidth = 0;
        medianHeight = 0;

        var threshold = OtsuThreshold(image);
        var width = image.Width;
        var height = image.Height;
        var dark = new bool[width * height];
        var pixels = image.Pixels;
        for (var index = 0; index < dark.Length; index++)
            dark[index] = pixels[index] <= threshold;

        var visited = new bool[dark.Length];
        var stack = new int[dark.Length];
        var candidates = new List<Blob>();

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var start = y * width + x;
                if (!dark[start] || visited[start])
                    continue;

                var top = 0;
                stack[top++] = start;
                visited[start] = true;
                var area = 0;
                var sumX = 0L;
                var sumY = 0L;
                var minX = x;
                var maxX = x;
                var minY = y;
                var maxY = y;

                while (top > 0)
                {
                    var current = stack[--top];
                    var currentX = current % width;
                    var currentY = current / width;
                    area++;
                    sumX += currentX;
                    sumY += currentY;
                    if (currentX < minX) minX = currentX;
                    if (currentX > maxX) maxX = currentX;
                    if (currentY < minY) minY = currentY;
                    if (currentY > maxY) maxY = currentY;

                    for (var offsetY = -1; offsetY <= 1; offsetY++)
                    {
                        var neighborY = currentY + offsetY;
                        if (neighborY < 0 || neighborY >= height)
                            continue;

                        for (var offsetX = -1; offsetX <= 1; offsetX++)
                        {
                            if (offsetX == 0 && offsetY == 0)
                                continue;

                            var neighborX = currentX + offsetX;
                            if (neighborX < 0 || neighborX >= width)
                                continue;
                            var neighbor = neighborY * width + neighborX;
                            if (!dark[neighbor] || visited[neighbor])
                                continue;
                            visited[neighbor] = true;
                            stack[top++] = neighbor;
                        }
                    }
                }

                var blobWidth = maxX - minX + 1;
                var blobHeight = maxY - minY + 1;
                var fill = area / (double)(blobWidth * blobHeight);
                var aspect = blobWidth / (double)blobHeight;
                if (area < 6 || blobWidth < 3 || blobHeight < 3 ||
                    aspect < 0.3 || aspect > 3.2 || fill < 0.35 ||
                    blobWidth > width * 0.5 || blobHeight > height * 0.5)
                {
                    continue;
                }

                candidates.Add(new Blob(
                    sumX / (double)area,
                    sumY / (double)area,
                    area,
                    blobWidth,
                    blobHeight));
            }
        }

        if (candidates.Count < 20)
            return false;

        var medianBlobWidth = Median(candidates.Select(blob => (double)blob.Width));
        var medianBlobHeight = Median(candidates.Select(blob => (double)blob.Height));
        var medianArea = Median(candidates.Select(blob => (double)blob.Area));

        dots = candidates
            .Where(blob =>
                blob.Width >= medianBlobWidth * 0.45 && blob.Width <= medianBlobWidth * 2.2 &&
                blob.Height >= medianBlobHeight * 0.45 && blob.Height <= medianBlobHeight * 2.2 &&
                blob.Area >= medianArea * 0.25 && blob.Area <= medianArea * 4.5)
            .Select(blob => new Dot(blob.X, blob.Y))
            .ToList();

        medianWidth = medianBlobWidth;
        medianHeight = medianBlobHeight;
        return dots.Count >= 20;
    }

    private static bool TryBuildGrid(
        List<Dot> dots,
        double medianDotWidth,
        double medianDotHeight,
        out int[,] grid)
    {
        grid = new int[0, 0];
        if (!TryBuildAxis(dots.Select(dot => dot.X), medianDotWidth, out var xAxis) ||
            !TryBuildAxis(dots.Select(dot => dot.Y), medianDotHeight, out var yAxis))
        {
            return false;
        }

        var columns = xAxis.Count;
        var rows = yAxis.Count;
        if (columns < MinimumGridSize || rows < MinimumGridSize ||
            columns > MaximumGridSize || rows > MaximumGridSize)
        {
            return false;
        }

        grid = new int[rows, columns];
        var mapped = 0;
        foreach (var dot in dots)
        {
            var column = FindAxisIndex(xAxis, dot.X);
            var row = FindAxisIndex(yAxis, dot.Y);
            if (column < 0 || row < 0)
                continue;

            grid[row, column] = 1;
            mapped++;
        }

        if (mapped < dots.Count * 0.95)
        {
            grid = new int[0, 0];
            return false;
        }

        var occupancy = dots.Count / (double)(rows * columns);
        if (occupancy < 0.12 || occupancy > 0.65)
        {
            grid = new int[0, 0];
            return false;
        }

        return true;
    }

    private static bool TryBuildAxis(
        IEnumerable<double> coordinates,
        double dotSize,
        out Axis axis)
    {
        axis = null!;
        var sorted = coordinates.OrderBy(value => value).ToArray();
        if (sorted.Length < 2)
            return false;

        var tolerance = Math.Max(1.5, dotSize * 0.28);
        var centers = new List<double>();
        var groupSum = sorted[0];
        var groupCount = 1;
        for (var index = 1; index < sorted.Length; index++)
        {
            var value = sorted[index];
            if (value - (groupSum / groupCount) <= tolerance)
            {
                groupSum += value;
                groupCount++;
                continue;
            }

            centers.Add(groupSum / groupCount);
            groupSum = value;
            groupCount = 1;
        }
        centers.Add(groupSum / groupCount);

        if (centers.Count < 2)
            return false;

        var gaps = new List<double>(centers.Count - 1);
        for (var index = 1; index < centers.Count; index++)
            gaps.Add(centers[index] - centers[index - 1]);

        var minimumPitch = Math.Max(2.0, dotSize * 0.35);
        var pitchCandidates = gaps.Where(gap => gap >= minimumPitch).OrderBy(gap => gap).ToArray();
        if (pitchCandidates.Length == 0)
            return false;

        var pitch = pitchCandidates[0];
        var indices = new int[centers.Count];
        var currentIndex = 0;
        for (var index = 1; index < centers.Count; index++)
        {
            var multiple = (int)Math.Round((centers[index] - centers[index - 1]) / pitch);
            if (multiple < 1)
                multiple = 1;
            if (multiple > 4)
                return false;
            currentIndex += multiple;
            indices[index] = currentIndex;
        }

        var count = currentIndex + 1;
        if (count < MinimumGridSize || count > MaximumGridSize)
            return false;

        pitch = (centers[^1] - centers[0]) / (count - 1);
        if (pitch <= 0)
            return false;

        for (var index = 0; index < centers.Count; index++)
        {
            var expected = centers[0] + indices[index] * pitch;
            if (Math.Abs(centers[index] - expected) > Math.Max(1.5, pitch * 0.2))
                return false;
        }

        axis = new Axis(centers.ToArray(), indices, count, pitch);
        return true;
    }

    private static int FindAxisIndex(Axis axis, double value)
    {
        var low = 0;
        var high = axis.Centers.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (value < axis.Centers[middle])
                high = middle - 1;
            else
                low = middle + 1;
        }

        var candidate = low < axis.Centers.Length ? low : axis.Centers.Length - 1;
        if (candidate > 0 && Math.Abs(axis.Centers[candidate - 1] - value) <= Math.Abs(axis.Centers[candidate] - value))
            candidate--;

        var tolerance = Math.Max(2.0, axis.Pitch * 0.4);
        if (Math.Abs(axis.Centers[candidate] - value) > tolerance)
            return -1;
        return axis.Indices[candidate];
    }

    private static IEnumerable<int[,]> BuildGridVariants(int[,] grid)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var variants = new List<int[,]>
        {
            grid,
            Rotate90(grid),
            Rotate180(grid),
            Rotate270(grid),
            MirrorHorizontal(grid),
            MirrorVertical(grid),
            Transpose(grid),
            MirrorHorizontal(Transpose(grid))
        };

        foreach (var variant in variants)
        {
            var key = GridKey(variant);
            if (seen.Add(key))
                yield return variant;
        }
    }

    private static string GridKey(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var chars = new char[rows * columns];
        var index = 0;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                chars[index++] = grid[row, column] == 1 ? '1' : '0';
        }
        return $"{rows}x{columns}:{new string(chars)}";
    }

    private static int[,] Rotate90(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var rotated = new int[columns, rows];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                rotated[column, rows - 1 - row] = grid[row, column];
        }
        return rotated;
    }

    private static int[,] Rotate180(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var rotated = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                rotated[rows - 1 - row, columns - 1 - column] = grid[row, column];
        }
        return rotated;
    }

    private static int[,] Rotate270(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var rotated = new int[columns, rows];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                rotated[columns - 1 - column, row] = grid[row, column];
        }
        return rotated;
    }

    private static int[,] MirrorHorizontal(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var mirrored = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                mirrored[row, columns - 1 - column] = grid[row, column];
        }
        return mirrored;
    }

    private static int[,] MirrorVertical(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var mirrored = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                mirrored[rows - 1 - row, column] = grid[row, column];
        }
        return mirrored;
    }

    private static int[,] Transpose(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var transposed = new int[columns, rows];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                transposed[column, row] = grid[row, column];
        }
        return transposed;
    }

    private static int[,] Invert(int[,] grid)
    {
        var rows = grid.GetLength(0);
        var columns = grid.GetLength(1);
        var inverted = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                inverted[row, column] = grid[row, column] == 0 ? 1 : 0;
        }
        return inverted;
    }

    private static int OtsuThreshold(DotCodeGrayImage image)
    {
        var histogram = new long[256];
        foreach (var value in image.Pixels)
            histogram[value]++;

        var total = (long)image.Width * image.Height;
        long sum = 0;
        for (var value = 0; value < histogram.Length; value++)
            sum += value * histogram[value];

        long backgroundSum = 0;
        long backgroundCount = 0;
        double bestVariance = -1;
        var bestThreshold = 1;
        for (var threshold = 0; threshold < 256; threshold++)
        {
            backgroundCount += histogram[threshold];
            if (backgroundCount == 0)
                continue;
            var foregroundCount = total - backgroundCount;
            if (foregroundCount == 0)
                break;

            backgroundSum += threshold * histogram[threshold];
            var backgroundMean = backgroundSum / (double)backgroundCount;
            var foregroundMean = (sum - backgroundSum) / (double)foregroundCount;
            var difference = backgroundMean - foregroundMean;
            var variance = backgroundCount * (double)foregroundCount * difference * difference;
            if (variance > bestVariance)
            {
                bestVariance = variance;
                bestThreshold = threshold;
            }
        }

        return Math.Clamp(bestThreshold, 1, 254);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(value => value).ToArray();
        if (sorted.Length == 0)
            return 0;
        var middle = sorted.Length / 2;
        return (sorted.Length & 1) == 0
            ? (sorted[middle - 1] + sorted[middle]) / 2
            : sorted[middle];
    }

    private readonly record struct Dot(double X, double Y);

    private readonly record struct Blob(double X, double Y, int Area, int Width, int Height);

    private sealed record Axis(double[] Centers, int[] Indices, int Count, double Pitch);
}
