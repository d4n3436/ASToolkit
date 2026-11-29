using System.Drawing;
using System.Numerics;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Outdoor;

internal abstract class OutdoorBuilder : LevelBuilder
{
    protected const float StepX = 40;
    protected const float StepY = 28;
    protected const int BlastFreeReach = 7;
    protected const int SpawnTriggerReach = 3;
    protected static readonly OutdoorSide[] Sides = Enum.GetValues<OutdoorSide>();
    protected static readonly HashSet<KnownObject> Explosives = [KnownObject.Barrel, KnownObject.Cylinder];

    protected readonly Random _rng;
    protected readonly OutdoorTemplate _template;
    protected readonly HashSet<Cell> _interiors = [];
    protected readonly HashSet<Cell> _reserved = [];
    protected readonly HashSet<Cell> _blastFree = [];
    protected readonly List<OutdoorBuilding> _buildings = [];
    protected readonly List<(ScenePiece[] Pieces, PointF Anchor)> _placed = [];
    protected Lattice _lattice = new(StepX, StepY);
    protected SizeF _size;
    private const float StoreyHeight = 90;
    private const int PlaceTries = 30;
    private const int LightSpacing = 6;
    private const int SpawnWallPause = 800;
    private const float PackStep = 0.75f;
    private const float PackJitter = 0.1f;
    private const int WindowStep = 2;
    private const float GroundWindowZ = 30;
    private const float UpperWindowZ = 124;
    private const float ClumpStepX = 50;
    private const float ClumpStepY = 48;
    private const float ClumpJitter = 8;
    private const float TuftStep = 25;
    private const float TuftReach = 30;
    private const float TuftChance = 0.6f;
    private static readonly SizeF ScreenSize = new(800, 600);
    private static readonly HashSet<KnownObject> Decor = [KnownObject.EmbeddedShadow, KnownObject.ZDummy, KnownObject.SmallBloodPool, KnownObject.BloodPool, KnownObject.LargeBloodPool,
        KnownObject.VerticalBloodPool, KnownObject.VolumetricLampLight, KnownObject.BlastMark];
    private readonly List<Cell> _lights = [];
    private LevelOccupancy? _occupancy;

    protected OutdoorBuilder(Random rng, OutdoorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
        : base(armies, objects, model)
    {
        _rng = rng;
        _template = template;
        _size = template.Size;
    }

    protected static Point GetSideNormal(OutdoorSide side) => side switch
    {
        OutdoorSide.NorthEast => new Point(1, 0),
        OutdoorSide.SouthEast => new Point(0, 1),
        OutdoorSide.SouthWest => new Point(-1, 0),
        _ => new Point(0, -1)
    };

    protected static IEnumerable<Cell> GetCells(UnitRect rect) => Enumerable.Range(rect.U, rect.W).SelectMany(u => Enumerable.Range(rect.V, rect.H).Select(v => new Cell(u, v)));

    protected static IEnumerable<Cell> GetSquare(Cell center, int reach) =>
        Enumerable.Range(-reach, 2 * reach + 1).SelectMany(du => Enumerable.Range(-reach, 2 * reach + 1).Select(dv => new Cell(center.U + du, center.V + dv)));

    protected static PointF GetFenceCenter(OutdoorFencePiece piece) =>
        piece.Side is OutdoorSide.NorthEast or OutdoorSide.SouthWest ? new PointF(piece.Line - 0.25f, piece.Start + 1.25f) : new PointF(piece.Start + 0.75f, piece.Line + 0.25f);

    protected static Cell ToCell(PointF point) => new((int)MathF.Floor(point.X), (int)MathF.Floor(point.Y));

    protected static int GetChebyshevDistance(PointF a, PointF b) => (int)MathF.Max(MathF.Abs(a.X - b.X), MathF.Abs(a.Y - b.Y));

    protected static EdgeKey[] GetFaces(HashSet<Cell> cells, OutdoorSide side)
    {
        var normal = GetSideNormal(side);
        return cells
            .Where(c => !cells.Contains(new Cell(c.U + normal.X, c.V + normal.Y)))
            .Select(c => normal.X != 0 ? new EdgeKey('u', c.U + Math.Max(normal.X, 0), c.V) : new EdgeKey('v', c.U, c.V + Math.Max(normal.Y, 0)))
            .ToArray();
    }

    protected static Cell GetCellOutside(EdgeKey edge, int step) => edge.Axis == 'u' ? new Cell(edge.A - step, edge.B) : new Cell(edge.A, edge.B + step - 1);

    protected static EdgeKey[] GetInnerFaces(HashSet<Cell> cells)
    {
        var faces = GetFaces(cells, OutdoorSide.SouthWest).Concat(GetFaces(cells, OutdoorSide.SouthEast)).ToHashSet();
        return faces
            .Where(edge => edge.Axis == 'u'
                ? faces.Contains(edge with { B = edge.B - 1 }) && faces.Contains(edge with { B = edge.B + 1 })
                : faces.Contains(edge with { A = edge.A - 1 }) && faces.Contains(edge with { A = edge.A + 1 }))
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.A)
            .ThenBy(edge => edge.B)
            .ToArray();
    }

