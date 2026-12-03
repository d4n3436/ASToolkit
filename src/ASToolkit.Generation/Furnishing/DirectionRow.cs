using ASToolkit.Formats;

using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record DirectionRow(KnownObject Id, WallSides Face, Dictionary<Angle, float> Weights);
