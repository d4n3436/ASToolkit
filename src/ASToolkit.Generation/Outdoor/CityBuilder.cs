using System.Drawing;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Geometry;

namespace ASToolkit.Generation.Outdoor;

internal sealed partial class CityBuilder : OutdoorBuilder
{
    private const int LatticeReach = 27;
    private const int LatticeSpan = 104;
    private const int EdgeCells = 10;
    private const float EdgeOverhang = 400;
    private const int AvenueShift = 8;
    private const int SideInset = 2;
    private const int YardDepthMin = 6;
    private const int LampStep = 5;
    private const int SpawnerStartReach = 12;
    private const int StartClearance = 2;
    private const float StartMargin = 250;
    private const int LocalTriggerRadius = 300;
    private const float CurbZ = -85;
    private const float GrassStep = 132;
    private const float GrassRowStep = 47;
    private const float ParkingRow = 5;
    private const float ParkingSlot = 3;
    private const float ParkingCrate = 2.1f;
    private const float PlaygroundStep = 2.5f;
    private const int JunkCellsPerScene = 5;
    private const int StorageCellsPerScene = 10;
    private static readonly WallFinish Curb = new(KnownObject.BasementWall2Slash, KnownObject.BasementWall2Back, KnownObject.BasementBeam2, default, default, default, 0, default);
    private static readonly HashSet<KnownObject> Greenery = [KnownObject.Trees, KnownObject.Plant];
    private static readonly KnownObject[] ParkedCrates = [KnownObject.Crate, KnownObject.Container, KnownObject.Container2, KnownObject.Container2Alt];

    private readonly HashSet<Cell> _streets = [];
    private readonly HashSet<Cell> _grass = [];
    private readonly HashSet<Cell> _paving = [];
    private readonly HashSet<Cell> _verges = [];
    private readonly List<(UnitRect Rect, OutdoorYardUse Use)> _yards = [];
    private readonly List<OutdoorBuilding> _curbs = [];
    private readonly List<(OutdoorFencePiece Piece, KnownObject Id, Angle? Direction)> _fence = [];
    private readonly List<(int Min, int Max)> _uStreets = [];
    private readonly List<(int Min, int Max)> _vStreets = [];
    private HashSet<Cell> _ground = [];

