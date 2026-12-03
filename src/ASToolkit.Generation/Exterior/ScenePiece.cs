using ASToolkit.Formats;

namespace ASToolkit.Generation.Exterior;

internal readonly record struct ScenePiece(KnownObject Id, float U, float V, float Z, Angle Direction);
