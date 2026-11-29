using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Content;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Indoor;

internal sealed class LabLevelBuilder : IndoorLevelBuilder
{
    public LabLevelBuilder(ArmyTable armies, StyleModel model, ObjectTable objects, LevelBrief brief, string template, IReadOnlyList<string> musicLines, Random layoutRng,
        Random budgetRng, Random contentRng, Random roofRng, Random fightRng)
        : base(armies, model, objects, brief, template, musicLines, layoutRng, budgetRng, contentRng, roofRng, fightRng)
    {
    }

    protected override (IReadOnlyDictionary<EdgeKey, int> SpawnWalls, IReadOnlyDictionary<EdgeKey, EdgeKind> PlacedEdges) BuildWalls(FineLayout layout, LayoutPlan plan,
        IReadOnlyDictionary<EdgeKey, EdgeKind> visibleEdges, Dictionary<EdgeKey, EdgeKind> closetEdges, HashSet<Cell> closetCells, ScenePlanner scenes, SitePlan sitePlan)
    {
        var spawnWalls = BuildBasement(_layoutRng, _map, layout, visibleEdges, _contentRng, closetEdges, closetCells, sitePlan.Holes.Keys.ToHashSet(), scenes.GetHoleSites(sitePlan),
            plan.Gate == GateKind.LockedDoors, _model.GetWallClearance(WallSet.Basement));
        return (spawnWalls, LevelExtractor.ReadBasementEdges(layout.Lattice, _map.Sprites, outdoor: false));
    }
}
