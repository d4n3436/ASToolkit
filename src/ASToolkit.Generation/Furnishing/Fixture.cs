using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Fixture(Dictionary<KnownObject, float> Ids, Dictionary<RoomType, float> Shares, float WallDistance, float Z, Dictionary<WallSides, byte> Dirs);