    protected static void AddFaceAnchors(Dictionary<OutdoorSceneKind, List<PointF>> anchors, HashSet<(int Line, int At)> southWest, HashSet<(int Line, int At)> southEast, float shift, bool hasWraps)
    {
        anchors[OutdoorSceneKind.SouthWest].AddRange(southWest.Select(face => new PointF(face.Line + shift, face.At + 0.5f)));
        anchors[OutdoorSceneKind.SouthEast].AddRange(southEast.Select(face => new PointF(face.At + 0.5f + shift, face.Line)));
        anchors[OutdoorSceneKind.Corner].AddRange(southWest.Where(face => southEast.Contains((face.At, face.Line - 1))).Select(face => new PointF(face.Line + shift, face.At)));
        anchors[OutdoorSceneKind.Wrap].AddRange(southWest
            .Where(face => hasWraps && southEast.Contains((face.At + 1, face.Line)) && !southWest.Contains((face.Line, face.At + 1)) && !southEast.Contains((face.At + 1, face.Line - 1)))
            .Select(face => new PointF(face.Line + shift, face.At + 1)));
    }

    protected void LayFencePiece(OutdoorFencePiece piece)
    {
        var center = GetFenceCenter(piece);
        var world = _lattice.ToWorld(center.X, center.Y);
        _map.Add(KnownObject.LatticeWall, world.X, world.Y, 0, piece.Side switch { OutdoorSide.SouthWest => Angle.North, OutdoorSide.NorthEast => Angle.South, OutdoorSide.NorthWest => Angle.West, _ => Angle.East },
            unique: false);
    }

    protected List<EdgeKey> PickEdges(IEnumerable<EdgeKey> candidates, int count, List<EdgeKey> used)
    {
        bool IsFreeOfUsedEdges(EdgeKey edge) => used.All(other => other.Axis != edge.Axis || Math.Abs(other.A - edge.A) + Math.Abs(other.B - edge.B) > 2);
        var picked = new List<EdgeKey>();
        var options = candidates.ToList();
        while (picked.Count < count)
        {
            options.RemoveAll(edge => !IsFreeOfUsedEdges(edge));
            if (options.Count == 0)
                break;

            var edge = options[_rng.Next(options.Count)];
            picked.Add(edge);
            used.Add(edge);
        }

        return picked;
    }

    protected OutdoorShape DrawShape()
    {
        int longSide = _rng.NextInclusive(_template.LongSide), shortSide = Math.Min(longSide, _rng.NextInclusive(_template.ShortSide));
        bool alongU = _rng.Next(2) == 0;
        return DrawNotchedShape(alongU ? longSide : shortSide, alongU ? shortSide : longSide);
    }

    protected OutdoorShape DrawNotchedShape(int width, int depth, OutdoorCorner[]? corners = null)
    {
        var t = _template;
        var notches = (corners ?? t.NotchCorners)
            .OrderBy(_ => _rng.Next())
            .Take(_rng.NextWeighted(t.NotchCountShares))
            .Select(corner => new OutdoorNotch(corner, _rng.NextInclusive(t.NotchSide), _rng.NextInclusive(t.NotchSide)))
            .ToArray();

        return ClampNotches(new OutdoorShape(width, depth, notches));
    }

