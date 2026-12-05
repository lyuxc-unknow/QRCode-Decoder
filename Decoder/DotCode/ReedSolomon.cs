namespace CodeReasearch.Decoder.DotCode;

/// <summary>
/// Z113 上的 Reed-Solomon 编解码（伴随式、Berlekamp-Massey、Chien 搜索、
/// 线性方程求错误值），并按 DotCode 的 112 码字上限做列交织。
/// </summary>
internal static class ReedSolomon
{
    private const int MaximumBlockLength = 112;

    public static bool TryDecode(
        int[] received,
        int dataLength,
        IReadOnlyList<int> erasures,
        out int[] corrected,
        out int correctedErrors)
    {
        corrected = [];
        correctedErrors = 0;
        var field = PrimeField.Z113;
        var ecLength = received.Length - dataLength;

        if (dataLength <= 0 || ecLength < 3 || erasures.Count > ecLength)
            return false;

        foreach (var position in erasures)
        {
            if (position < 0 || position >= received.Length)
                return false;
        }

        var work = (int[])received.Clone();
        foreach (var position in erasures)
            work[position] = 0;

        var syndromes = CalculateSyndromes(work, ecLength);
        if (syndromes.All(value => value == 0))
        {
            corrected = work;
            return true;
        }

        var erasureLocator = ErasureLocator(erasures, received.Length, field);
        var modified = Convolve(syndromes, erasureLocator);
        if (modified.Length > ecLength)
            Array.Resize(ref modified, ecLength);

        var errorSyndromes = erasures.Count == 0
            ? modified
            : modified.Skip(erasures.Count).ToArray();
        var errorLocator = BerlekampMassey(errorSyndromes, field);
        var totalLocator = TrimTrailingZeros(Convolve(erasureLocator, errorLocator));

        if (totalLocator.Length <= 1)
            return false;

        var positions = new List<int>(totalLocator.Length - 1);
        for (var index = 0; index < received.Length; index++)
        {
            var xInverse = field.Exp(-(received.Length - 1 - index));
            if (EvaluateAscending(totalLocator, xInverse, field) == 0)
                positions.Add(index);
        }

        if (positions.Count != totalLocator.Length - 1 || positions.Count > ecLength)
            return false;

        foreach (var erasure in erasures)
        {
            if (!positions.Contains(erasure))
                return false;
        }

        var values = SolveErrorValues(received.Length, positions, syndromes, field);
        if (values is null)
            return false;

        corrected = work;
        for (var index = 0; index < positions.Count; index++)
        {
            var position = positions[index];
            corrected[position] = field.Subtract(corrected[position], values[index]);
            if (values[index] != 0)
                correctedErrors++;
        }

        if (CalculateSyndromes(corrected, ecLength).Any(value => value != 0))
            return false;

        return true;
    }

    public static bool TryDecodeInterleaved(
        int[] received,
        int dataLength,
        IReadOnlyList<int> erasures,
        out int[] corrected,
        out int correctedErrors)
    {
        corrected = [];
        correctedErrors = 0;
        var totalLength = received.Length;
        var blocks = (totalLength + MaximumBlockLength - 1) / MaximumBlockLength;

        if (blocks <= 1)
            return TryDecode(received, dataLength, erasures, out corrected, out correctedErrors);

        var result = (int[])received.Clone();
        var errorCount = 0;

        for (var start = 0; start < blocks; start++)
        {
            var blockDataLength = dataLength > start
                ? (dataLength - start + blocks - 1) / blocks
                : 0;
            var blockLength = totalLength > start
                ? (totalLength - start + blocks - 1) / blocks
                : 0;
            var blockEcLength = blockLength - blockDataLength;

            if (blockDataLength <= 0 || blockEcLength < 3)
                return false;

            var block = new int[blockLength];
            var globalIndices = new int[blockLength];
            for (var index = 0; index < blockLength; index++)
            {
                globalIndices[index] = start + index * blocks;
                block[index] = received[globalIndices[index]];
            }

            var blockErasures = erasures
                .Where(position => position % blocks == start)
                .Select(position => position / blocks)
                .ToArray();

            if (!TryDecode(block, blockDataLength, blockErasures, out var blockCorrected, out var blockErrors))
                return false;

            for (var index = 0; index < blockLength; index++)
                result[globalIndices[index]] = blockCorrected[index];
            errorCount += blockErrors;
        }

        corrected = result;
        correctedErrors = errorCount;
        return true;
    }

    public static int[] Encode(IReadOnlyList<int> data, int ecLength)
    {
        var field = PrimeField.Z113;
        var generator = GeneratorPolynomial(ecLength, field);
        var message = new int[data.Count + ecLength];
        for (var index = 0; index < data.Count; index++)
            message[index] = data[index];

        for (var index = 0; index < data.Count; index++)
        {
            var coefficient = message[index];
            if (coefficient == 0)
                continue;

            for (var term = 0; term < generator.Length; term++)
            {
                message[index + term] = field.Subtract(
                    message[index + term],
                    field.Multiply(generator[term], coefficient));
            }
        }

        var result = new int[data.Count + ecLength];
        for (var index = 0; index < data.Count; index++)
            result[index] = data[index];
        for (var index = 0; index < ecLength; index++)
            result[data.Count + index] = field.Negate(message[data.Count + index]);

        return result;
    }

