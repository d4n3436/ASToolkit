using System.Collections.ObjectModel;
using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Structure;
using EdgeKind = ASToolkit.Generation.Model.EdgeKind;

namespace ASToolkit.Generation.Exterior;

internal abstract partial class ExteriorBuilder
{
    protected void LayBuilding(Building building)
    {
        var grid = _grid with { Origin = _grid.ToWorld(new Vector2(building.Shift, 0)) };
        var outline = Sides.SelectMany(side => GetFaces(building.Cells, side)).ToArray();
        var edges = outline.ToDictionary(edge => edge, edge => edge == building.Breach ? EdgeKind.SecretWall : edge == building.Spawn ? EdgeKind.SpawnWall : EdgeKind.Wall);
        foreach (var door in building.Doors.Where(door => door.IsDouble))
        {
            edges[door.Edge.MoveAlong(-1)] = EdgeKind.DoubleDoorEnd;
        }

        var cells = building.Cells.ToArray();
        var jambs = building.Doors
            .SelectMany(door => door.Edge.Axis == EdgeAxis.V
                ? new[] { door.Edge.At with { X = door.Edge.At.X - (door.IsDouble ? 2 : 1) }, door.Edge.At with { X = door.Edge.At.X + 2 } }
                : [door.Edge.At with { Y = door.Edge.At.Y - (door.IsDouble ? 2 : 1) }, door.Edge.At with { Y = door.Edge.At.Y + 2 }])
            .Distinct()
            .ToArray();

        _structure.LayExterior(grid, edges, building.Doors.ToDictionary(door => door.Edge, door => door.IsDouble), cells, jambs, building.Finish, building.BaseZ);
        var plain = outline.ToDictionary(edge => edge, _ => EdgeKind.Wall);
        for (int storey = 1; storey < building.Storeys; storey++)
        {
            _structure.LayExterior(grid, plain, ReadOnlyDictionary<GridEdge, bool>.Empty, cells, jambs, building.Finish, storey * StoreyHeight);
        }

        foreach ((var edge, int index) in _structure.SpawnWalls)
        {
            LaySpawner(grid, edge, index);
        }

        _structure.SpawnWalls.Clear();
        var finish = building.Finish;
        if (finish.Window is not null)
            LayWindows(grid, building, finish.Window.Value);

        float step = finish.RoofStep, inset = step / 2 + 0.25f, back = step / 2 - 0.25f;
        foreach (var spot in building.Rects.Where(_ => step > 0).SelectMany(rect => GetRoofSpots(rect, step, inset, back)))
        {
            _map.Add(finish.Roof, grid.ToWorld(spot.ToVector2()), building.RoofZ, _rng.NextAngle(), false);
        }
    }

    protected Occupancy CreateOccupancy(IEnumerable<Point> floor, Point start, IEnumerable<FencePiece> fence)
    {
        var walls = _buildings
            .SelectMany(building => Sides.SelectMany(side => GetFaces(building.Cells, side)))
            .Concat(fence.SelectMany(piece => piece.Side is Side.SouthWest or Side.NorthEast
                ? new[] { new GridEdge(EdgeAxis.U, new Point(piece.Line, piece.Start)), new GridEdge(EdgeAxis.U, new Point(piece.Line, piece.Start + 1)) }
                : [new GridEdge(EdgeAxis.V, new Point(piece.Start, piece.Line)), new GridEdge(EdgeAxis.V, new Point(piece.Start + 1, piece.Line))]))
            .Distinct()
            .ToArray();

        _structure.Adopt(_grid, floor, walls.ToDictionary(edge => edge, _ => EdgeKind.Wall));
        var occupancy = new Occupancy(_structure, _objects, start, _model.Relations, WallSet.Outdoor, default, _model.GetWallClearance(WallSet.Outdoor));
        occupancy.ReserveCells(_reserved);
        return occupancy;
    }

    protected void PlaceScenes(Occupancy occupancy, IEnumerable<Scene> scenes, int target, Dictionary<SceneKind, List<PointF>> anchors)
    {
        foreach (var scene in scenes.TakeWhile(_ => _placed.Count < target))
        {
            if (TryPlaceScene(occupancy, scene, anchors[scene.Kind].ToArray(), out var anchor))
                _placed.Add(new PlacedScene(scene.Pieces, anchor));
        }
    }