    public CityBuilder(Random rng, OutdoorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
        : base(rng, template, armies, objects, model)
    {
        _lattice = new Lattice(StepX, StepY, 0, _size.Height / 2);
    }

    private PointF Middle => _lattice.ToLattice(_size.Width / 2, _size.Height / 2) is var (u, v) ? new PointF(u, v) : default;

    public BuiltLevel Build(IReadOnlyList<string> musicLines)
    {
        _streets.UnionWith(GetMapCells());
        DrawBlocks().ForEach(FillBlock);
        _streets.ExceptWith(_interiors);
        _streets.ExceptWith(_yards.SelectMany(yard => GetCells(yard.Rect)));
        _map.Source = SpriteSource.Layout;
        _buildings.ForEach(LayBuilding);
        _curbs.ForEach(LayBuilding);
        LayFence();
        LayStreetSide();
        _map.Source = SpriteSource.Model;
        var corner = new PointF(_rng.Next(2) * _size.Width, _rng.Next(2) * _size.Height);
        var start = _uStreets
            .SelectMany(u => _vStreets.Select(v => new PointF((u.Min + u.Max) / 2f, (v.Min + v.Max) / 2f)))
            .Where(point => _streets.Contains(ToCell(point)) && _lattice.ToWorld(point.X, point.Y) is var world
                && Math.Min(Math.Min(world.X, _size.Width - world.X), Math.Min(world.Y, _size.Height - world.Y)) >= StartMargin)
            .MinBy(point => _lattice.ToWorld(point.X, point.Y) is var world ? MathF.Abs(world.X - corner.X) + MathF.Abs(world.Y - corner.Y) : 0);

        _reserved.UnionWith(GetSquare(ToCell(start), StartClearance));
        LayScenes(start);
        _map.Source = SpriteSource.Layout;
        LayTiles(KnownObject.Earth, 2 * StepX, StepY, 0);
        LayTiles(KnownObject.Grass, GrassStep, GrassRowStep, 1, (x, y) => IsGrass(x, y) && IsGrass(x - GrassStep / 2, y) && IsGrass(x + GrassStep / 2, y));
        LayGrassClumps(IsGrass);
        return FinishLevel(start, KnownObject.FemalePlayerLegs, new LevelScript { MusicLines = musicLines, DoorsOpen = false });
        bool IsGrass(float x, float y) => _grass.Contains(_lattice.GetCell(x, y));
    }

    protected override bool CanPieceStand(Cell cell, KnownObject id, bool isRemains) => Greenery.Contains(id) ? _grass.Contains(cell) : _ground.Contains(cell);

    private static int RoundDownToEven(int value) => value / 2 * 2;

    private bool IsNearMap(Cell cell) => _lattice.GetCenter(cell) is var point && MathF.Abs(point.X - _size.Width / 2) <= _size.Width / 2 + EdgeOverhang && MathF.Abs(point.Y - _size.Height / 2) <= _size.Height / 2 + EdgeOverhang;


    private List<UnitRect> DrawBlocks()
    {
        var t = _template;
        bool both = _rng.NextInclusive(t.AvenueCount) > 1, alongU = _rng.Next(2) == 0;

        var kept = new List<UnitRect>();
        var uBlocks = CutStreets(_uStreets, both || alongU, Middle.X);
        var vBlocks = CutStreets(_vStreets, both || !alongU, Middle.Y);
        foreach (var (u, v) in uBlocks.SelectMany(u => vBlocks.Select(v => (u, v))))
        {
            var block = UnitRect.FromEdges(u.Min, v.Min, u.Max, v.Max);
            if (GetCells(block).Count(IsInsideMap) * 4 >= block.Area)
                kept.Add(block);
        }

        return kept;

        List<(int Min, int Max)> CutStreets(List<(int Min, int Max)> streets, bool avenue, float middle)
        {
            var blocks = new List<(int Min, int Max)>();
            int target = (int)middle + _rng.Next(-AvenueShift, AvenueShift + 1);
            for (int at = -LatticeReach - EdgeCells; at < LatticeSpan - LatticeReach + EdgeCells;)
            {
                bool isAvenue = avenue && at >= target;
                avenue &= !isAvenue;
                int street = RoundDownToEven(_rng.NextInclusive(isAvenue ? t.AvenueWidth : t.StreetWidth)), side = RoundDownToEven(_rng.NextInclusive(t.BlockSide));
                streets.Add((at, at + street));
                blocks.Add((at + street, at + street + side));
                at += street + side;
            }

            return blocks;
        }
    }

    private void FillBlock(UnitRect block)
    {
        var t = _template;
        var middle = Middle;
        float du = middle.X - (block.U + block.W / 2f), dv = middle.Y - (block.V + block.H / 2f);
        var front = MathF.Abs(du) >= MathF.Abs(dv) ? du < 0 ? OutdoorSide.SouthWest : OutdoorSide.NorthEast : dv > 0 ? OutdoorSide.SouthEast : OutdoorSide.NorthWest;
        bool rowAlongV = front is OutdoorSide.SouthWest or OutdoorSide.NorthEast;
        int length = rowAlongV ? block.H : block.W, across = rowAlongV ? block.W : block.H, setback = _rng.NextInclusive(t.Setback);
        int depth = Math.Min(_rng.NextInclusive(t.BuildingDepth), across - setback - SideInset), yard = RoundDownToEven(across - setback - depth);
        if (yard < YardDepthMin)
            (depth, yard) = (across - setback - SideInset, 0);
        else
            depth = across - setback - yard;

        OutdoorCorner[] corners = front switch
        {
            OutdoorSide.SouthWest => [OutdoorCorner.West, OutdoorCorner.South],
            OutdoorSide.NorthEast => [OutdoorCorner.North, OutdoorCorner.East],
            OutdoorSide.SouthEast => [OutdoorCorner.East, OutdoorCorner.South],
            _ => [OutdoorCorner.North, OutdoorCorner.West]
        };

        int gap = RoundDownToEven(_rng.NextInclusive(t.BuildingGap)), room = length - 2 * SideInset;
        int count = Math.Max(1, Math.Min(_rng.NextInclusive(t.PlotsPerBlock), (room + gap) / (t.ShortSide.Min + gap)));
        
        float[] shares = Enumerable.Range(0, count)
            .Select(_ => _rng.NextSingle() + 0.5f)
            .ToArray();
        
        int[] sides = shares.Select(share => t.ShortSide.Min + (int)((room - (count - 1) * gap - count * t.ShortSide.Min) * share / shares.Sum())).ToArray();
        sides[^1] += room - (count - 1) * gap - sides.Sum();
        int built = _buildings.Count;
        for (int i = 0, at = SideInset; i < count; at += sides[i] + gap, i++)
        {
            var rect = ToLatticeRect(at, setback, sides[i], depth);
            var shape = DrawNotchedShape(rect.W, rect.H, yard > 0 ? corners : null);
            var origin = new Cell(rect.U, rect.V);
            var own = shape
                .GetRects(origin)
                .SelectMany(GetCells)
                .ToHashSet();

            if (!own.All(IsNearMap) || own.Count(IsInsideMap) * 3 < own.Count)
                continue;

            _interiors.UnionWith(own);
            var used = new List<EdgeKey>();
            var faces = GetInnerFaces(own).Where(edge => Enumerable.Range(1, 2).All(step => _streets.Contains(GetCellOutside(edge, step)) && !own.Contains(GetCellOutside(edge, step)))).ToArray();
            var breach = _rng.NextSingle() < t.StashShare ? PickEdges(faces.Where(edge => edge.Axis == 'u'), 1, used).Cast<EdgeKey?>().FirstOrDefault() : null;
            var doors = PickEdges(faces.Concat(faces.Where(edge => edge.Axis == 'u')), _rng.NextInclusive(t.DoorsPerBuilding), used).Select(edge => new OutdoorDoor(edge, OutdoorDoorKind.Small)).ToArray();
            _reserved.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            _buildings.Add(CreateBuilding(shape, origin, 0, _rng.NextSingle() < t.TallShare, doors, breach, null));
            if (breach is not null)
                _placed.Add((Enumerable.Range(0, _rng.NextInclusive(t.StashCash)).Select(k => new ScenePiece(KnownObject.Money, 0.4f + k % 3 * 0.6f, 0.3f + k / 3 * 0.5f, 0, Angle.East)).ToArray(), new PointF(breach.Value.A, breach.Value.B)));
        }

        if (_buildings.Count == built)
            return;

        var yardRect = ToLatticeRect(0, across - yard, length, yard);
        if (yard > 0)
            CloseYard(yardRect);

        _verges.UnionWith(GetCells(block).Where(cell => !_interiors.Contains(cell) && (yard == 0 || !yardRect.Contains(cell)) && IsInsideMap(cell)));

        if (_rng.NextSingle() < t.CurbShare)
        {
            _curbs.Add(new OutdoorBuilding([block], GetCells(block).ToHashSet(), 0, Curb, 1, 0, [], null, null, CurbZ));
            _grass.UnionWith(GetCells(block).Where(cell => !_interiors.Contains(cell) && (yard == 0 || !yardRect.Contains(cell))));
        }

        return;

        UnitRect ToLatticeRect(int along, int inward, int alongSize, int inwardSize) => front switch
        {
            OutdoorSide.SouthWest => new UnitRect(block.U + inward, block.V + along, inwardSize, alongSize),
            OutdoorSide.NorthEast => new UnitRect(block.EndU - inward - inwardSize, block.V + along, inwardSize, alongSize),
            OutdoorSide.SouthEast => new UnitRect(block.U + along, block.EndV - inward - inwardSize, alongSize, inwardSize),
            _ => new UnitRect(block.U + along, block.V + inward, alongSize, inwardSize)
        };
    }

    private void CloseYard(UnitRect yard)
    {
        var cells = GetCells(yard).ToHashSet();
        var pieces = new List<OutdoorFencePiece>();
        foreach (var side in Sides)
        {
            var normal = GetSideNormal(side);
            var edges = GetFaces(cells, side).ToHashSet();
            foreach (var edge in edges)
            {
                bool alongV = edge.Axis == 'u';
                int offset = alongV ? edge.B - yard.V : edge.A - yard.U;
                var next = alongV ? edge with { B = edge.B + 1 } : edge with { A = edge.A + 1 };
                var outside = alongV ? new Cell(normal.X < 0 ? edge.A - 1 : edge.A, edge.B) : new Cell(edge.A, normal.Y < 0 ? edge.B - 1 : edge.B);
                if (offset % 2 == 0 && edges.Contains(next) && !_interiors.Contains(outside) && IsNearMap(outside))
                    pieces.Add(new OutdoorFencePiece(side, alongV ? edge.A : edge.B, alongV ? edge.B : edge.A));
            }
        }

        var gates = pieces.Where(piece => FacesStreet(piece) && pieces.Contains(piece with { Start = piece.Start + 2 })).ToArray();
        var gate = gates.Length > 0 ? gates[_rng.Next(gates.Length)] : default(OutdoorFencePiece?);
        var torn = gate is null && pieces.Count > 0 ? pieces.Where(FacesStreet).DefaultIfEmpty(pieces[_rng.Next(pieces.Count)]).First() : default(OutdoorFencePiece?);
        foreach (var piece in pieces)
        {
            _fence.Add(piece == gate ? (piece, KnownObject.LatticeFence, Angle.North)
                : gate is not null && piece == gate.Value with { Start = gate.Value.Start + 2 } ? (piece, KnownObject.LatticeFence, Angle.East)
                : piece == torn ? (piece, KnownObject.TornLattice, Angle.East)
                : (piece, KnownObject.LatticeWall, null));
        }

        _yards.Add((yard, (OutdoorYardUse)_rng.NextWeighted(_template.YardShares)));
        return;

        bool FacesStreet(OutdoorFencePiece piece) => piece.Side is OutdoorSide.SouthWest or OutdoorSide.NorthEast
                                                     && _streets.Contains(new Cell(piece.Side == OutdoorSide.SouthWest ? piece.Line - 1 : piece.Line, piece.Start));
    }

    private void LayFence()
    {
        foreach (var (piece, id, direction) in _fence)
        {
            if (direction is null)
            {
                LayFencePiece(piece);
                continue;
            }

            var center = GetFenceCenter(piece);
            var world = _lattice.ToWorld(center.X, center.Y);
            _map.Add(id, world.X, world.Y, 0, direction.Value);
        }
    }

    private void LayStreetSide()
    {
        foreach (var building in _buildings)
        {
            var paving = _rng.Next(2) == 0 ? KnownObject.BasementFloor : KnownObject.BasementFloorAlt;
            var doors = building.Doors.Select(door => door.Edge).ToArray();
            foreach (var side in new[] { OutdoorSide.SouthWest, OutdoorSide.SouthEast })
            {
                foreach (var run in GetFaces(building.Cells, side).GroupBy(edge => edge.Axis == 'u' ? edge.A : edge.B))
                {
                    var ordered = run.OrderBy(edge => edge.Axis == 'u' ? edge.B : edge.A).ToArray();
                    for (int k = 0; k < ordered.Length; k++)
                    {
                        var edge = ordered[k];
                        var outside = GetCellOutside(edge, 1);
                        if (!_streets.Contains(outside))
                            continue;

                        bool isSouthWest = side == OutdoorSide.SouthWest;
                        _paving.Add(outside);
                        AddStreetPiece(paving, isSouthWest ? new PointF(edge.A - 0.91f, edge.B + 0.01f) : new PointF(edge.A + 0.41f, edge.B + 0.91f), 1, Angle.East);
                        if (k % LampStep == LampStep / 2 && doors.All(door => door.Axis != edge.Axis || Math.Abs(door.A - edge.A) + Math.Abs(door.B - edge.B) > 1))
                            AddStreetPiece(KnownObject.StreetLamp, isSouthWest ? new PointF(edge.A - 0.57f, edge.B + 0.5f) : new PointF(edge.A + 0.5f, edge.B + 0.75f), 0, isSouthWest ? Angle.East : Angle.North);
                    }
                }
            }
        }

        _grass.ExceptWith(_paving);

        void AddStreetPiece(KnownObject id, PointF at, float z, Angle direction)
        {
            var world = _lattice.ToWorld(at.X, at.Y);
            _map.Add(id, world.X, world.Y, z, direction, unique: false);
        }
    }

    private PointF GetNearestCrossing(PointF point)
    {
        var u = _uStreets.MinBy(street => MathF.Abs((street.Min + street.Max) / 2f - point.X));
        var v = _vStreets.MinBy(street => MathF.Abs((street.Min + street.Max) / 2f - point.Y));
        return new PointF((u.Min + u.Max) / 2f, (v.Min + v.Max) / 2f);
    }

    private void LayScenes(PointF start)
    {
        CreateOccupancy(GetMapCells().Where(cell => !_interiors.Contains(cell)), ToCell(start), _fence.Where(piece => piece.Id == KnownObject.LatticeWall).Select(piece => piece.Piece));
        foreach (var (rect, use) in _yards)
        {
            _ground = GetCells(rect).ToHashSet();
            LayYardUse(rect, use);
        }

        _ground = _verges;
        var anchors = GetBuildingAnchors();
        PlaceScenes(_template.Scenes.Where(scene => scene.Kind != OutdoorSceneKind.Open).OrderBy(_ => _rng.Next()), _placed.Count + _buildings.Count * _rng.NextInclusive(_template.ScenesPerBuilding), anchors);
        foreach (var pickup in _template.Pickups)
        {
            PlaceScenes([new OutdoorScene(OutdoorSceneKind.SouthWest, [new ScenePiece(pickup, -1.5f, 0, 1, Angle.North)])], _placed.Count + 1, anchors);
        }

        var reached = new HashSet<Cell> { ToCell(start) };
        var queue = new Queue<Cell>(reached);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var next in Sides.Select(GetSideNormal).Select(normal => new Cell(cell.U + normal.X, cell.V + normal.Y)).Where(next => _streets.Contains(next) && reached.Add(next)))
            {
                queue.Enqueue(next);
            }
        }