    protected OutdoorShape ClampNotches(OutdoorShape shape)
    {
        var kept = new List<OutdoorNotch>();
        foreach (var notch in shape.Notches)
        {
            int width = Math.Min(notch.Width, shape.Width - 3 - kept.Where(other => IsLowCorner(other) == IsLowCorner(notch)).Sum(other => other.Width));
            int depth = Math.Min(notch.Depth, shape.Depth - 3 - kept.Where(other => IsHighCorner(other) == IsHighCorner(notch)).Sum(other => other.Depth));
            if (width >= _template.NotchSide.Min && depth >= _template.NotchSide.Min)
            {
                kept.Add(notch with { Width = width, Depth = depth });
            }

            continue;

            bool IsHighCorner(OutdoorNotch n) => n.Corner is OutdoorCorner.East or OutdoorCorner.North;
            
            bool IsLowCorner(OutdoorNotch n) => n.Corner is OutdoorCorner.West or OutdoorCorner.North;
        }

        return shape with { Notches = kept.ToArray() };
    }

    protected OutdoorBuilding CreateBuilding(OutdoorShape shape, Cell origin, float shift, bool isTall, OutdoorDoor[] doors, EdgeKey? breach, EdgeKey? spawn)
    {
        var rects = shape.GetRects(origin);
        return new OutdoorBuilding(rects, rects.SelectMany(GetCells).ToHashSet(), shift, _template.Finishes[_rng.NextWeighted(_template.FinishShares)], isTall ? _template.BigStoreys : 1, isTall ? _template.BigRoofZ : _template.SmallRoofZ, doors, breach, spawn);
    }

    protected void LayBuilding(OutdoorBuilding building)
    {
        var cells = building.Cells;
        var finish = building.Finish;
        var origin = _lattice.ToWorld(building.Shift, 0);
        var lattice = new Lattice(StepX, StepY, origin.X, origin.Y);
        var outline = Sides.SelectMany(side => GetFaces(cells, side))
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.A)
            .ThenBy(edge => edge.B)
            .ToArray();

        var ground = outline.ToDictionary(edge => edge, edge => edge == building.Breach ? EdgeKind.SecretWall : edge == building.Spawn ? EdgeKind.SpawnWall : EdgeKind.Wall);
        var doors = building.Doors.ToDictionary(door => door.Edge, door => door.Kind == OutdoorDoorKind.Double);
        var skip = building.Doors
            .Where(door => door.Kind == OutdoorDoorKind.Double)
            .Select(door => GetPreviousEdge(door.Edge))
            .ToHashSet();

        var spawnWalls = new Dictionary<EdgeKey, int>();
        LayWalls(_rng, _map, lattice, ground, finish, doors, skip, (_, _) => false, false, new HashSet<EdgeKey>(), cells, spawnWalls, building.BaseZ);
        var plain = outline.ToDictionary(edge => edge, _ => EdgeKind.Wall);
        for (int storey = 1; storey < building.Storeys; storey++)
        {
            LayWalls(_rng, _map, lattice, plain, finish, new Dictionary<EdgeKey, bool>(), new HashSet<EdgeKey>(), (_, _) => false, false, new HashSet<EdgeKey>(), cells, spawnWalls,
                storey * StoreyHeight);
        }

        foreach ((var edge, int index) in spawnWalls)
        {
            LaySpawner(lattice, edge, index);
        }

        var jambs = building.Doors
            .SelectMany(door => door.Edge.Axis == 'v'
            ? new[] { new Point(door.Edge.A - (door.Kind == OutdoorDoorKind.Double ? 2 : 1), door.Edge.B), new Point(door.Edge.A + 2, door.Edge.B) }
            : [new Point(door.Edge.A, door.Edge.B - 1), new Point(door.Edge.A, door.Edge.B + 2)])
            .Distinct()
            .ToArray();

        for (int storey = 0; storey < building.Storeys; storey++)
        {
            LayPosts(_rng, _map, lattice, finish, jambs, building.BaseZ + storey * StoreyHeight);
        }

        if (finish.Window is not null)
            LayWindows(lattice, building, finish.Window.Value);

