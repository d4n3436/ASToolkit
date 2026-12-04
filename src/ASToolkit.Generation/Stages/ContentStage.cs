using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    public const float BudgetLow = 0.9f;
    public const float BudgetSpread = 0.2f;
    private readonly Level _level;
    private readonly StructureBuilder _structure;
    private readonly LevelBrief _brief;
    private readonly StyleModel _model;
    private readonly ObjectTable _objects;
    private readonly List<Point> _pileCells = [];
    private readonly List<Vector2> _laid = [];
    private readonly Random _rng;
    private readonly LevelScript _script;
    private readonly Dictionary<int, Point[]> _roomCells;
    private readonly FightPlanner _planner;
    private readonly Placer _placer;
    private readonly Occupancy _occupancy;
    private readonly Point _start;

    public ContentStage(Level level, StructureBuilder structure, LevelBrief brief, StyleModel model, ObjectTable objects, Random rng)
    {
        _level = level;
        _structure = structure;
        _brief = brief;
        _model = model;
        _objects = objects;
        _rng = rng;
        _script = new LevelScript { MusicLines = LevelScriptWriter.GetMusicLines(brief.Number, false) };
        structure.PrepareStructure();
        _start = structure.PlayerCell;
        _roomCells = structure.Cells
            .Where(pair => pair.Value >= 0)
            .GroupBy(pair => pair.Value)
            .ToDictionary(group => group.Key, group => group.Select(pair => pair.Key).OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray());

        Budget = CreateBudget(level.Rooms.Sum(room => room.Cells.Count) * structure.Grid.UnitPixels);
        var relations = model.Relations;
        var wallSet = brief.WallSet;
        _occupancy = new Occupancy(structure, objects, _start, relations, wallSet,
            new DoorClearance(relations.GetDoorClearance(wallSet, BlockingClass.Solid), relations.GetDoorClearance(wallSet, BlockingClass.Hittable)), model.GetWallClearance(wallSet));

        _placer = new Placer(_occupancy, structure.Writer, rng);
        _flow = new Flow(level, structure.Grid, _roomCells, rng, structure.Grid.GetCenter(_start));
        _planner = new FightPlanner(model.Encounters, objects, level, _flow, _roomCells, brief, rng, _occupancy, structure);
        PlanSites();
    }

    public LevelBudget Budget { get; }

    public int PlannedHitPoints => Fights.Sum(fight => fight.HitPoints);

    public IReadOnlyList<PlannedFight> Fights { get; private set; } = [];

    public LevelScript Build()
    {
        _occupancy.IndexWalls();
        _occupancy.Taken.UnionWith(GetKeepClear());
        _occupancy.ReserveCells(_occupancy.Taken);
        foreach (var gate in _structure.Writer.Sprites.Where(sprite => sprite.Id == KnownObject.FenceEmitter))
        {
            _occupancy.KeepClear(gate.Position.AsVector2(), GateClearance);
        }

        foreach (var sprite in _structure.Writer.Sprites.Where(sprite => sprite.Id.Family is not null))
        {
            _occupancy.AddObject(sprite.Id, sprite.Position.AsVector2(), sprite.Position.Z, sprite.Direction);
        }

        var furnisher = CreateFurnisher();
        PlaceBreaker();
        PlaceCannons();
        if (_structure.Grid.IsBasement)
        {
            PlaceSites();
        }
        else
        {
            StandWarehouseSites(furnisher);
        }

        ReserveSiteSpots();
        PlaceCharges();

        Fights = _planner.PlanFights(Budget.TargetHitPoints);
        ReleaseFights(Fights);
        FurnishLevel(furnisher);
        StackEndlessGenerators();
        ReserveSiteSpots();

        PlaceBosses();
        StandFights(Fights);
        PlacePickups();
        PlaceCheckpoint(Fights);
        return _script;
    }

    private LevelBudget CreateBudget(float floorPixels)
    {
        var items = _brief.Pickups.ToDictionary();
        if (_brief.DynamiteSites > 0)
        {
            items[KnownObject.Dynamite] = _brief.DynamiteSites;
        }

        return new LevelBudget(
            (int)(_brief.HitPoints * floorPixels / _brief.FloorPixels * (BudgetLow + BudgetSpread * _rng.NextSingle())),
            items,
            (int)MathF.Round(_brief.DynamiteSites * _model.Encounters.GeneratorsPerSite.GetValueOrDefault(_brief.WallSet)));
    }

    private Room[] GetFightRooms() => _level.Rooms.Where(_planner.IsFightRoom).ToArray();

    private float GetProgress(Room room) => _roomCells[room.Id].Where(_occupancy.Distance.ContainsKey).Select(_occupancy.GetProgress).DefaultIfEmpty(0).Min();

    private Vector2 GetCenter(Point cell) => _structure.Grid.GetCenter(cell);

    private Point[] GetFree(Room room, bool isInner = false) => _occupancy.ListFreeCells(_roomCells[room.Id], room.Id, isInner);

    private Point[] GetKeepClear()
    {
        int radius = _structure.Grid.IsBasement ? 1 : 2;
        return _level.Doors
            .Where(door => door.Style is not (DoorStyle.SecretWall or DoorStyle.SpawnWall))
            .SelectMany(door => door.GetEdges())
            .SelectMany(edge => new[] { edge.First, edge.Second })
            .Concat(_structure.FakeDoors.SelectMany(pair => pair.Value ? new[] { pair.Key, pair.Key.MoveAlong(-1) } : [pair.Key]).Select(door => door.IsSlash ? door.Second : door.First))
            .Concat(Enumerable.Range(-radius, 2 * radius + 1).SelectMany(x => Enumerable.Range(-radius, 2 * radius + 1).Select(y => new Point(_start.X + x, _start.Y + y))))
            .Distinct()
            .ToArray();
    }
}
