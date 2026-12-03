using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Core;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents a planner of the route walked by a player through a level.
/// </summary>
public sealed class RoutePlanner
{
    private const float NearestCellReach = 96;
    private const float HiddenOffset = 30;
    private const float StartReach = 60;
    private const float PowerTrapReach = 10;
    private const float SightMargin = 12;
    private const float ProximityReach = 40;

    private static readonly KnownObject[] StartIds = [KnownObject.PlayerLegs, KnownObject.FemalePlayerLegs, KnownObject.Cursor];

    private readonly WalkGrid _grid;
    private readonly PathSearch _search;
    private readonly MapResourceBuilder _file;
    private readonly LevelScriptSummary _script;
    private readonly GameLevel? _level;
    private readonly bool[] _isInPool;
    private readonly List<CellDistance> _candidates = [];
    private readonly List<CollectedElement> _elements = [];
    private readonly List<PlannedObjective> _todo = [];
    private readonly List<RouteObjective> _stops = [];
    private readonly List<RouteLeg> _legs = [];
    private readonly List<int> _routeCells = [];
    private readonly List<float> _routeArcs = [0];
    private readonly List<Vector2> _path = [];
    private ClosedGates _relaxed;
    private bool _doorsLocked;
    private bool _fencesUp;
    private bool _breakableWallsClosed = true;
    private bool _destructiblesClosed = true;
    private bool _isDestructiblesRelaxedForNow;
    private bool _isBreakableWallsRelaxedForNow;
    private int _blackoutCell = -1;
    private int _current;
    private int _carried;
    private float _arc;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoutePlanner"/> class.
    /// </summary>
    /// <param name="grid">The walk grid of the level.</param>
    /// <param name="search">The path search that walks the grid.</param>
    /// <param name="file">The map loaded by the level.</param>
    /// <param name="script">The summary of the level's script.</param>
    /// <param name="level">The level, or <see langword="null"/> for a map outside the campaign.</param>
    public RoutePlanner(WalkGrid grid, PathSearch search, MapResourceBuilder file, LevelScriptSummary script, GameLevel? level)
    {
        _grid = grid;
        _search = search;
        _file = file;
        _script = script;
        _level = level;
        _isInPool = new bool[grid.Count];
    }

    private ReadOnlySpan<Vector2> PathSpan => CollectionsMarshal.AsSpan(_path);

    /// <summary>
    /// Attempts to plan the route.
    /// </summary>
    /// <param name="analysis">The planned route when the start and at least one objective exist; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the route was planned; otherwise, <see langword="false"/>.</returns>
    public bool TryPlan([NotNullWhen(true)] out RouteAnalysis? analysis)
    {
        analysis = null;
        var start = FindStart();
        int startCell = start is null ? -1 : _grid.FindPassableCell(start.Position.AsVector2(), StartReach, ClosedGates.None);

        if (startCell < 0)
            return false;

        _search.SearchFrom(startCell, ClosedGates.None);

        foreach (int cell in _search.Reached)
        {
            _isInPool[cell] = true;
        }

        CollectElements();
        _todo.AddRange(CollectObjectives());

        if (_todo.Count == 0)
            return false;

        SetUpGates();
        _current = startCell;
        _routeCells.Add(startCell);

        while (_todo.Count > 0 && TakeLeg())
        {
        }

        analysis = CreateAnalysis(start!.Position.AsVector2());
        return true;
    }

    private static float GetReach(ObjectiveKind kind) => kind switch
    {
        ObjectiveKind.DynamiteSite or ObjectiveKind.Breaker or ObjectiveKind.Dynamite => 40,
        ObjectiveKind.Generator => 250,
        ObjectiveKind.Boss or ObjectiveKind.Monsters or ObjectiveKind.Spawned => 350,
        _ => 0
    };

