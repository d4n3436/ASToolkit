using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record AttachedPiece(KnownObject Id, float U, float V, float Share, WallSet? WallSet = null, RoomType? ExceptIn = null);
