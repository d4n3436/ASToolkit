using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Placement;

internal readonly record struct Piece(KnownObject Id, Vector3 Size, bool IsSolid, Vector2 Position);