    private static float[] MeasureArcs(ReadOnlySpan<Vector2> path)
    {
        float[] arcs = new float[path.Length];

        for (int index = 1; index < path.Length; index++)
        {
            arcs[index] = arcs[index - 1] + Vector2.Distance(path[index], path[index - 1]);
        }

        return arcs;
    }

    private static int FindHit(ReadOnlySpan<Vector2> path, PlannedObjective objective)
    {
        float reachSquared = objective.Reach * objective.Reach;

        for (int index = 0; index < path.Length; index++)
        {
            if (index % 2 != 0 && index != path.Length - 1)
                continue;

            foreach (var point in objective.Points)
            {
                if (Vector2.DistanceSquared(path[index], new Vector2(point.X, point.Y)) <= reachSquared)
                    return index;
            }
        }

        return -1;
    }

    private MergedMapSprite? FindStart()
    {
        foreach (var id in StartIds)
        {
            var start = _file.Sprites.FirstOrDefault(sprite => sprite.Id == id);

            if (start is not null)
                return start;
        }

        return null;
    }

    private void SetUpGates()
    {
        bool hasDoors = _file.Sprites.Any(sprite => sprite.Id is KnownObject.SmallDoor or KnownObject.DoubleDoor);
        var liveGates = _grid.ClosedGates;
        _doorsLocked = hasDoors && liveGates.HasFlag(ClosedGates.Doors);
        _fencesUp = liveGates.HasFlag(ClosedGates.Fences);

        if (_script.Blackout is not null && hasDoors)
        {
            _blackoutCell = FindNearestPoolCell(_script.Blackout.Value.Center);
        }
    }

    private ClosedGates GetClosedGates() =>
        (_breakableWallsClosed ? ClosedGates.BreakableWalls : 0) | (_destructiblesClosed ? ClosedGates.Destructibles : 0) | (_doorsLocked ? ClosedGates.Doors : 0) | (_fencesUp ? ClosedGates.Fences : 0);

    private bool TakeLeg()
    {
        var closed = GetClosedGates();
        _search.SearchFrom(_current, closed);

        if (_todo.All(objective => objective.Kind != ObjectiveKind.DynamiteSite))
        {
            _todo.RemoveAll(objective => objective.Kind == ObjectiveKind.Dynamite);
        }

        if (_todo.Count == 0)
            return false;

        var reachable = FindReachable();

        if (reachable.Count == 0)
            return RelaxNextGate();

        var next = ChooseNext(reachable);
        _search.TryGetPath(next.Stand, _path);
        bool isCut = CutAtBlackout();
        RestoreUnusedGates();
        float[] arcs = MeasureArcs(PathSpan);
        var phase = _doorsLocked ? RoutePhase.DoorsLocked : _fencesUp ? RoutePhase.FencesUp : RoutePhase.Free;
        var relaxed = _relaxed;
        LockDoorsAtBlackout();
        CompletePassedObjectives(next, arcs);

        for (int index = 1; index < _path.Count; index++)
        {
            _routeCells.Add(_grid.GetCell(_path[index]));
            _routeArcs.Add(_arc + arcs[index]);
        }

        float legPixels = arcs[^1];
        _search.SimplifyPath(_path, closed);
        _legs.Add(new RouteLeg(phase, _path.ToArray(), legPixels, relaxed));
        _arc += legPixels;
        if (isCut)
        {
            _current = _grid.GetCell(_path[^1]);
            return true;
        }

        _current = next.Stand;
        CompleteObjective(next, _arc);

        return next.Kind != ObjectiveKind.Exit;
    }

    private bool CutAtBlackout()
    {
        if (_blackoutCell < 0 || _doorsLocked)
            return false;

        var area = _script.Blackout!.Value;
        var center = area.Center.ToVector2();
        int entered = _path.FindIndex(point => Vector2.DistanceSquared(point, center) <= area.Radius * area.Radius);

        if (entered < 0 || entered == _path.Count - 1 || !CrossesGate(PathSpan[entered..], ClosedGates.Doors))
            return false;

        _path.RemoveRange(entered + 1, _path.Count - entered - 1);
        return true;
    }