    public static int[] CalculateSyndromes(IReadOnlyList<int> codeword, int ecLength)
    {
        var field = PrimeField.Z113;
        var syndromes = new int[ecLength];
        for (var index = 0; index < ecLength; index++)
            syndromes[index] = EvaluateDescending(codeword, field.Exp(index + 1), field);
        return syndromes;
    }

    private static int[] GeneratorPolynomial(int ecLength, PrimeField field)
    {
        var generator = new[] { 1 };
        for (var index = 0; index < ecLength; index++)
        {
            var factor = new[] { 1, field.Negate(field.Exp(index + 1)) };
            generator = Convolve(generator, factor);
        }
        return generator;
    }

    private static int[] ErasureLocator(IReadOnlyList<int> erasures, int length, PrimeField field)
    {
        var locator = new[] { 1 };
        foreach (var position in erasures)
        {
            var x = field.Exp(length - 1 - position);
            locator = Convolve(locator, new[] { 1, field.Negate(x) });
        }
        return locator;
    }

    private static int[] BerlekampMassey(IReadOnlyList<int> syndrome, PrimeField field)
    {
        var current = new[] { 1 };
        var previous = new[] { 1 };
        var degree = 0;
        var shift = 1;
        var previousDiscrepancy = 1;

        for (var index = 0; index < syndrome.Count; index++)
        {
            var discrepancy = syndrome[index];
            for (var term = 1; term <= degree; term++)
            {
                if (term < current.Length && term <= index)
                {
                    discrepancy = field.Add(
                        discrepancy,
                        field.Multiply(current[term], syndrome[index - term]));
                }
            }

            if (discrepancy == 0)
            {
                shift++;
                continue;
            }

            var scale = field.Divide(discrepancy, previousDiscrepancy);
            var candidate = new int[Math.Max(current.Length, previous.Length + shift)];
            Array.Copy(current, candidate, current.Length);
            for (var term = 0; term < previous.Length; term++)
            {
                candidate[term + shift] = field.Subtract(
                    candidate[term + shift],
                    field.Multiply(scale, previous[term]));
            }

            if (2 * degree <= index)
            {
                degree = index + 1 - degree;
                previous = current;
                previousDiscrepancy = discrepancy;
                shift = 1;
            }
            else
            {
                shift++;
            }

            current = candidate;
        }

        return current[..Math.Min(current.Length, degree + 1)];
    }

    private static int[]? SolveErrorValues(
        int length,
        IReadOnlyList<int> positions,
        IReadOnlyList<int> syndromes,
        PrimeField field)
    {
        var count = positions.Count;
        if (count == 0)
            return [];
        if (count > syndromes.Count)
            return null;

        var matrix = new int[count, count + 1];
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                var x = field.Exp(length - 1 - positions[column]);
                matrix[row, column] = field.Power(x, row + 1);
            }
            matrix[row, count] = syndromes[row];
        }

        for (var column = 0; column < count; column++)
        {
            var pivot = -1;
            for (var row = column; row < count; row++)
            {
                if (matrix[row, column] != 0)
                {
                    pivot = row;
                    break;
                }
            }

            if (pivot < 0)
                return null;

            if (pivot != column)
            {
                for (var index = column; index <= count; index++)
                    (matrix[column, index], matrix[pivot, index]) =
                        (matrix[pivot, index], matrix[column, index]);
            }

            var inverse = field.Inverse(matrix[column, column]);
            for (var index = column; index <= count; index++)
                matrix[column, index] = field.Multiply(matrix[column, index], inverse);

            for (var row = 0; row < count; row++)
            {
                if (row == column || matrix[row, column] == 0)
                    continue;

                var factor = matrix[row, column];
                for (var index = column; index <= count; index++)
                {
                    matrix[row, index] = field.Subtract(
                        matrix[row, index],
                        field.Multiply(factor, matrix[column, index]));
                }
            }
        }

        var values = new int[count];
        for (var index = 0; index < count; index++)
            values[index] = matrix[index, count];
        return values;
    }

    private static int[] Convolve(IReadOnlyList<int> left, IReadOnlyList<int> right)
    {
        var field = PrimeField.Z113;
        var result = new int[left.Count + right.Count - 1];
        for (var leftIndex = 0; leftIndex < left.Count; leftIndex++)
        {
            if (left[leftIndex] == 0)
                continue;
            for (var rightIndex = 0; rightIndex < right.Count; rightIndex++)
            {
                result[leftIndex + rightIndex] = field.Add(
                    result[leftIndex + rightIndex],
                    field.Multiply(left[leftIndex], right[rightIndex]));
            }
        }
        return result;
    }

    private static int EvaluateDescending(IReadOnlyList<int> polynomial, int x, PrimeField field)
    {
        var result = 0;
        foreach (var coefficient in polynomial)
            result = field.Add(field.Multiply(result, x), coefficient);
        return result;
    }

    private static int EvaluateAscending(IReadOnlyList<int> polynomial, int x, PrimeField field)
    {
        var result = 0;
        for (var index = polynomial.Count - 1; index >= 0; index--)
            result = field.Add(field.Multiply(result, x), polynomial[index]);
        return result;
    }

    private static int[] TrimTrailingZeros(int[] polynomial)
    {
        var length = polynomial.Length;
        while (length > 1 && polynomial[length - 1] == 0)
            length--;
        return polynomial[..length];
    }
}