    protected void CommitScene(Occupancy occupancy, Scene scene, PointF anchor)
    {
        foreach (var piece in scene.Pieces)
        {
            var at = new PointF(anchor.X + piece.U, anchor.Y + piece.V);
            if (piece.Id == KnownObject.BigOutdoorLight)
            {
                _lights.Add(ToCell(at));
            }

            if (!Decor.Contains(piece.Id))
            {
                occupancy.AddObject(piece.Id, _grid.ToWorld(new Vector2(at.X, at.Y)), piece.Z, piece.Direction);
            }
        }
    }

    protected bool TryPlaceScene(Occupancy occupancy, Scene scene, PointF[] options, out PointF placed)
    {
        bool isRemains = scene.Kind == SceneKind.Open && scene.Pieces.Where(piece => !Decor.Contains(piece.Id)).All(piece => piece.Id == KnownObject.SoldierCorpse);
        for (int attempt = 0; attempt < PlaceTries && options.Length > 0; attempt++)
        {
            var anchor = options[_rng.Next(options.Length)];
            var all = scene.Pieces.Select(piece => (piece.Id, piece.Z, piece.Direction, Cell: ToCell(new PointF(anchor.X + piece.U, anchor.Y + piece.V)), World: _grid.ToWorld(new Vector2(anchor.X + piece.U, anchor.Y + piece.V)))).ToArray();
            var solid = all.Where(piece => !Decor.Contains(piece.Id)).ToArray();
            var lights = all
                .Where(piece => piece.Id == KnownObject.BigOutdoorLight)
                .Select(piece => piece.Cell)
                .ToArray();

            if (all.Any(piece => _interiors.Contains(piece.Cell) || Explosives.Contains(piece.Id) && _blastFree.Contains(piece.Cell)) || solid.Any(piece => !CanPieceStand(piece.Cell, piece.Id, isRemains))
                || lights.Any(light => _lights.Any(other => Math.Max(Math.Abs(other.X - light.X), Math.Abs(other.Y - light.Y)) < LightSpacing)) || !solid.All(piece => occupancy.CanPlace(piece.Id, piece.World, piece.Z, direction: piece.Direction)))
                continue;

            CommitScene(occupancy, scene, anchor);
            placed = anchor;
            return true;
        }

        placed = default;
        return false;
    }

    protected void PlacePacks(Occupancy occupancy, IEnumerable<PointF> open, PointF start)
    {
        var t = _template;
        var packs = new List<PointF>();
        var blasts = _placed.SelectMany(scene => scene.Pieces.Where(piece => Explosives.Contains(piece.Id)).Select(piece => new PointF(scene.Anchor.X + piece.U, scene.Anchor.Y + piece.V))).ToArray();
        var far = open.Where(anchor => GetChebyshevDistance(anchor, start) >= t.PackStartReach && blasts.All(blast => GetChebyshevDistance(anchor, blast) >= BlastFreeReach + t.PackSpread)).ToArray();
        int reach = (int)(t.PackSpread / PackStep);
        var slots = Enumerable.Range(-reach, 2 * reach + 1)
            .SelectMany(du => Enumerable.Range(-reach, 2 * reach + 1).Select(dv => new PointF(du * PackStep, dv * PackStep)))
            .ToArray();

        for (int pack = _rng.NextInclusive(t.PackCount); pack > 0; pack--)
        {
            var spots = far.Where(anchor => packs.All(other => GetChebyshevDistance(anchor, other) >= t.PackSpacing) && !_reserved.Contains(ToCell(anchor))).ToArray();
            if (spots.Length == 0)
                break;

            var center = spots[_rng.Next(spots.Length)];
            int yellow = _rng.NextInclusive(t.PackYellow);
            var monsters = slots
                .OrderBy(_ => _rng.Next())
                .Take(_rng.NextInclusive(t.PackSize))
                .Select((slot, k) => new ScenePiece(k < yellow ? KnownObject.YellowMonster1 : t.PackMonster, slot.X + DrawJitter(), slot.Y + DrawJitter(), t.PackZ, _rng.NextAngle()))
                .Where(piece =>
                {
                    var cell = ToCell(new PointF(center.X + piece.U, center.Y + piece.V));
                    return CanPieceStand(cell, t.PackMonster, false) && !_interiors.Contains(cell) && occupancy.CanPlace(piece.Id, _grid.ToWorld(new Vector2(center.X + piece.U, center.Y + piece.V)), piece.Z);
                })
                .ToArray();

            foreach (var monster in monsters)
            {
                occupancy.AddObject(monster.Id, _grid.ToWorld(new Vector2(center.X + monster.U, center.Y + monster.V)), monster.Z);
            }

            packs.Add(center);
            _placed.Add(new PlacedScene(monsters, center));
        }

        return;

        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * PackJitter;
    }

