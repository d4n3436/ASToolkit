using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Module(KnownObject Anchor, Angle Direction, Companion[] Pieces);
