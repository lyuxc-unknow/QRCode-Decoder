namespace CodeReasearch.Decoder.Hanxin;

public sealed class DecodeResult
{
    public required string Text { get; init; }
    public required int Version { get; init; }
    public required int Size { get; init; }
    public required int Level { get; init; }
    public required int Mask { get; init; }
    public required int DataCodewords { get; init; }
    public required int EccCodewords { get; init; }
    public required bool IsGs1 { get; init; }
    public int CorrectedErrors { get; init; }
}
