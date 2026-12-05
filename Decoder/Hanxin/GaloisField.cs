namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// GF(2^m) 查表实现。汉信码数据区使用 GF(256)/0x163，版本信息使用 GF(16)/0x13。
/// </summary>
public sealed class GaloisField
{
    private readonly int[] _exp;
    private readonly int[] _log;

    public int Primitive { get; }
    public int Size { get; }
    public int GenBase { get; }

    public GaloisField(int primitive, int size, int genBase)
    {
        Primitive = primitive;
        Size = size;
        GenBase = genBase;
        _exp = new int[size - 1];
        _log = new int[size];

        var x = 1;
        for (var i = 0; i < size - 1; i++)
        {
            _exp[i] = x;
            x <<= 1;
            if (x >= size)
                x ^= primitive;
        }

        for (var i = 0; i < size - 1; i++)
            _log[_exp[i]] = i;
    }

    public int Exp(int power)
    {
        var index = power % (Size - 1);
        if (index < 0)
            index += Size - 1;
        return _exp[index];
    }

    public int Log(int value)
    {
        if (value <= 0 || value >= Size)
            throw new ArgumentOutOfRangeException(nameof(value));
        return _log[value];
    }

    public int Mul(int a, int b)
    {
        if (a == 0 || b == 0)
            return 0;
        var n = _log[a] + _log[b];
        if (n >= Size - 1)
            n -= Size - 1;
        return _exp[n];
    }

    public int Div(int a, int b)
    {
        if (a == 0)
            return 0;
        if (b == 0)
            throw new DivideByZeroException();
        var n = _log[a] - _log[b];
        if (n < 0)
            n += Size - 1;
        return _exp[n];
    }

    public int Pow(int a, int exponent)
    {
        if (a == 0)
            return 0;
        var n = (int)(((long)_log[a] * exponent) % (Size - 1));
        if (n < 0)
            n += Size - 1;
        return _exp[n];
    }

    public int Inverse(int a)
    {
        if (a == 0)
            throw new DivideByZeroException();
        return _exp[(Size - 1 - _log[a]) % (Size - 1)];
    }

    public static GaloisField Gf256 { get; } = new(355, 256, 1);
    public static GaloisField Gf16 { get; } = new(19, 16, 1);
}
