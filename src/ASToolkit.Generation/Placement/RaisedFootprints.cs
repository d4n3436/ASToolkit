using ASToolkit.Formats;

namespace ASToolkit.Generation.Placement;

internal static partial class RaisedFootprints
{
    public static ReadOnlySpan<Box> Get(KnownObject id, int frame) =>
        Footprints.TryGetValue(id, out var frames) && frame >= 0 && frame < frames.Length ? frames[frame] : [];
}
