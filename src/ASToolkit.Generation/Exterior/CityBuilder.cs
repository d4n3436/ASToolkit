using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Exterior;

internal sealed class CityBuilder : ExteriorBuilder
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
    private const float YardEdge = 1.5f;
    private const int JunkCellsPerScene = 5;
    private const int StorageCellsPerScene = 10;
    private static readonly Finish Curb = new(KnownObject.BasementWall2Slash, KnownObject.BasementWall2Back, KnownObject.BasementBeam2, default, default, default, 0, default);
    private static readonly HashSet<KnownObject> Greenery = [KnownObject.Trees, KnownObject.Plant];
    private static readonly KnownObject[] ParkedCrates = [KnownObject.Crate, KnownObject.Container, KnownObject.Container2, KnownObject.Container2Alt];

    private readonly HashSet<Point> _streets = [];
    private readonly HashSet<Point> _grass = [];
    private readonly HashSet<Point> _paving = [];
    private readonly HashSet<Point> _verges = [];
    private readonly List<Yard> _yards = [];
    private readonly List<Building> _curbs = [];
    private readonly List<PlacedFence> _fence = [];
    private readonly List<ValueRange<int>> _uStreets = [];
    private readonly List<ValueRange<int>> _vStreets = [];
    private HashSet<Point> _ground = [];

    public CityBuilder(Random rng, ExteriorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
        : base(rng, template, armies, objects, model)
    {
        _grid = _grid with { Origin = new Vector2(0, _size.Height / 2) };
    }

    private PointF Middle => new(_grid.ToGrid((_size / 2).ToVector2()));

    public override (MapResourceBuilder Map, LevelScript Script) Build()
    {
        _streets.UnionWith(GetMapCells());
        DrawBlocks().ForEach(FillBlock);
        _streets.ExceptWith(_interiors);
        _streets.ExceptWith(_yards.SelectMany(yard => GetCells(yard.Rect)));
        _buildings.ForEach(LayBuilding);
        _curbs.ForEach(LayBuilding);
        LayFence();
        LayStreetSide();
        var corner = new Vector2(_rng.Next(2) * _size.Width, _rng.Next(2) * _size.Height);
        var start = _uStreets
            .SelectMany(u => _vStreets.Select(v => new PointF((u.Min + u.Max) / 2f, (v.Min + v.Max) / 2f)))
            .Where(point => _streets.Contains(ToCell(point)) && GetEdgeDistance(_grid.ToWorld(point.ToVector2())) >= StartMargin)
            .MinBy(point =>
            {
                var offset = Vector2.Abs(_grid.ToWorld(point.ToVector2()) - corner);
                return offset.X + offset.Y;
            });

        _reserved.UnionWith(GetSquare(ToCell(start), StartClearance));
        LayScenes(start);
        LayTiles(KnownObject.Earth, 2 * _grid.Step.X, _grid.Step.Y, 0);
        LayTiles(KnownObject.Grass, GrassStep, GrassRowStep, 1, isGrassOnly: true);
        LayGrassClumps();
        return FinishLevel(start, KnownObject.FemalePlayerLegs, new LevelScript { MusicLines = LevelScriptWriter.GetMusicLines(1, true), DoorsOpen = false });
    }

    protected override bool IsGrass(Vector2 position) => _grass.Contains(_grid.GetCell(position));

    protected override bool CanPieceStand(Point cell, KnownObject id, bool isRemains) => Greenery.Contains(id) ? _grass.Contains(cell) : _ground.Contains(cell);

    private static ScenePiece CreateStashPiece(int index)
    {
        (int row, int column) = Math.DivRem(index, 3);

        return new ScenePiece(KnownObject.Money, 0.4f + column * 0.6f, 0.3f + row * 0.5f, 0, Angle.East);
    }

    private static int RoundDownToEven(int value) => value / 2 * 2;

    private float GetEdgeDistance(Vector2 world) => Math.Min(Math.Min(world.X, _size.Width - world.X), Math.Min(world.Y, _size.Height - world.Y));

    private bool IsNearMap(Point cell)
    {
        var point = _grid.GetCenter(cell);
        var half = (_size / 2).ToVector2();
        var offset = Vector2.Abs(point - half);

        return offset.X <= half.X + EdgeOverhang && offset.Y <= half.Y + EdgeOverhang;
    }

    private List<Rectangle> DrawBlocks()
    {
        var t = _template;
        bool both = _rng.NextInclusive(t.AvenueCount) > 1, alongU = _rng.Next(2) == 0;
        var kept = new List<Rectangle>();
        var uBlocks = CutStreets(_uStreets, both || alongU, Middle.X);
        var vBlocks = CutStreets(_vStreets, both || !alongU, Middle.Y);
        foreach (var (u, v) in uBlocks.SelectMany(u => vBlocks.Select(v => (u, v))))
        {
            var block = Rectangle.FromLTRB(u.Min, v.Min, u.Max, v.Max);
            if (GetCells(block).Count(IsInsideMap) * 4 >= block.Width * block.Height)
                kept.Add(block);
        }

        return kept;

        List<ValueRange<int>> CutStreets(List<ValueRange<int>> streets, bool avenue, float middle)
        {
            var blocks = new List<ValueRange<int>>();
            int target = (int)middle + _rng.Next(-AvenueShift, AvenueShift + 1);
            for (int at = -LatticeReach - EdgeCells; at < LatticeSpan - LatticeReach + EdgeCells;)
            {
                bool isAvenue = avenue && at >= target;
                avenue &= !isAvenue;
                int street = RoundDownToEven(_rng.NextInclusive(isAvenue ? t.AvenueWidth : t.StreetWidth)), side = RoundDownToEven(_rng.NextInclusive(t.BlockSide));
                streets.Add((at, at + street));
                blocks.Add(new ValueRange<int>(at + street, at + street + side));
                at += street + side;
            }

            return blocks;
        }
    }

    private void FillBlock(Rectangle block)
    {
        var t = _template;
        var middle = Middle;
        float du = middle.X - (block.X + block.Width / 2f), dv = middle.Y - (block.Y + block.Height / 2f);
        var front = MathF.Abs(du) >= MathF.Abs(dv) ? du < 0 ? Side.SouthWest : Side.NorthEast : dv > 0 ? Side.SouthEast : Side.NorthWest;
        bool rowAlongV = front is Side.SouthWest or Side.NorthEast;
        int length = rowAlongV ? block.Height : block.Width, across = rowAlongV ? block.Width : block.Height, setback = _rng.NextInclusive(t.Setback);
        int depth = Math.Min(_rng.NextInclusive(t.BuildingDepth), across - setback - SideInset), yard = RoundDownToEven(across - setback - depth);
        if (yard < YardDepthMin)
            (depth, yard) = (across - setback - SideInset, 0);
        else
            depth = across - setback - yard;

        Corner[] corners = front switch
        {
            Side.SouthWest => [Corner.West, Corner.South],
            Side.NorthEast => [Corner.North, Corner.East],
            Side.SouthEast => [Corner.East, Corner.South],
            _ => [Corner.North, Corner.West]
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
            var shape = yard > 0 ? DrawNotchedShape(rect.Width, rect.Height, corners) : DrawNotchedShape(rect.Width, rect.Height);
            var origin = rect.Location;
            var own = shape
                .GetRects(origin)
                .SelectMany(GetCells)
                .ToHashSet();

            if (!own.All(IsNearMap) || own.Count(IsInsideMap) * 3 < own.Count)
                continue;

            _interiors.UnionWith(own);
            var used = new List<GridEdge>();
            var faces = GetInnerFaces(own).Where(edge => Enumerable.Range(1, 2).All(step => _streets.Contains(GetCellOutside(edge, step)) && !own.Contains(GetCellOutside(edge, step)))).ToArray();
            var breach = _rng.NextSingle() < t.StashShare ? PickEdges(faces.Where(edge => edge.Axis == EdgeAxis.U), 1, used).Cast<GridEdge?>().FirstOrDefault() : null;
            var doors = PickEdges(faces.Concat(faces.Where(edge => edge.Axis == EdgeAxis.U)), _rng.NextInclusive(t.DoorsPerBuilding), used).Select(edge => new Entrance(edge, false)).ToArray();
            _reserved.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            _buildings.Add(CreateBuilding(shape, origin, 0, _rng.NextSingle() < t.TallShare, doors, breach, null));
            if (breach is not null)
                _placed.Add(new PlacedScene(Enumerable.Range(0, _rng.NextInclusive(t.StashCash)).Select(CreateStashPiece).ToArray(), breach.Value.At));
        }

        if (_buildings.Count == built)
            return;

        var yardRect = ToLatticeRect(0, across - yard, length, yard);
        if (yard > 0)
            CloseYard(yardRect);

        _verges.UnionWith(GetCells(block).Where(cell => !_interiors.Contains(cell) && (yard == 0 || !yardRect.Contains(cell)) && IsInsideMap(cell)));
        if (_rng.NextSingle() < t.CurbShare)
        {
            _curbs.Add(new Building([block], GetCells(block).ToHashSet(), 0, Curb, 1, 0, [], null, null, CurbZ));
            _grass.UnionWith(GetCells(block).Where(cell => !_interiors.Contains(cell) && (yard == 0 || !yardRect.Contains(cell))));
        }

        return;

        Rectangle ToLatticeRect(int along, int inward, int alongSize, int inwardSize) => front switch
        {
            Side.SouthWest => new Rectangle(block.X + inward, block.Y + along, inwardSize, alongSize),
            Side.NorthEast => new Rectangle(block.Right - inward - inwardSize, block.Y + along, inwardSize, alongSize),
            Side.SouthEast => new Rectangle(block.X + along, block.Bottom - inward - inwardSize, alongSize, inwardSize),
            _ => new Rectangle(block.X + along, block.Y + inward, alongSize, inwardSize)
        };
    }

    private void CloseYard(Rectangle yard)
    {
        var cells = GetCells(yard).ToHashSet();
        var pieces = new List<FencePiece>();
        foreach (var side in Sides)
        {
            var normal = GetSideNormal(side);
            var edges = GetFaces(cells, side).ToHashSet();
            foreach (var edge in edges)
            {
                bool alongV = edge.Axis == EdgeAxis.U;
                int offset = alongV ? edge.At.Y - yard.Y : edge.At.X - yard.X;
                var next = alongV ? edge with { At = edge.At with { Y = edge.At.Y + 1 } } : edge with { At = edge.At with { X = edge.At.X + 1 } };
                var outside = alongV ? new Point(normal.X < 0 ? edge.At.X - 1 : edge.At.X, edge.At.Y) : new Point(edge.At.X, normal.Y < 0 ? edge.At.Y - 1 : edge.At.Y);
                if (offset % 2 == 0 && edges.Contains(next) && !_interiors.Contains(outside) && IsNearMap(outside))
                    pieces.Add(new FencePiece(side, alongV ? edge.At.X : edge.At.Y, alongV ? edge.At.Y : edge.At.X));
            }
        }

        var gates = pieces.Where(piece => FacesStreet(piece) && pieces.Contains(piece with { Start = piece.Start + 2 })).ToArray();
        var gate = gates.Length > 0 ? gates[_rng.Next(gates.Length)] : default(FencePiece?);
        var facing = pieces.Where(FacesStreet).ToArray();
        var torn = gate is not null || pieces.Count == 0 ? default(FencePiece?) : facing.Length > 0 ? facing[0] : pieces[_rng.Next(pieces.Count)];
        foreach (var piece in pieces)
        {
            _fence.Add(piece == gate ? new PlacedFence(piece, KnownObject.LatticeFence, Angle.North)
                : gate is not null && piece == gate.Value with { Start = gate.Value.Start + 2 } ? new PlacedFence(piece, KnownObject.LatticeFence, Angle.East)
                : piece == torn ? new PlacedFence(piece, KnownObject.TornLattice, Angle.East)
                : new PlacedFence(piece, KnownObject.LatticeWall, null));
        }

        _yards.Add(new Yard(yard, (YardUse)_rng.NextWeighted(_template.YardShares)));
        return;

        bool FacesStreet(FencePiece piece) => piece.Side is Side.SouthWest or Side.NorthEast && _streets.Contains(new Point(piece.Side == Side.SouthWest ? piece.Line - 1 : piece.Line, piece.Start));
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
            _map.Add(id, _grid.ToWorld(center.ToVector2()), 0, direction.Value);
        }
    }

    private void LayStreetSide()
    {
        foreach (var building in _buildings)
        {
            var paving = _rng.Next(2) == 0 ? KnownObject.BasementFloor : KnownObject.BasementFloorAlt;
            var doors = building.Doors.Select(door => door.Edge).ToArray();
            foreach (var side in new[] { Side.SouthWest, Side.SouthEast })
            {
                foreach (var run in GetFaces(building.Cells, side).GroupBy(edge => edge.Line))
                {
                    var ordered = run.OrderBy(edge => edge.Along).ToArray();
                    for (int k = 0; k < ordered.Length; k++)
                    {
                        var edge = ordered[k];
                        var outside = GetCellOutside(edge, 1);
                        if (!_streets.Contains(outside))
                            continue;

                        bool isSouthWest = side == Side.SouthWest;
                        _paving.Add(outside);
                        AddStreetPiece(paving, isSouthWest ? new PointF(edge.At.X - 0.91f, edge.At.Y + 0.01f) : new PointF(edge.At.X + 0.41f, edge.At.Y + 0.91f), 1, Angle.East);
                        if (k % LampStep == LampStep / 2 && doors.All(door => !door.IsNear(edge, 1)))
                            AddStreetPiece(KnownObject.StreetLamp, isSouthWest ? new PointF(edge.At.X - 0.57f, edge.At.Y + 0.5f) : new PointF(edge.At.X + 0.5f, edge.At.Y + 0.75f), 0, isSouthWest ? Angle.East : Angle.North);
                    }
                }
            }
        }

        _grass.ExceptWith(_paving);

        void AddStreetPiece(KnownObject id, PointF at, float z, Angle direction) => _map.Add(id, _grid.ToWorld(at.ToVector2()), z, direction, false);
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
        PlaceScenes(_template.Scenes.Where(scene => scene.Kind != SceneKind.Open).OrderBy(_ => _rng.Next()), _placed.Count + _buildings.Count * _rng.NextInclusive(_template.ScenesPerBuilding), anchors);
        foreach (var pickup in _template.Pickups)
        {
            PlaceScenes([new Scene(SceneKind.SouthWest, [new ScenePiece(pickup, -1.5f, 0, 1, Angle.North)])], _placed.Count + 1, anchors);
        }

        var reached = new HashSet<Point> { ToCell(start) };
        var queue = new Queue<Point>(reached);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var next in Sides.Select(GetSideNormal).Select(normal => cell + new Size(normal)).Where(next => _streets.Contains(next) && reached.Add(next)))
            {
                queue.Enqueue(next);
            }
        }

        var streets = reached
            .Where(cell => GetSquare(cell, 1).All(_streets.Contains))
            .Select(cell => new PointF(cell.X + 0.5f, cell.Y + 0.5f))
            .ToArray();

        PlacePacks(streets, start);
        var startWorld = new PointF(_grid.ToWorld(start.ToVector2()));
        var spots = streets.Where(spot => GetChebyshevDistance(spot, start) >= SpawnerStartReach && !_reserved.Contains(ToCell(spot))).ToArray();
        for (int spawner = _rng.NextInclusive(_template.SpawnerCount); spawner > 0 && spots.Length > 0; spawner--)
        {
            var at = spots[_rng.Next(spots.Length)];
            var near = GetNearestCrossing(at);
            var turns = new[] { new PointF(start.X, near.Y), new PointF(near.X, start.Y) }.Where(turn => _streets.Contains(ToCell(turn))).ToArray();
            PointF[] route = !_streets.Contains(ToCell(near)) ? [start] : turns.Length > 0 ? [near, turns[0], start] : [near, start];
            var world = _grid.ToWorld(at.ToVector2());
            var trigger = _rng.NextSingle() < _template.SpawnerStartShare ? new TriggerArea(Point.Truncate(startWorld), _template.SpawnerTriggerRadius) : new TriggerArea(Point.Truncate(new PointF(world)), LocalTriggerRadius);
            var program = SpawnerProgram.Create(DrawSpawnerMonsters(), trigger, route.Select(point => new PointF(_grid.ToWorld(point.ToVector2()))));
            _map.Add(KnownObject.Spawner, world, 0, Angle.North, false, program.ToPayload(), Army.Monsters);
            _reserved.Add(ToCell(at));
        }

        LayPlacedScenes();
    }

    private void LayYardUse(Rectangle yard, YardUse use)
    {
        if (use == YardUse.Parking)
        {
            for (float u = yard.X + YardEdge; u + ParkingCrate < yard.Right - 1; u += ParkingRow)
            {
                for (float v = yard.Y + YardEdge; v < yard.Bottom - 1; v += ParkingSlot)
                {
                    _placed.Add(new PlacedScene([new ScenePiece(KnownObject.Truck, DrawJitter(), DrawJitter(), 1, Angle.North), new ScenePiece(KnownObject.ZDummy, 0.05f, -0.05f, 0, 239),
                        new ScenePiece(ParkedCrates[_rng.Next(ParkedCrates.Length)], ParkingCrate + DrawJitter(), DrawJitter(), 2, _rng.Next(2) == 0 ? Angle.North : Angle.East)], new PointF(u, v)));
                }
            }
        }
        else if (use == YardUse.Playground)
        {
            bool rowsAlongU = yard.Width >= yard.Height;
            float length = rowsAlongU ? yard.Width : yard.Height, far = (rowsAlongU ? yard.Height : yard.Width) - YardEdge;
            var pieces = new List<ScenePiece>();
            for (float at = YardEdge; at < length - 1; at += PlaygroundStep)
            {
                pieces.Add(rowsAlongU ? new ScenePiece(KnownObject.Playground, at, YardEdge, 0, 182) : new ScenePiece(KnownObject.Playground, YardEdge, at, 0, 246));
                pieces.Add(rowsAlongU ? new ScenePiece(KnownObject.Playground, at, far, 0, 109) : new ScenePiece(KnownObject.Playground, far, at, 0, 173));
            }

            pieces.Add(new ScenePiece(KnownObject.Playground, rowsAlongU ? length / 2 : (YardEdge + far) / 2, rowsAlongU ? (YardEdge + far) / 2 : length / 2, 0, 146));
            _placed.Add(new PlacedScene(pieces.ToArray(), new PointF(yard.X, yard.Y)));
        }
        else
        {
            bool junk = use == YardUse.Junk;
            var scenes = _template.Scenes.Where(scene => scene.Kind == SceneKind.Open && !scene.Pieces.Any(piece => Greenery.Contains(piece.Id) || piece.Id is KnownObject.Truck or KnownObject.Playground)
                && scene.Pieces.Any(piece => piece.Id == KnownObject.Barrel) == junk).ToArray();

            var cells = GetCells(yard).Select(cell => new PointF(cell.X + 0.5f, cell.Y + 0.5f)).ToList();
            var anchors = Enum.GetValues<SceneKind>().ToDictionary(kind => kind, kind => kind == SceneKind.Open ? cells : []);
            int count = yard.Width * yard.Height / (junk ? JunkCellsPerScene : StorageCellsPerScene);
            PlaceScenes(Enumerable.Range(0, count).Select(_ => scenes[_rng.Next(scenes.Length)]), _placed.Count + count, anchors);
        }

        return;

        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * 0.2f;
    }
}
