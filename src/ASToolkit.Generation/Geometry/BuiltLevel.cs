using ASToolkit.Formats;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Geometry;

internal record BuiltLevel(MapResourceBuilder Map, LevelScript Script, IReadOnlyDictionary<SpriteSource, int> Provenance);