    private List<PlannedObjective> FindReachable()
    {
        foreach (var objective in _todo)
        {
            objective.Stand = FindStandCell(objective);
        }

        var reachable = _todo.Where(objective => objective.Stand >= 0 && (objective.Kind != ObjectiveKind.DynamiteSite || _carried > 0) && IsOpened(objective)).ToList();

        if (reachable.Any(objective => objective.Kind != ObjectiveKind.Exit))
        {
            reachable.RemoveAll(objective => objective.Kind == ObjectiveKind.Exit);
        }

        return reachable;
    }

    private bool RelaxNextGate()
    {
        if (_destructiblesClosed)
        {
            _destructiblesClosed = false;
            _isDestructiblesRelaxedForNow = true;
            _relaxed |= ClosedGates.Destructibles;
        }
        else if (_breakableWallsClosed)
        {
            _breakableWallsClosed = false;
            _isBreakableWallsRelaxedForNow = true;
            _relaxed |= ClosedGates.BreakableWalls;
        }
        else if (_doorsLocked || _fencesUp)
        {
            _relaxed |= (_doorsLocked ? ClosedGates.Doors : 0) | (_fencesUp ? ClosedGates.Fences : 0);
            _doorsLocked = false;
            _fencesUp = false;
        }
        else
        {
            return false;
        }

        return true;
    }

    private PlannedObjective ChooseNext(List<PlannedObjective> reachable)
    {
        bool isGating = _todo.Any(objective => objective.Kind is not (ObjectiveKind.Breaker or ObjectiveKind.Generator or ObjectiveKind.Exit) && objective.Stand < 0);
        var keys = isGating ? reachable.Where(objective => _doorsLocked && objective.Kind == ObjectiveKind.Breaker || _fencesUp && objective.Kind == ObjectiveKind.Generator).ToList() : [];
        var pool = keys.Count > 0 ? keys : reachable;
        var next = pool[0];

        foreach (var objective in pool)
        {
            if (_search.GetSteps(objective.Stand) < _search.GetSteps(next.Stand))
            {
                next = objective;
            }
        }

        return next;
    }

    private void RestoreUnusedGates()
    {
        if (_isDestructiblesRelaxedForNow && !CrossesGate(PathSpan, ClosedGates.Destructibles))
        {
            _destructiblesClosed = true;
            _relaxed &= ~ClosedGates.Destructibles;
        }

        if (_isBreakableWallsRelaxedForNow && !CrossesGate(PathSpan, ClosedGates.BreakableWalls))
        {
            _breakableWallsClosed = true;
            _relaxed &= ~ClosedGates.BreakableWalls;
        }

        _isDestructiblesRelaxedForNow = false;
        _isBreakableWallsRelaxedForNow = false;
    }

    private void LockDoorsAtBlackout()
    {
        if (_blackoutCell < 0 || _doorsLocked)
            return;

        var area = _script.Blackout!.Value;
        var center = area.Center.ToVector2();

        if (_path.Any(point => Vector2.DistanceSquared(point, center) <= area.Radius * area.Radius))
        {
            _doorsLocked = true;
            _blackoutCell = -1;
            _stops.Add(new RouteObjective(ObjectiveKind.Blackout, center, _arc, area.Radius));
        }
    }

    private void CompletePassedObjectives(PlannedObjective next, float[] arcs)
    {
        var passed = new List<PlannedObjective>();

        foreach (var objective in _todo)
        {
            if (objective == next || objective.Kind == ObjectiveKind.Exit)
                continue;

            objective.Hit = FindHit(PathSpan, objective);
            bool isReachNeeded = objective.Kind is ObjectiveKind.DynamiteSite or ObjectiveKind.Breaker or ObjectiveKind.Generator or ObjectiveKind.Dynamite;

            if (objective.Hit >= 0 && (!isReachNeeded || objective.Stand >= 0))
            {
                passed.Add(objective);
            }
        }

        foreach (var objective in passed.OrderBy(objective => objective.Hit))
        {
            if (IsOpened(objective) && (objective.Kind != ObjectiveKind.DynamiteSite || _carried > 0))
            {
                CompleteObjective(objective, _arc + arcs[objective.Hit]);
            }
        }
    }

