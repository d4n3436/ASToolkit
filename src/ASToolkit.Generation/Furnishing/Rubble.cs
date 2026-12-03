using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Rubble(Dictionary<RoomType, float> PerHundredCells, float BigShare, int[] Small, float SmallRadius, int[] Big, float BigRadius, float Z);
