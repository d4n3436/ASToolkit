using System.Numerics;

namespace ASToolkit.Bot;

internal readonly record struct PickupSpot(Vector2 Position, int Cell, int Collected);
