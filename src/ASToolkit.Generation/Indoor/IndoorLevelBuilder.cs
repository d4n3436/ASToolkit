using System.Drawing;
using System.Numerics;
using ASToolkit.Analysis.Levels;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Buildings;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Content;
using ASToolkit.Generation.Dressing;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Mission;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation.Indoor;

internal abstract class IndoorLevelBuilder : LevelBuilder
{
    protected readonly Random _layoutRng;
    protected readonly Random _contentRng;
    private const float GateClearance = 77;
    private const float SiteClearance = 111;
    private const float BasementSiteClearance = 20;
    private const float GeneratorClearance = 25;
    private const float LaneClearance = 100;
    private const float LaneStep = 40;
    private static readonly Gamma DarkAmbient = new(0x00C0C0C0, 0);
    private readonly LevelBrief _brief;
    private readonly string _template;
    private readonly IReadOnlyList<string> _musicLines;
    private readonly Random _budgetRng;
    private readonly Random _roofRng;
    private readonly Random _fightRng;

    protected IndoorLevelBuilder(ArmyTable armies, StyleModel model, ObjectTable objects, LevelBrief brief, string template, IReadOnlyList<string> musicLines, Random layoutRng,
        Random budgetRng, Random contentRng, Random roofRng, Random fightRng)
        : base(armies, objects, model)
    {
        _brief = brief;
        _template = template;
        _musicLines = musicLines;
        _layoutRng = layoutRng;
        _budgetRng = budgetRng;
        _contentRng = contentRng;
        _roofRng = roofRng;
        _fightRng = fightRng;
    }