        var streets = reached
            .Where(cell => GetSquare(cell, 1).All(_streets.Contains))
            .Select(cell => new PointF(cell.U + 0.5f, cell.V + 0.5f))
            .ToArray();

        PlacePacks(streets, start);
        var startWorld = _lattice.ToWorld(start.X, start.Y);
        var spots = streets.Where(spot => GetChebyshevDistance(spot, start) >= SpawnerStartReach && !_reserved.Contains(ToCell(spot))).ToArray();
        for (int spawner = _rng.NextInclusive(_template.SpawnerCount); spawner > 0 && spots.Length > 0; spawner--)
        {
            var at = spots[_rng.Next(spots.Length)];
            var near = GetNearestCrossing(at);
            var turns = new[] { new PointF(start.X, near.Y), new PointF(near.X, start.Y) }.Where(turn => _streets.Contains(ToCell(turn))).ToArray();
            PointF[] route = !_streets.Contains(ToCell(near)) ? [start] : turns.Length > 0 ? [near, turns[0], start] : [near, start];
            var world = _lattice.ToWorld(at.X, at.Y);
            var trigger = _rng.NextSingle() < _template.SpawnerStartShare ? new TriggerArea(Point.Truncate(startWorld), _template.SpawnerTriggerRadius) : new TriggerArea(Point.Truncate(world), LocalTriggerRadius);
            var program = SpawnerProgram.Create(DrawSpawnerMonsters(), trigger, route.Select(point => _lattice.ToWorld(point.X, point.Y)));
            _map.Add(KnownObject.Spawner, world.X, world.Y, 0, Angle.North, program.ToPayload(), Army.Monsters, unique: false);
            _reserved.Add(ToCell(at));
        }

