using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents one frame of an object.
/// </summary>
/// <param name="Id">The object ID.</param>
/// <param name="Frame">The frame index.</param>
public readonly record struct ObjectFrame(KnownObject Id, int Frame);