    public IndoorLevel? Build(bool canRetry)
    {
        var wallSet = _brief.WallSet;
        var settings = wallSet == WallSet.Basement ? WallSetSettings.Basement : WallSetSettings.Concrete;
        int dynamiteSites = _brief.DynamiteSites;
        var encounterModel = _model.Encounters;
        int spawnClosets = wallSet == WallSet.Basement && _brief.SpawnedShare > 0 ? (int)MathF.Round(_brief.Rooms * encounterModel.ClosetsPerRoom.Value) : 0;
        var builder = new BuildingBuilder(_layoutRng, _model.Footprints);
        var building = builder.Build(new BuildingRequest
        {
            Building = _brief.Building,
            Level = _brief.Level,
            SecondWing = _brief.SecondWing,
            Gate = _brief.GateStyle,
            Rooms = _brief.Rooms,
            FloorPixels = _brief.FloorPixels,
            WarehouseKind = _brief.WarehouseKind,
            MountedCannons = _brief.MountedCannons,
            Style = _model.Style,
            IsIntro = _brief.IsIntro,
            HasSites = dynamiteSites > 0,
            SecretClosets = wallSet == WallSet.Basement ? _brief.SecretClosets : 0,
            SpawnClosets = spawnClosets
        });

        var doors = new DoorStage().Choose(building);
        building = building.DropNecksWithoutDoors(doors.Doors.Keys.ToArray());
        var mission = MissionWriter.Write(doors);
        var plan = new PlanWriter(wallSet, _layoutRng).Write(building, mission);
        var budget = new BudgetPlanner(_model.Encounters).Plan(_budgetRng, _brief, dynamiteSites, plan.Regions.Sum(region => region.Units.Count) * settings.UnitPixels);
        var fights = new FightPlanner(encounterModel, FightRule.For(_model.Style), _objects, plan, _brief, _fightRng).Plan(budget.TargetHitPoints);
        var layoutCounts = builder.Counts
            .Concat(doors.Faults.Select(pair => KeyValuePair.Create(pair.Key.ToString(), pair.Value)))
            .ToDictionary();

        var layout = FineLayout.Build(plan);
        PlaceLattice(layout, wallSet);
        AddFakeDoors(_layoutRng, layout, plan);
        var closetCells = layout.Cells
            .Where(p => plan.Regions[p.Value].Kind is RegionKind.SecretCloset or RegionKind.SpawnCloset)
            .Select(p => p.Key)
            .ToHashSet();

        var floor = layout.Cells.Keys
            .Where(c => !closetCells.Contains(c))
            .ToHashSet();

        var edges = layout.Edges
            .OrderBy(p => p.Key.Axis)
            .ThenBy(p => p.Key.A)
            .ThenBy(p => p.Key.B)
            .ToArray();

        var visibleEdges = edges
            .Where(p => floor.Contains(p.Key.Cells.First) || floor.Contains(p.Key.Cells.Second))
            .ToDictionary();

        var closetEdges = edges
            .Where(p => !visibleEdges.ContainsKey(p.Key) && (closetCells.Contains(p.Key.Cells.First) || closetCells.Contains(p.Key.Cells.Second)))
            .ToDictionary();

        var startRoom = layout.GetRegionCells(plan.Stations[0].Id).ToArray();
        var start = startRoom[startRoom.Length / 2];
        var scenes = new ScenePlanner(_contentRng, _brief, plan, layout, SceneGrammar.Default, _model.GetWallClearance(wallSet), _objects);
        var sitePlan = scenes.PlanSites(budget.DynamiteSites, _model.Economy, start, visibleEdges);
        foreach (var wall in sitePlan.Holes.Keys.SelectMany(GetHoleAlcoveWalls))
        {
            closetEdges.TryAdd(wall, EdgeKind.Wall);
        }

        var (spawnWalls, placedEdges) = BuildWalls(layout, plan, visibleEdges, closetEdges, closetCells, scenes, sitePlan);

        if (plan.Gate == GateKind.Fences)
        {
            foreach (var fence in plan.Links.Where(link => link.Kind == LinkKind.Fence))
            {
                BuildFence(_map, layout.Lattice, fence.Edges, settings.UnitCells);
            }
        }

        BuildRoof(_roofRng, wallSet, layout, floor, _map);
        _map.Source = SpriteSource.Model;

        var breaker = plan.Gate is GateKind.LockedDoors or GateKind.Blackout
            ? ContentPlacer.ChooseBreakerSpot(_layoutRng, plan, layout, placedEdges)
            : null;

        if (breaker is null && plan.Gate is GateKind.LockedDoors or GateKind.Blackout && canRetry)
        {
            return null;
        }

        var keepClear = GetKeepClear(layout, start, settings.UnitCells);
        var occupancy = CreateOccupancy(wallSet, plan, layout, floor, start);
        occupancy.Reserve(keepClear);
        // Hold the panels the structure hangs beside doors against the furniture and content
        foreach (var sprite in _map.Sprites.Where(sprite => sprite.Id.Family is not null))
        {
            occupancy.Add(sprite.Id, new PointF(sprite.Position.X, sprite.Position.Y), sprite.Position.Z);
        }

        bool basement = wallSet == WallSet.Basement;

        // Lay out the cannon and the sites before the decor
        var early = new PlacementContext(_contentRng, _brief, plan, layout, _map, _objects, start, new HashSet<Cell>(), keepClear, occupancy);
        var directions = _model.GetDirections(wallSet);
        var cannon = scenes.PlaceCannon(early, budget);
        scenes.StandBasementSites(_map, sitePlan, budget.EndlessGenerators);
        ReserveSiteSpots(_map, layout, cannon, basement, keepClear, occupancy);
        var requests = scenes.GetRequests(sitePlan, breaker, cannon, _model.Encounters.GeneratorsPerRoom.Value);
        var (decor, blocked) = Dress(_contentRng, wallSet, plan, layout, _map, occupancy, keepClear, requests);
        foreach (var piece in decor)
        {
            (float x, float y) = layout.Lattice.ToWorld(piece.U, piece.V);
            _map.Add(piece.Id, x, y, piece.Z, piece.Direction, piece.Payload, unique: false, source: SpriteSource.Model);
        }

        StackGenerators(scenes, budget);

        ReserveSiteSpots(_map, layout, cannon, basement, keepClear, occupancy);

        var context = new PlacementContext(_contentRng, _brief, plan, layout, _map, _objects, start, blocked.Keys.ToHashSet(), keepClear, occupancy);
        var player = startRoom
            .Where(c => !blocked.ContainsKey(c) && !layout.IsWalled(c))
            .OrderBy(c => Math.Abs(c.U - start.U) + Math.Abs(c.V - start.V))
            .FirstOrDefault(c => !context.IsInWall(layout.Lattice.GetCenter(c), 20), start);

        (float px, float py) = layout.Lattice.GetCenter(player);

        _map.Add(KnownObject.PlayerLegs, px, py, 0, 96);
        context.Taken.Add(player);

        var script = new LevelScript
        {
            MusicLines = _musicLines
        };

        ContentPlacer.Place(context, budget, _contentRng.NextSingle() < _model.Economy.CheckpointShare.Value, _brief.GateStyle == LevelStyle.Blackout, script, breaker,
            placedEdges, spawnWalls, directions, _model, fights);

        return new IndoorLevel(_map.ToMap(new Vector2(Math.Max(0, px - 400), Math.Max(0, py - 300)), _brief.GateStyle == LevelStyle.LockedDoors ? DarkAmbient : default), script, _map.GetProvenance(),
            plan, layout, budget, fights, layoutCounts);
    }