    private void CompleteObjective(PlannedObjective objective, float arc)
    {
        _carried += objective.Kind == ObjectiveKind.DynamiteSite ? -1 : objective.Kind == ObjectiveKind.Dynamite ? 1 : 0;
        _todo.Remove(objective);
        _stops.Add(new RouteObjective(objective.Kind, objective.Position, arc));
        _doorsLocked &= objective.Kind != ObjectiveKind.Breaker;
        _fencesUp &= objective.Kind != ObjectiveKind.Generator;
    }

    private RouteAnalysis CreateAnalysis(Vector2 start)
    {
        float total = Math.Max(1, _arc);
        _search.SearchFrom(CollectionsMarshal.AsSpan(_routeCells), ClosedGates.None);
        var elements = new List<RouteElement>(_elements.Count);

        foreach (var element in _elements)
        {
            var position = element.Sprite.Position.AsVector2();
            float progress = _search.GetSteps(element.Cell) >= 0 ? _routeArcs[_search.GetOrigin(element.Cell)] / total : 0;
            bool isHidden = Vector2.Distance(_grid.GetCenter(element.Cell), position) > HiddenOffset;
            var item = element.Kind == ElementKind.Crate ? CratePayload.GetItem(element.Sprite.Payload.Span) : element.Sprite.Id;
            elements.Add(new RouteElement(element.Kind, element.Sprite.Id, Vector2.Round(position), MathF.Round(progress, 3), isHidden, item, element.Program?.Trigger));
        }

        return new RouteAnalysis
        {
            Level = _level,
            ShouldClearMonsters = _script.ShouldClearMonsters,
            Exit = _script.Exit,
            Start = start,
            Objectives = _stops.Select(stop => stop with { Progress = MathF.Round(stop.Progress / total, 3) }).ToArray(),
            Unreached = _todo.Select(objective => new RouteObjective(objective.Kind, objective.Position, 0)).ToArray(),
            Legs = _legs,
            Elements = elements
        };
    }

    private bool IsOpened(PlannedObjective objective) => objective.Need is null || !_todo.Contains(objective.Need);

    private bool CrossesGate(ReadOnlySpan<Vector2> path, ClosedGates gate)
    {
        for (int index = 1; index < path.Length; index++)
        {
            if (_grid.CrossesGate(path[index - 1], path[index], gate))
                return true;
        }

        return false;
    }

    private int FindStandCell(PlannedObjective objective)
    {
        var position = objective.Position;
        bool isProximity = objective.Reach <= ProximityReach || objective.Kind == ObjectiveKind.Exit;
        float radius = isProximity ? objective.Reach : MathF.Min(objective.Reach, NearestCellReach);
        int centerColumn = (int)MathF.Round(position.X / WalkGrid.CellSize);
        int centerRow = (int)MathF.Round(position.Y / WalkGrid.CellSize);
        int reach = (int)(radius / WalkGrid.CellSize) + 1;
        int best = -1;
        int fewest = int.MaxValue;

        for (int row = Math.Max(0, centerRow - reach); row <= Math.Min(_grid.Rows - 1, centerRow + reach); row++)
        {
            for (int column = Math.Max(0, centerColumn - reach); column <= Math.Min(_grid.Columns - 1, centerColumn + reach); column++)
            {
                int cell = row * _grid.Columns + column;
                int steps = _search.GetSteps(cell);

                if (steps < 0 || steps >= fewest || Vector2.DistanceSquared(_grid.GetCenter(cell), position) > radius * radius)
                    continue;

                if (isProximity || _grid.HasClearLine(_grid.GetCenter(cell), position, ClosedGates.None, SightMargin))
                {
                    best = cell;
                    fewest = steps;
                }
            }
        }

        return best >= 0 || isProximity || _search.GetSteps(objective.Cell) < 0 ? best : objective.Cell;
    }

