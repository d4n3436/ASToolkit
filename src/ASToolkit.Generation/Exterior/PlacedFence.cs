using ASToolkit.Formats;

namespace ASToolkit.Generation.Exterior;

internal readonly record struct PlacedFence(FencePiece Piece, KnownObject Id, Angle? Direction);