    protected abstract (IReadOnlyDictionary<EdgeKey, int> SpawnWalls, IReadOnlyDictionary<EdgeKey, EdgeKind> PlacedEdges) BuildWalls(FineLayout layout, LayoutPlan plan,
        IReadOnlyDictionary<EdgeKey, EdgeKind> visibleEdges, Dictionary<EdgeKey, EdgeKind> closetEdges, HashSet<Cell> closetCells, ScenePlanner scenes, SitePlan sitePlan);

    protected virtual void StackGenerators(ScenePlanner scenes, LevelBudget budget)
    {
    }

    // Keep the floor clear around every site and pad, and along the line from the cannon to its kill zone
    private static void ReserveSiteSpots(MapBuilder map, FineLayout layout, PlacedCannon? cannon, bool basement, HashSet<Cell> keepClear, LevelOccupancy occupancy)
    {
        var spots = GetSiteSpots(map, cannon, basement ? BasementSiteClearance : SiteClearance);
        var own = spots.Select(spot => layout.Lattice.GetCell(spot.Center)).ToArray();
        keepClear.UnionWith(layout.Cells.Keys.Where(cell => spots.Any(spot => IsWithin(layout.Lattice, cell, spot))).Concat(own));
        occupancy.Reserve(own);
        foreach ((var center, float reach) in spots)
        {
            occupancy.KeepClear(center, reach);
        }

        foreach (var site in map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite))
        {
            occupancy.Add(site.Id, new PointF(site.Position.X, site.Position.Y), site.Position.Z);
        }
    }

    private static List<(PointF Center, float Reach)> GetSiteSpots(MapBuilder map, PlacedCannon? cannon, float clearance)
    {
        var spots = map.Sprites
            .Where(sprite => sprite.Id is KnownObject.DynamiteSite or KnownObject.TeleportPad or KnownObject.Generator)
            .Select(sprite => (Center: new PointF(sprite.Position.X, sprite.Position.Y), Reach: sprite.Id == KnownObject.Generator ? GeneratorClearance : clearance))
            .ToList();

        if (cannon is null)
            return spots;
        
        var from = cannon.Point;
        var to = cannon.Far;
        int steps = (int)(MathF.Sqrt(MathF.Pow(to.X - from.X, 2) + MathF.Pow(to.Y - from.Y, 2)) / LaneStep);
        for (int step = 0; step <= steps; step++)
        {
            float t = step / (float)Math.Max(1, steps);
            spots.Add((new PointF(from.X + t * (to.X - from.X), from.Y + t * (to.Y - from.Y)), LaneClearance));
        }

        return spots;
    }

    private static bool IsWithin(Lattice lattice, Cell cell, (PointF Center, float Reach) spot)
    {
        (float x, float y) = lattice.GetCenter(cell);
        return (x - spot.Center.X) * (x - spot.Center.X) + (y - spot.Center.Y) * (y - spot.Center.Y) <= spot.Reach * spot.Reach;
    }

    // Keep clear the cells on both sides of every doorway, as close as the originals stand furniture to one, and also the cell in front of each fake door and a square around the start
    private static HashSet<Cell> GetKeepClear(FineLayout layout, Cell start, int unitCells)
    {
        var keep = layout.LinkEdges.SelectMany(edges => edges).SelectMany(edge => new[] { edge.Cells.First, edge.Cells.Second }).ToHashSet();
        foreach ((var edge, bool isDouble) in layout.FakeDoors)
        {
            var doors = isDouble ? new[] { edge, GetPreviousEdge(edge) } : [edge];
            foreach (var door in doors)
            {
                keep.Add(door.Axis == 'v' ? door.Cells.Second : door.Cells.First);
            }
        }

        int radius = unitCells == 1 ? 1 : 2;
        for (int i = -radius; i <= radius; i++)
        {
            for (int innerIndex = -radius; innerIndex <= radius; innerIndex++)
            {
                keep.Add(new Cell(start.U + i, start.V + innerIndex));
            }
        }

        return keep;
    }

    private (DecorObject[] Decor, Dictionary<Cell, int> Blocked) Dress(Random rng, WallSet wallSet, LayoutPlan plan, FineLayout layout, MapBuilder map,
        LevelOccupancy occupancy, HashSet<Cell> keepClear, IReadOnlyList<SceneRequest> scenes)
    {
        var clear = new HashSet<Cell>(keepClear);
        foreach (var gate in map.Sprites.Where(sprite => sprite.Id == KnownObject.FenceEmitter))
        {
            occupancy.KeepClear(new PointF(gate.Position.X, gate.Position.Y), GateClearance);
        }

        occupancy.Reserve(clear);

        // Give the set pieces, furniture and gore their own random source
        bool rubble = wallSet == WallSet.Basement && rng.NextSingle() < SceneGrammar.Default.RubbleShare;
        var placed = new SceneFurnisher(FurnitureGrammar.For(_model.Style, wallSet), _objects, _model.Style, new Random(rng.Next()), layout, occupancy, clear, wallSet, _model.GetWallClearance(wallSet), rubble)
            .Furnish(plan, scenes)
            .ToArray();

        var blocked = new Dictionary<Cell, int>();
        foreach (var piece in placed)
        {
            (float x, float y) = layout.Lattice.ToWorld(piece.U, piece.V);
            foreach (var cell in CollisionBox.GetFootprint(layout.Lattice, _objects, piece.Id, x, y))
            {
                blocked[cell] = blocked.GetValueOrDefault(cell) + 1;
            }
        }

        return (placed, blocked);
    }

    private LevelOccupancy CreateOccupancy(WallSet wallSet, LayoutPlan plan, FineLayout layout, IReadOnlySet<Cell> floor, Cell start)
    {
        var lattice = layout.Lattice;
        var doorways = layout.GetDoorwaySpans(plan);

        var clearances = new Dictionary<BlockingClass, float>();
        foreach (var blocking in new[] { BlockingClass.Solid, BlockingClass.Hittable })
        {
            float? clearance = _model.Relations.GetDoorClearance(wallSet, blocking);
            if (clearance is not null)
            {
                clearances[blocking] = clearance.Value;
            }
        }

        return new LevelOccupancy(_objects, lattice, floor, layout.Edges, start, doorways, clearances,
            (id, other, raised) => _model.Relations.GetSpacing(wallSet, id, other, raised), _model.GetWallClearance(wallSet));
    }

}
