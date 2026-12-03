using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Structure;

internal readonly record struct WallSpot(Vector2 Offset, float Z, Angle Direction);
