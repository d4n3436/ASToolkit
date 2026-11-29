using ASToolkit.Formats;
using ASToolkit.Generation.Content;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Indoor;

internal sealed record IndoorLevel(MapResourceBuilder Map, LevelScript Script, IReadOnlyDictionary<SpriteSource, int> Provenance, LayoutPlan Plan, FineLayout Layout, LevelBudget Budget,
    IReadOnlyList<PlannedFight> Fights, IReadOnlyDictionary<string, int> LayoutCounts) : BuiltLevel(Map, Script, Provenance);
