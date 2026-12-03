using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct FamilyPair
{
    public FamilyPair(PieceFamily first, PieceFamily second)
    {
        First = first <= second ? first : second;
        Second = first <= second ? second : first;
    }

    public PieceFamily First { get; }

    public PieceFamily Second { get; }

    public static FamilyPair? FromPieces(KnownObject first, KnownObject second)
    {
        PieceFamily? a = first.Family, b = second.Family;
        return a is null || b is null ? null : new FamilyPair(a.Value, b.Value);
    }
}