    private int FindNearestPoolCell(Point point) => FindNearestPoolCell(new Vector2(point.X, point.Y));

    private int FindNearestPoolCell(Vector2 point)
    {
        int cell = _grid.GetCell(point);

        if (cell >= 0 && _isInPool[cell])
            return cell;

        int centerColumn = (int)MathF.Round(point.X / WalkGrid.CellSize);
        int centerRow = (int)MathF.Round(point.Y / WalkGrid.CellSize);
        int reach = (int)(NearestCellReach / WalkGrid.CellSize);
        _candidates.Clear();

        for (int row = Math.Max(0, centerRow - reach); row <= Math.Min(_grid.Rows - 1, centerRow + reach); row++)
        {
            for (int column = Math.Max(0, centerColumn - reach); column <= Math.Min(_grid.Columns - 1, centerColumn + reach); column++)
            {
                int candidate = row * _grid.Columns + column;
                float distance = _isInPool[candidate] ? Vector2.DistanceSquared(_grid.GetCenter(candidate), point) : float.MaxValue;

                if (distance <= NearestCellReach * NearestCellReach)
                {
                    _candidates.Add(new CellDistance(distance, candidate));
                }
            }
        }

        _candidates.Sort();

        foreach (var candidate in _candidates)
        {
            if (_grid.HasClearLine(_grid.GetCenter(candidate.Cell), point, ClosedGates.None, SightMargin))
                return candidate.Cell;
        }

        return _candidates.Count > 0 ? _candidates[0].Cell : -1;
    }

    private void CollectElements()
    {
        foreach (var sprite in _file.Sprites)
        {
            var id = sprite.Id;
            SpawnerProgram? program = null;
            ElementKind? kind = id switch
            {
                _ when KnownObject.ObjectiveMonsters.Contains(id) => ElementKind.Monster,
                _ when KnownObject.Bosses.Contains(id) => ElementKind.Boss,
                KnownObject.Spawner => (program = SpawnerProgram.Parse(sprite.Payload.Span)) is not null && program.Monsters.Any() ? ElementKind.Spawner : null,
                _ when id.IsEndlessGenerator => ElementKind.EndlessGenerator,
                KnownObject.TeleportPad => ElementKind.TeleportPad,
                KnownObject.DynamiteSite => ElementKind.DynamiteSite,
                KnownObject.BreakerOff => ElementKind.Breaker,
                KnownObject.Generator => ElementKind.Generator,
                KnownObject.Fence => ElementKind.Fence,
                KnownObject.MountedCannon => ElementKind.MountedCannon,
                KnownObject.BreakableWall => ElementKind.SecretWall,
                KnownObject.SpawnWallSlash or KnownObject.SpawnWallBack => ElementKind.SpawnWall,
                KnownObject.SmallMonsterHole or KnownObject.BigMonsterHole => ElementKind.MonsterHole,
                KnownObject.Crate => ElementKind.Crate,
                _ when id.PickupCategory is not null => ElementKind.Pickup,
                _ => null
            };

            int cell = kind is null ? -1 : FindNearestPoolCell(sprite.Position.AsVector2());

            if (cell >= 0)
            {
                _elements.Add(new CollectedElement(kind!.Value, sprite, cell, program));
            }
        }

        for (int index = 0; index < _elements.Count; index++)
        {
            var element = _elements[index];

            if (element.Kind == ElementKind.SecretWall && _elements.Any(hole => hole.Sprite.Id == KnownObject.SmallMonsterHole &&
                Math.Abs(hole.Sprite.Position.X - element.Sprite.Position.X) + Math.Abs(hole.Sprite.Position.Y - element.Sprite.Position.Y) < PowerTrapReach))
            {
                _elements[index] = element with { Kind = ElementKind.PowerTrap };
            }
        }
    }

