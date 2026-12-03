using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal sealed record RoomProgram(float[][] PiecesPerHundredCells, bool CoverFarWalls, float SignatureShare, Arrangement[] Arrangements,
    Dictionary<KnownObject, Dictionary<Angle, Companion[]>> Companions, bool ByWall = false, int CoverBelowCells = int.MaxValue)
{
    public float[] OpenSteps { get; init; } = [];
}
