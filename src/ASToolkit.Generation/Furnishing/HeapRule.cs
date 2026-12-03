using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record HeapRule(Dictionary<PieceFamily, float> Core, Dictionary<PieceFamily, Dictionary<PieceFamily, float>> Mix, int[] Size,
    Dictionary<FamilyPair, PointF[]> Touch, Dictionary<FamilyPair, float> Pairs, Dictionary<PieceFamily, StackRule> Stacks, float ParkedShare, PointF[] ParkedOffsets);
