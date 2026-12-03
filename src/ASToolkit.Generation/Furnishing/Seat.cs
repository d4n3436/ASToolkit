using ASToolkit.Formats;

using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Seat(int Picture, WallSides Face, Dictionary<WallSet, float> WallDistance);