    private List<PlannedObjective> CollectObjectives()
    {
        var objectives = new List<PlannedObjective>();

        foreach (var (kind, sprite, cell, program) in _elements)
        {
            var position = sprite.Position.AsVector2();
            ObjectiveKind? objectiveKind = kind switch
            {
                ElementKind.DynamiteSite => ObjectiveKind.DynamiteSite,
                ElementKind.Breaker => ObjectiveKind.Breaker,
                ElementKind.Generator => ObjectiveKind.Generator,
                ElementKind.Boss => ObjectiveKind.Boss,
                ElementKind.Monster => ObjectiveKind.Monsters,
                _ => null
            };

            if (objectiveKind is not null && kind != ElementKind.Monster)
            {
                objectives.Add(new PlannedObjective { Kind = objectiveKind.Value, Cell = cell, Position = Vector2.Round(position) });
            }
            else if (kind == ElementKind.Spawner)
            {
                AddSpawnerObjectives(objectives, sprite, program!);
            }
        }

        foreach (var (kind, sprite, cell, _) in _elements)
        {
            var position = sprite.Position.AsVector2();

            if (kind == ElementKind.Monster)
            {
                objectives.Add(new PlannedObjective { Kind = ObjectiveKind.Monsters, Cell = cell, Position = Vector2.Round(position) });
            }
            else if (kind == ElementKind.Pickup && sprite.Id.PickupCategory == ItemCategory.Dynamite
                || kind == ElementKind.Crate && CratePayload.GetItem(sprite.Payload.Span).PickupCategory == ItemCategory.Dynamite)
            {
                objectives.Add(new PlannedObjective { Kind = ObjectiveKind.Dynamite, Cell = cell, Position = Vector2.Round(position) });
            }
        }

        if (_script.Exit is not null)
        {
            var exit = _script.Exit.Value;
            int exitCell = FindNearestPoolCell(exit.Center);

            if (exitCell >= 0)
            {
                objectives.Add(new PlannedObjective { Kind = ObjectiveKind.Exit, Cell = exitCell, Position = exit.Center.ToVector2(), Reach = exit.Radius });
            }
        }

        foreach (var objective in objectives)
        {
            if (objective.Reach == 0)
            {
                objective.Reach = GetReach(objective.Kind);
            }

            if (objective.Points.Count == 0)
            {
                objective.Points.Add(new PointF(objective.Position));
            }
        }

        return objectives;
    }

    private void AddSpawnerObjectives(List<PlannedObjective> objectives, MergedMapSprite sprite, SpawnerProgram program)
    {
        PlannedObjective? trigger = null;

        if (program.Trigger is not null)
        {
            var area = program.Trigger.Value;
            int triggerCell = FindNearestPoolCell(area.Center);

            if (triggerCell >= 0)
            {
                trigger = new PlannedObjective { Kind = ObjectiveKind.Trigger, Cell = triggerCell, Position = area.Center.ToVector2(), Reach = area.Radius };
                objectives.Add(trigger);
            }
        }

        var points = new List<PointF> { new(MathF.Round(sprite.Position.X), MathF.Round(sprite.Position.Y)) };
        points.AddRange(program.Waypoints.Select(waypoint => new PointF(waypoint.X, waypoint.Y)));

        for (int index = points.Count - 1; index >= 0; index--)
        {
            int cell = FindNearestPoolCell(new Vector2(points[index].X, points[index].Y));

            if (cell < 0)
                continue;

            objectives.Add(new PlannedObjective { Kind = ObjectiveKind.Spawned, Cell = cell, Position = Vector2.Round(points[index].ToVector2()), Points = points, Need = trigger });

            break;
        }
    }
}