        float step = finish.RoofStep, inset = step / 2 + 0.25f, back = step / 2 - 0.25f;
        AddTiles(_rng, _map, finish.Roof, building.RoofZ, building.Rects.Where(_ => step > 0).SelectMany(rect => GetRoofSpots(rect, step, inset, back)).Select(spot => lattice.ToWorld(spot.X, spot.Y)));
    }

    protected IEnumerable<KnownObject> DrawSpawnerMonsters() =>
        Enumerable.Range(0, _rng.NextInclusive(_template.SpawnerMonsters)).Select(_ => _template.SpawnerMix[_rng.NextWeighted(_template.SpawnerShares)]).ToArray();

    protected Dictionary<OutdoorSceneKind, List<PointF>> GetBuildingAnchors()
    {
        var anchors = Enum.GetValues<OutdoorSceneKind>().ToDictionary(kind => kind, _ => new List<PointF>());
        foreach (var building in _buildings)
        {
            AddFaceAnchors(anchors, GetFaces(building.Cells, OutdoorSide.SouthWest).Select(edge => (edge.A, edge.B)).ToHashSet(),
                GetFaces(building.Cells, OutdoorSide.SouthEast).Select(edge => (edge.B, edge.A)).ToHashSet(), building.Shift, true);
            anchors[OutdoorSceneKind.NorthWest].AddRange(GetFaces(building.Cells, OutdoorSide.NorthWest).Select(edge => new PointF(edge.A + 0.5f + building.Shift, edge.B)));
        }

        return anchors;
    }

    protected abstract bool CanPieceStand(Cell cell, KnownObject id, bool isRemains);

    protected void PlaceScenes(IEnumerable<OutdoorScene> scenes, int target, Dictionary<OutdoorSceneKind, List<PointF>> anchors)
    {
        foreach (var scene in scenes.TakeWhile(_ => _placed.Count < target))
        {
            var anchor = TryPlaceScene(scene, anchors[scene.Kind].ToArray());
            if (anchor is not null)
            {
                _placed.Add((scene.Pieces, anchor.Value));
            }
        }
    }

    protected PointF? TryPlaceScene(OutdoorScene scene, PointF[] options)
    {
        bool isRemains = scene.Kind == OutdoorSceneKind.Open && scene.Pieces.Where(piece => !Decor.Contains(piece.Id)).All(piece => piece.Id == KnownObject.SoldierCorpse);
        for (int attempt = 0; attempt < PlaceTries && options.Length > 0; attempt++)
        {
            var anchor = options[_rng.Next(options.Length)];
            var all = scene.Pieces.Select(piece => (piece.Id, piece.Z, Cell: ToCell(new PointF(anchor.X + piece.U, anchor.Y + piece.V)), World: _lattice.ToWorld(anchor.X + piece.U, anchor.Y + piece.V))).ToArray();
            var solid = all.Where(piece => !Decor.Contains(piece.Id)).ToArray();
            var lights = all
                .Where(piece => piece.Id == KnownObject.BigOutdoorLight)
                .Select(piece => piece.Cell)
                .ToArray();

            if (all.Any(piece => _interiors.Contains(piece.Cell) || Explosives.Contains(piece.Id) && _blastFree.Contains(piece.Cell)) || solid.Any(piece => !CanPieceStand(piece.Cell, piece.Id, isRemains))
                || lights.Any(light => _lights.Any(other => Math.Max(Math.Abs(other.U - light.U), Math.Abs(other.V - light.V)) < LightSpacing))
                || !solid.All(piece => _occupancy!.Fits(piece.Id, piece.World, piece.Z)))
                continue;

            foreach (var piece in solid)
            {
                _occupancy!.Add(piece.Id, piece.World, piece.Z);
            }

            _lights.AddRange(lights);
            return anchor;
        }

        return null;
    }

    protected bool IsInsideMap(Cell cell) => _lattice.GetCenter(cell) is var point && point.X >= StepX && point.X <= _size.Width - StepX && point.Y >= StepY && point.Y <= _size.Height - StepY;

    protected IEnumerable<Cell> GetMapCells()
    {
        var corners = new[] { new PointF(0, 0), new PointF(_size.Width, 0), new PointF(0, _size.Height), new PointF(_size.Width, _size.Height) }.Select(corner => _lattice.ToLattice(corner.X, corner.Y)).ToArray();
        int minU = (int)MathF.Floor(corners.Min(corner => corner.U)), maxU = (int)MathF.Ceiling(corners.Max(corner => corner.U));
        int minV = (int)MathF.Floor(corners.Min(corner => corner.V)), maxV = (int)MathF.Ceiling(corners.Max(corner => corner.V));
        return Enumerable.Range(minU, maxU - minU + 1)
            .SelectMany(u => Enumerable.Range(minV, maxV - minV + 1).Select(v => new Cell(u, v)))
            .Where(IsInsideMap);
    }

    protected void CreateOccupancy(IEnumerable<Cell> floor, Cell start, IEnumerable<OutdoorFencePiece> fence)
    {
        var barriers = _buildings
            .SelectMany(building => Sides.SelectMany(side => GetFaces(building.Cells, side)))
            .Concat(fence.SelectMany(piece => piece.Side is OutdoorSide.SouthWest or OutdoorSide.NorthEast
                ? new[] { new EdgeKey('u', piece.Line, piece.Start), new EdgeKey('u', piece.Line, piece.Start + 1) }
                : [new EdgeKey('v', piece.Start, piece.Line), new EdgeKey('v', piece.Start + 1, piece.Line)]))
            .Distinct()
            .ToDictionary(edge => edge, _ => EdgeKind.Wall);

        _occupancy = new LevelOccupancy(_objects, _lattice, floor.ToHashSet(), barriers, start, [], new Dictionary<BlockingClass, float>(),
            (id, other, raised) => _model.Relations.GetSpacing(WallSet.Outdoor, id, other, raised), _model.GetWallClearance(WallSet.Outdoor));
        _occupancy.Reserve(_reserved);
    }

    protected void PlacePacks(IEnumerable<PointF> open, PointF start)
    {
        var t = _template;
        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * PackJitter;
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
                .Where(piece => ToCell(new PointF(center.X + piece.U, center.Y + piece.V)) is var cell && CanPieceStand(cell, t.PackMonster, false) && !_interiors.Contains(cell)
                    && _lattice.ToWorld(center.X + piece.U, center.Y + piece.V) is var world && _occupancy!.Fits(piece.Id, world, piece.Z))
                .ToArray();

            foreach (var monster in monsters)
            {
                _occupancy!.Add(monster.Id, _lattice.ToWorld(center.X + monster.U, center.Y + monster.V), monster.Z);
            }

            packs.Add(center);
            _placed.Add((monsters, center));
        }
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
                var world = _lattice.ToWorld(anchor.X + piece.U, anchor.Y + piece.V);
                byte[]? payload = piece.Id != KnownObject.Crate ? null : contents.TryGetValue((s, k), out var content) ? KnownObject.CreateCratePayload(content) : KnownObject.CreateEmptyCratePayload();
                _map.Add(piece.Id, world.X, world.Y, piece.Z, piece.Direction, payload, unique: false);
            }
        }
    }

    protected void LayTiles(KnownObject tile, float step, float rowStep, float z, Func<float, float, bool>? keep = null)
    {
        for (int row = 0; row * rowStep < _size.Height + rowStep; row++)
        {
            for (float x = row % 2 * step / 2; x < _size.Width + step; x += step)
            {
                if (keep is null || keep(x, row * rowStep))
                    _map.Add(tile, x, row * rowStep, z, _rng.NextAngle(), unique: false);
            }
        }
    }

    protected void LayGrassClumps(Func<float, float, bool> isGrass)
    {
        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * ClumpJitter;
        for (int row = 0; row * ClumpStepY < _size.Height; row++)
        {
            for (float x = row % 2 * ClumpStepX / 2; x < _size.Width; x += ClumpStepX)
            {
                float px = x + DrawJitter(), py = row * ClumpStepY + DrawJitter();
                if (isGrass(px, py))
                    _map.Add(KnownObject.VolumetricGrass, px, py, 0, _rng.NextAngle(), unique: false);
            }
        }

        for (float y = 0; y < _size.Height; y += TuftStep)
        {
            for (float x = 0; x < _size.Width; x += TuftStep)
            {
                bool edge = !isGrass(x + TuftReach, y) || !isGrass(x - TuftReach, y) || !isGrass(x, y + TuftReach) || !isGrass(x, y - TuftReach);
                if (isGrass(x, y) && edge && _rng.NextSingle() < TuftChance)
                    _map.Add(KnownObject.FlatGrass, x + DrawJitter(), y + DrawJitter(), 1, _rng.NextAngle(), unique: false);
            }
        }
    }

    protected BuiltLevel FinishLevel(PointF start, KnownObject legs, LevelScript script)
    {
        var world = _lattice.ToWorld(start.X, start.Y);
        _map.Add(legs, world.X, world.Y, 0, _template.StartDirection, source: SpriteSource.Model);
        var map = _map.ToMap(new Vector2(Math.Clamp(world.X - ScreenSize.Width / 2, 0, _size.Width - ScreenSize.Width), Math.Clamp(world.Y - ScreenSize.Height / 2, 0, _size.Height - ScreenSize.Height)));
        map.Size = _size;
        return new BuiltLevel(map, script, _map.GetProvenance());
    }

    private static IEnumerable<PointF> GetRoofSpots(UnitRect rect, float step, float inset, float back)
    {
        for (float u = rect.U + rect.W - inset; ; u = MathF.Max(u - step, rect.U + back))
        {
            for (float v = rect.V + inset; ; v = MathF.Min(v + step, rect.V + rect.H - back))
            {
                yield return new PointF(u, v);
                if (v >= rect.V + rect.H - back)
                    break;
            }

            if (u <= rect.U + back)
                break;
        }
    }

    private void LayWindows(Lattice lattice, OutdoorBuilding building, KnownObject window)
    {
        var doors = building.Doors
            .Select(door => door.Edge)
            .Append(building.Breach ?? default)
            .Append(building.Spawn ?? default)
            .ToArray();

        int frame = _rng.Next(2);
        foreach (var side in new[] { OutdoorSide.SouthWest, OutdoorSide.SouthEast })
        {
            foreach (var run in GetFaces(building.Cells, side).GroupBy(edge => edge.Axis == 'u' ? edge.A : edge.B))
            {
                var ordered = run.OrderBy(edge => edge.Axis == 'u' ? edge.B : edge.A).ToArray();
                for (int k = 1; k < ordered.Length - 1; k += WindowStep)
                {
                    var edge = ordered[k];
                    if (doors.Any(door => door.Axis == edge.Axis && Math.Abs(door.A - edge.A) + Math.Abs(door.B - edge.B) <= 1))
                        continue;

                    var at = side == OutdoorSide.SouthWest ? lattice.ToWorld(edge.A - 0.35f, edge.B + 0.5f) : lattice.ToWorld(edge.A + 0.5f, edge.B + 0.47f);
                    var direction = side == OutdoorSide.SouthWest ? (frame == 0 ? Angle.North : Angle.South) : (frame == 0 ? Angle.East : Angle.West);
                    for (int storey = k % (2 * WindowStep) == 1 ? 0 : 1; storey < building.Storeys; storey++)
                    {
                        _map.Add(window, at.X, at.Y, storey == 0 ? GroundWindowZ : UpperWindowZ, direction, unique: false);
                    }
                }
            }
        }
    }

    private void LaySpawner(Lattice lattice, EdgeKey edge, int wall)
    {
        var spot = lattice.GetCenter(GetCellOutside(edge, SpawnTriggerReach));
        var trigger = new TriggerArea(Point.Truncate(spot), _template.SpawnerTriggerRadius);
        var program = new SpawnerProgram
        {
            Actions = [new StackAction((int)ActionCode.Death, 0, 0, 0), new StackAction((int)ActionCode.Pause, SpawnWallPause, 0, 0), new StackAction((int)ActionCode.FlagmanTrigger, trigger.Center.X, trigger.Center.Y, trigger.Radius)],
            Trailer = new byte[4]
        };
        _map.Sprites[wall] = _map.Sprites[wall] with { Payload = program.ToPayload() };
        var inside = lattice.GetCenter(new Cell(edge.A, edge.B - 1));
        _map.Add(KnownObject.Spawner, inside.X, inside.Y, 0, Angle.East, SpawnerProgram.Create(DrawSpawnerMonsters(), trigger, [spot]).ToPayload(), Army.Monsters, unique: false);
    }
}
