using ASToolkit.Formats;

namespace ASToolkit.Generation.Outdoor;

internal readonly record struct ScenePiece(KnownObject Id, float U, float V, float Z, Angle Direction, KnownObject? Content = null);
