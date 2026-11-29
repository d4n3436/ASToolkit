using ASToolkit.Formats;

namespace ASToolkit.Generation.Geometry;

internal sealed record DoorFixture(KnownObject Id, float Share, Dictionary<int, WallSpot> Spots);