        LayPlacedScenes();
    }

    private void LayYardUse(UnitRect yard, OutdoorYardUse use)
    {
        if (use == OutdoorYardUse.Parking)
        {
            for (float u = yard.U + 1.5f; u + ParkingCrate < yard.EndU - 1; u += ParkingRow)
            {
                for (float v = yard.V + 1.5f; v < yard.EndV - 1; v += ParkingSlot)
                {
                    _placed.Add(([new ScenePiece(KnownObject.Truck, DrawJitter(), DrawJitter(), 1, Angle.North), new ScenePiece(KnownObject.ZDummy, 0.05f, -0.05f, 0, 239),
                        new ScenePiece(ParkedCrates[_rng.Next(ParkedCrates.Length)], ParkingCrate + DrawJitter(), DrawJitter(), 2, _rng.Next(2) == 0 ? Angle.North : Angle.East)], new PointF(u, v)));
                }
            }
        }
        else if (use == OutdoorYardUse.Playground)
        {
            bool rowsAlongU = yard.W >= yard.H;
            float length = rowsAlongU ? yard.W : yard.H;
            const float near = 1.5f;
            float far = (rowsAlongU ? yard.H : yard.W) - 1.5f;
            var pieces = new List<ScenePiece>();
            for (float at = 1.5f; at < length - 1; at += PlaygroundStep)
            {
                pieces.Add(rowsAlongU ? new ScenePiece(KnownObject.Playground, at, near, 0, 182) : new ScenePiece(KnownObject.Playground, near, at, 0, 246));
                pieces.Add(rowsAlongU ? new ScenePiece(KnownObject.Playground, at, far, 0, 109) : new ScenePiece(KnownObject.Playground, far, at, 0, 173));
            }

            pieces.Add(new ScenePiece(KnownObject.Playground, rowsAlongU ? length / 2 : (near + far) / 2, rowsAlongU ? (near + far) / 2 : length / 2, 0, 146));
            _placed.Add((pieces.ToArray(), new PointF(yard.U, yard.V)));
        }
        else
        {
            bool junk = use == OutdoorYardUse.Junk;
            var scenes = _template.Scenes.Where(scene => scene.Kind == OutdoorSceneKind.Open && !scene.Pieces.Any(piece => Greenery.Contains(piece.Id) || piece.Id is KnownObject.Truck or KnownObject.Playground)
                && scene.Pieces.Any(piece => piece.Id == KnownObject.Barrel) == junk).ToArray();
            var cells = GetCells(yard).Select(cell => new PointF(cell.U + 0.5f, cell.V + 0.5f)).ToList();
            var anchors = Enum.GetValues<OutdoorSceneKind>().ToDictionary(kind => kind, kind => kind == OutdoorSceneKind.Open ? cells : []);
            int count = yard.Area / (junk ? JunkCellsPerScene : StorageCellsPerScene);
            PlaceScenes(Enumerable.Range(0, count).Select(_ => scenes[_rng.Next(scenes.Length)]), _placed.Count + count, anchors);
        }

        return;

        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * 0.2f;
    }
}