    protected void LayPlacedScenes()
    {
        var crates = _placed
            .SelectMany((scene, s) => scene.Pieces.Select((piece, k) => (piece.Id, Key: (s, k))))
            .Where(piece => piece.Id == KnownObject.Crate)
            .GroupBy(piece => piece.Key.s)
            .OrderBy(_ => _rng.Next())
            .Select(scene => scene.OrderBy(_ => _rng.Next()).First().Key);

        var contents = crates.Zip(_template.CrateContents).ToDictionary(pair => pair.First, pair => pair.Second);
        foreach ((var (pieces, anchor), int s) in _placed.Select((scene, s) => (scene, s)))
        {
            foreach ((var piece, int k) in pieces.Select((piece, k) => (piece, k)))
            {
                var payload = piece.Id == KnownObject.Crate ? contents.TryGetValue((s, k), out var content) ? CratePayload.Create(content) : CratePayload.CreateEmpty()
                    : KnownObject.Monsters.Contains(piece.Id) ? MapWriter.MonsterPayload : default;

                _map.Add(piece.Id, _grid.ToWorld(new Vector2(anchor.X + piece.U, anchor.Y + piece.V)), piece.Z, piece.Direction, false, payload);
            }
        }
    }

    private static IEnumerable<PointF> GetRoofSpots(Rectangle rect, float step, float inset, float back)
    {
        for (float u = rect.X + rect.Width - inset; ; u = MathF.Max(u - step, rect.X + back))
        {
            for (float v = rect.Y + inset; ; v = MathF.Min(v + step, rect.Y + rect.Height - back))
            {
                yield return new PointF(u, v);
                if (v >= rect.Y + rect.Height - back)
                    break;
            }

            if (u <= rect.X + back)
                break;
        }
    }

    private void LayWindows(Grid grid, Building building, KnownObject window)
    {
        var doors = building.Doors
            .Select(door => door.Edge)
            .Concat(new[] { building.Breach, building.Spawn }.OfType<GridEdge>())
            .ToArray();

        int frame = _rng.Next(2);
        foreach (var side in new[] { Side.SouthWest, Side.SouthEast })
        {
            foreach (var ordered in GetFaceRuns(building.Cells, side))
            {
                for (int k = 1; k < ordered.Length - 1; k += WindowStep)
                {
                    var edge = ordered[k];
                    if (doors.Any(door => door.IsNear(edge, 1)))
                        continue;

                    var at = side == Side.SouthWest ? grid.ToWorld(new Vector2(edge.At.X - 0.35f, edge.At.Y + 0.5f)) : grid.ToWorld(new Vector2(edge.At.X + 0.5f, edge.At.Y + 0.47f));
                    var direction = side == Side.SouthWest ? (frame == 0 ? Angle.North : Angle.South) : (frame == 0 ? Angle.East : Angle.West);
                    for (int storey = k % (2 * WindowStep) == 1 ? 0 : 1; storey < building.Storeys; storey++)
                    {
                        _map.Add(window, at, storey == 0 ? GroundWindowZ : UpperWindowZ, direction, false);
                    }
                }
            }
        }
    }

    private void LaySpawner(Grid grid, GridEdge edge, int wall)
    {
        var spot = grid.GetCenter(GetCellOutside(edge, SpawnTriggerReach));
        var trigger = new TriggerArea(Point.Truncate(new PointF(spot)), _template.SpawnerTriggerRadius);
        var program = new SpawnerProgram
        {
            Actions = [new StackAction((int)ActionCode.Death, 0, 0, 0), new StackAction((int)ActionCode.Pause, SpawnWallPause, 0, 0), new StackAction((int)ActionCode.FlagmanTrigger, trigger.Center.X, trigger.Center.Y, trigger.Radius)],
            Trailer = new byte[4]
        };

        _map.Sprites[wall] = _map.Sprites[wall] with { Payload = program.ToPayload() };
        _map.Add(KnownObject.Spawner, grid.GetCenter(edge.At with { Y = edge.At.Y - 1 }), 0, Angle.East, false, SpawnerProgram.Create(DrawSpawnerMonsters(), trigger, [new PointF(spot)]).ToPayload(), Army.Monsters);
    }
}
