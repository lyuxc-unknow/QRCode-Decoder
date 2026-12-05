namespace CodeReasearch.Decoder.Hanxin;

/// <summary>
/// RS 解码：伴随式 -> Berlekamp-Massey -> Chien 搜索 -> Forney。
/// 与 docs/hanxin-decompile/pyhanxin/rs.py 的实现等价。
/// </summary>
public static class ReedSolomon
{
    public static int[] Decode(IReadOnlyList<int> received, int ecLength, GaloisField gf)
    {
        var recv = received.ToArray();
        var n = recv.Length;
        if (ecLength <= 0 || ecLength >= n)
            throw new ArgumentException("非法的纠错码字数量", nameof(ecLength));

        var synd = new int[ecLength];
        var hasError = false;
        for (var j = 0; j < ecLength; j++)
        {
            synd[j] = PolyEval(recv, gf.Exp(j + gf.GenBase), gf);
            hasError |= synd[j] != 0;
        }
        if (!hasError)
            return recv;

        // Berlekamp-Massey（升幂约定）
        var c = new List<int> { 1 };
        var b = new List<int> { 1 };
        var l = 0;
        var m = 1;
        var bb = 1;

        for (var k = 0; k < ecLength; k++)
        {
            var d = synd[k];
            for (var i = 1; i <= l; i++)
            {
                if (i < c.Count && i <= k)
                    d ^= gf.Mul(c[i], synd[k - i]);
            }

            if (d == 0)
            {
                m++;
                continue;
            }

            var coef = gf.Div(d, bb);
            var t = new List<int>(c);
            var need = b.Count + m;
            if (t.Count < need)
                t.AddRange(new int[need - t.Count]);

            for (var i = 0; i < b.Count; i++)
                t[i + m] ^= gf.Mul(coef, b[i]);

            if (2 * l <= k)
            {
                l = k + 1 - l;
                b = c;
                bb = d;
                m = 1;
            }
            else
            {
                m++;
            }

            c = t;
        }

        var lambda = c.Take(l + 1).ToArray();

        // Chien 搜索
        var errorPositions = new List<int>();
        for (var i = 0; i < n; i++)
        {
            var xInv = gf.Exp(-(n - 1 - i));
            if (EvalAscending(lambda, xInv, gf) == 0)
                errorPositions.Add(i);
        }

        if (errorPositions.Count != l)
            throw new InvalidOperationException($"RS 不可纠正: L={l}, 定位到 {errorPositions.Count} 个错误");

        // Forney
        var omega = MulAscending(synd, lambda, gf);
        if (omega.Length > ecLength)
            omega = omega.Take(ecLength).ToArray();

        var lambdaPrime = new int[Math.Max(0, lambda.Length - 1)];
        for (var i = 1; i < lambda.Length; i++)
            lambdaPrime[i - 1] = i % 2 == 1 ? lambda[i] : 0;

        foreach (var pos in errorPositions)
        {
            var x = gf.Exp(n - 1 - pos);
            var xInv = gf.Inverse(x);
            var num = EvalAscending(omega, xInv, gf);
            var den = EvalAscending(lambdaPrime, xInv, gf);
            if (den == 0)
                throw new InvalidOperationException("RS Forney 失败");

            var mag = gf.Mul(gf.Pow(x, 1 - gf.GenBase), gf.Div(num, den));
            recv[pos] ^= mag;
        }

        return recv;
    }

    public static int[] Encode(IReadOnlyList<int> data, int ecLength, GaloisField gf)
    {
        var generator = GeneratorPolynomial(ecLength, gf);
        var msg = data.Concat(new int[ecLength]).ToArray();
        for (var i = 0; i < data.Count; i++)
        {
            var coef = msg[i];
            if (coef == 0)
                continue;
            for (var j = 0; j < generator.Length; j++)
                msg[i + j] ^= gf.Mul(generator[j], coef);
        }
        return data.Concat(msg.Skip(data.Count)).ToArray();
    }

    public static int[] Syndromes(IReadOnlyList<int> received, int ecLength, GaloisField gf)
    {
        var result = new int[ecLength];
        for (var j = 0; j < ecLength; j++)
            result[j] = PolyEval(received, gf.Exp(j + gf.GenBase), gf);
        return result;
    }

    private static int[] GeneratorPolynomial(int ecLength, GaloisField gf)
    {
        var g = new[] { 1 };
        for (var i = 0; i < ecLength; i++)
        {
            var root = gf.Exp(i + gf.GenBase);
            g = MulPolynomial(g, new[] { 1, root }, gf);
        }
        return g;
    }

    private static int[] MulPolynomial(IReadOnlyList<int> a, IReadOnlyList<int> b, GaloisField gf)
    {
        var r = new int[a.Count + b.Count - 1];
        for (var i = 0; i < a.Count; i++)
        {
            if (a[i] == 0)
                continue;
            for (var j = 0; j < b.Count; j++)
                r[i + j] ^= gf.Mul(a[i], b[j]);
        }
        return r;
    }

    private static int PolyEval(IReadOnlyList<int> p, int x, GaloisField gf)
    {
        var y = 0;
        foreach (var coefficient in p)
            y = gf.Mul(y, x) ^ coefficient;
        return y;
    }

    private static int EvalAscending(IReadOnlyList<int> p, int x, GaloisField gf)
    {
        var y = 0;
        for (var i = p.Count - 1; i >= 0; i--)
            y = gf.Mul(y, x) ^ p[i];
        return y;
    }

    private static int[] MulAscending(IReadOnlyList<int> a, IReadOnlyList<int> b, GaloisField gf)
    {
        var r = new int[a.Count + b.Count - 1];
        for (var i = 0; i < a.Count; i++)
        {
            if (a[i] == 0)
                continue;
            for (var j = 0; j < b.Count; j++)
                r[i + j] ^= gf.Mul(a[i], b[j]);
        }
        return r;
    }
}
