using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Arrangement(ArrangementKind Kind, PieceFamily? Family, float Share, float BigShare, float[] PerHundredCells, float MaxPerHundredCells,
    int[] Modules, Dictionary<PieceFamily, float> Members, float OpenShare = 0, float NearShare = 0, bool Signature = false, Lining? Lining = null, int MaxPerRoom = int.MaxValue);
