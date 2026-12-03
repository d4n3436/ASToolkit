using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal sealed record Companion(KnownObject Id, int Slot, float U, float V, float Z, Angle Direction, float Share);
