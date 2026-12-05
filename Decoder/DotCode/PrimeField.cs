namespace CodeReasearch.Decoder.DotCode;

/// <summary>
/// DotCode 的码字与 Reed-Solomon 运算使用素域 Z113（生成元 3）。
/// </summary>
internal sealed class PrimeField
{
    public static PrimeField Z113 { get; } = new(113, 3);

    private readonly int[] _exp;
    private readonly int[] _log;

    public PrimeField(int size, int generator)
    {
        if (size < 3)
            throw new ArgumentOutOfRangeException(nameof(size));

        Size = size;
        _exp = new int[size - 1];
        _log = new int[size];

        var value = 1;
        for (var index = 0; index < _exp.Length; index++)
        {
            _exp[index] = value;
            _log[value] = index;
            value = value * generator % size;
        }

        if (value != 1 || _exp.Distinct().Count() != _exp.Length)
            throw new ArgumentException("生成元不是本原元", nameof(generator));
    }

    public int Size { get; }

    public int Exp(int exponent)
    {
        exponent %= Size - 1;
        if (exponent < 0)
            exponent += Size - 1;
        return _exp[exponent];
    }

    public int Log(int value) => value <= 0 || value >= Size
        ? throw new ArgumentOutOfRangeException(nameof(value))
        : _log[value];

    public int Add(int left, int right) => (left + right) % Size;

    public int Subtract(int left, int right) => (Size + left - right) % Size;

    public int Negate(int value) => (Size - value) % Size;

    public int Multiply(int left, int right)
    {
        if (left == 0 || right == 0)
            return 0;
        return _exp[(_log[left] + _log[right]) % (Size - 1)];
    }

    public int Divide(int left, int right)
    {
        if (right == 0)
            throw new DivideByZeroException();
        if (left == 0)
            return 0;
        return _exp[(_log[left] - _log[right] + Size - 1) % (Size - 1)];
    }

    public int Power(int value, int exponent)
    {
        if (value == 0)
            return 0;
        var log = (long)_log[value] * exponent % (Size - 1);
        if (log < 0)
            log += Size - 1;
        return _exp[(int)log];
    }

    public int Inverse(int value) => value == 0
        ? throw new DivideByZeroException()
        : _exp[(Size - 1 - _log[value]) % (Size - 1)];
}
