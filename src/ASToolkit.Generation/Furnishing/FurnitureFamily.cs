using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record FurnitureFamily(KnownObject[] Pieces, Dictionary<KnownObject, float> Ids,
    float MixShare, float MinorityShare, float WallDistance, float Step, float GridStep, float GridAcross, float Extent, float[] WallShare, float FarWallMin,
    float NearWallMin, int MinCells, bool IsSymmetricGroup = false, float RunGap = 0)
{
    public Dictionary<WallSides, RunSequence[]> Sequences { get; init; } = [];

    public float[] RunWeights { get; init; } = [];
}
