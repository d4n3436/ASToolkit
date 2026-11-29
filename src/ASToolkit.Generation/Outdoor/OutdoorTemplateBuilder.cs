using System.Drawing;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Outdoor;

internal sealed partial class OutdoorTemplateBuilder : OutdoorBuilder
{
    private const int FencePiece = 2;
    private const int LampSpacing = 3;
    private const int OpeningClearance = 2;
    private const float Margin = 120;
    private const float SizeStep = 100;
    private const int FitSteps = 2000;
    private const int OpenReach = 6;
    private const int BreachFromEnd = 3;
    private const int BreachClearance = 2;
    private const int PocketHalfWidth = 4;
    private const int FiringReach = 8;
    private const float TornReach = 9;
    private const int PocketSceneReach = 3;
    private const int PocketSceneDepth = 2;
    private const float RoadHalfWidth = 90;
    private const float RoadOvershoot = 18;
    private const int RoadPoints = 16;
    private const float GrassRowStep = 47;
    private const float GrassTileStep = 132;

    private readonly HashSet<Cell> _yard = [];
    private readonly HashSet<Cell> _openings = [];
    private readonly HashSet<Cell> _grass = [];
    private readonly HashSet<Cell> _fenceRing = [];
    private readonly List<UnitRect> _plots = [];
    private readonly List<OutdoorFencePiece> _fence = [];
    private readonly List<(OutdoorShape Shape, PointF Origin)> _shapes = [];
    private OutdoorFencePiece[] _gate = [];
    private OutdoorFencePiece _torn;
    private PointF _start;
    private PointF[] _road = [];

    public OutdoorTemplateBuilder(Random rng, OutdoorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
        : base(rng, template, armies, objects, model)
    {
    }

    private int TightCells => (int)MathF.Ceiling(_template.TightGap);

    public BuiltLevel Build(IReadOnlyList<string> musicLines)
    {
        DrawYard();
        PlaceBuildings();
        _map.Source = SpriteSource.Layout;
        LayFence();
        _buildings.ForEach(LayBuilding);
        _map.Source = SpriteSource.Model;
        LayScenes();
        _map.Source = SpriteSource.Layout;
        DrawGrassBands();
        LayTiles(KnownObject.Grass, GrassTileStep, GrassRowStep, 0);
        LayGrassClumps((x, y) => _lattice.GetCell(x, y) is var cell && !_interiors.Contains(cell) && (_yard.Contains(cell) ? _grass.Contains(cell) : !IsOnRoad(new PointF(x, y))));
        var exit = _buildings[^1];
        var trigger = _lattice.ToWorld(exit.Breach!.Value.A + exit.Shift, exit.Breach.Value.B - 0.75f);
        return FinishLevel(_start, KnownObject.PlayerLegs, new LevelScript { MusicLines = musicLines, DoorsOpen = false, Exit = new TriggerArea(Point.Truncate(trigger), _template.ExitRadius) });
    }

    protected override bool CanPieceStand(Cell cell, KnownObject id, bool isRemains) =>
        _yard.Contains(cell) ? !_fenceRing.Contains(cell) : isRemains && !GetSquare(cell, 1).Any(_yard.Contains) && !IsOnRoad(_lattice.GetCenter(cell));

    private void DrawYard()
    {
        var t = _template;
        var shapes = Enumerable.Range(0, _rng.NextInclusive(t.BuildingCount))
            .Select(_ => DrawShape())
            .OrderByDescending(shape => shape.Area)
            .ToList();

        shapes[^1] = FitExitShape(shapes[^1]);
        bool alongU = _rng.Next(2) == 0, exitHigh = _rng.Next(2) == 0;
        int rows = Math.Min(_rng.NextInclusive(t.RowCount), shapes.Count - 1);
        int[] gaps = Enumerable.Range(0, 4 * shapes.Count)
            .Select(_ => _rng.NextInclusive(t.Gap))
            .ToArray();

        float[] shares = shapes.Select(_ => _rng.NextSingle()).ToArray();
        float gateShare = _rng.NextSingle(), tornShare = _rng.NextSingle();
        int approach = _rng.NextInclusive(t.ApproachDistance), sideways = _rng.NextInclusive(t.ApproachSideways), bend = _rng.NextInclusive(t.RoadBend);
        for (int step = 0; ; step++)
        {
            ArrangePlots(shapes, rows, alongU, exitHigh, gaps, shares);
            PlaceOpenings(gateShare, tornShare, approach, sideways);
            if (FitsMap())
                break;

            if (step == FitSteps)
                throw new InvalidOperationException("The yard does not fit the map.");

            int widest = Enumerable.Range(0, gaps.Length).MaxBy(i => gaps[i]);
            int largest = Enumerable.Range(0, shapes.Count).MaxBy(i => shapes[i].Area);
            if (gaps[widest] > t.Gap.Min)
                gaps[widest]--;
            else if (approach > t.ApproachDistance.Min)
                approach--;
            else if (Math.Max(shapes[largest].Width, shapes[largest].Depth) > t.ShortSide.Min)
                shapes[largest] = largest == shapes.Count - 1 ? FitExitShape(ShrinkShape(shapes[largest])) : ShrinkShape(shapes[largest]);
            else if (shapes.Count > Math.Max(t.BuildingCount.Min, rows + 1))
                shapes.RemoveAt(shapes.Count - 2);
        }

        var gate = GetGateCenter();
        var outside = new PointF(gate.X - 1, gate.Y);
        var middle = new PointF((outside.X + _start.X) / 2, (outside.Y + _start.Y) / 2 + bend);
        _road = Enumerable.Range(0, RoadPoints + 1)
            .Select(i => i / (float)RoadPoints)
            .Select(k => new PointF((1 - k) * (1 - k) * outside.X + 2 * k * (1 - k) * middle.X + k * k * _start.X, (1 - k) * (1 - k) * outside.Y + 2 * k * (1 - k) * middle.Y + k * k * _start.Y))
            .Append(new PointF(_start.X - RoadOvershoot, _start.Y))
            .ToArray();
    }

    private OutdoorShape FitExitShape(OutdoorShape exit) => exit with
    {
        Notches = exit.Notches.Where(notch => notch.Corner != OutdoorCorner.East)
            .Select(notch => notch.Corner == OutdoorCorner.South ? notch with { Width = Math.Min(notch.Width, exit.Width - BreachFromEnd - BreachClearance) } : notch)
            .Where(notch => notch.Width >= _template.NotchSide.Min).ToArray()
    };

    private OutdoorShape ShrinkShape(OutdoorShape shape)
    {
        int least = _template.ShortSide.Min;
        return ClampNotches(shape.Width >= shape.Depth ? shape with { Width = Math.Max(least, shape.Width - 1) } : shape with { Depth = Math.Max(least, shape.Depth - 1) });
    }

    private void ArrangePlots(List<OutdoorShape> shapes, int rows, bool alongU, bool exitHigh, int[] gaps, float[] shares)
    {
        int n = shapes.Count, perRow = (int)MathF.Ceiling((n - 1) / (float)rows);
        int GetAlongSize(int i) => alongU ? shapes[i].Width : shapes[i].Depth;
        int GetCrossSize(int i) => alongU ? shapes[i].Depth : shapes[i].Width;
        float exitEnd = alongU ? _template.TightGap : _template.Pocket, exitSide = alongU ? _template.Pocket : _template.TightGap;
        int GetCrossSpan(int i) => gaps[4 * i + 2] + GetCrossSize(i) + (i == n - 1 ? (int)MathF.Ceiling(exitSide) : gaps[4 * i + 3]);
        int SnapToFencePiece(float x, bool up) => (int)(up ? MathF.Ceiling(x / FencePiece) : MathF.Floor(x / FencePiece)) * FencePiece;
        UnitRect ToPlotRect(float a0, float c0, float a1, float c1) => alongU
            ? UnitRect.FromEdges(SnapToFencePiece(a0, false), SnapToFencePiece(c0, false), SnapToFencePiece(a1, true), SnapToFencePiece(c1, true))
            : UnitRect.FromEdges(SnapToFencePiece(c0, false), SnapToFencePiece(a0, false), SnapToFencePiece(c1, true), SnapToFencePiece(a1, true));

        _shapes.Clear();
        _plots.Clear();
        int rowStart = 0;
        for (int r = 0; r < rows; r++)
        {
            int[] members = Enumerable.Range(r * perRow, Math.Min(perRow, n - 1 - r * perRow)).ToArray();
            bool last = r == rows - 1;
            int rowCross = members.Max(GetCrossSpan), exitCross = GetCrossSpan(n - 1);
            if (last && Math.Abs(exitCross - rowCross) < FencePiece)
                rowCross = exitCross = Math.Max(rowCross, exitCross);

            int along = 0;
            foreach (int i in members)
            {
                along += gaps[4 * i];
                int cross = rowStart + gaps[4 * i + 2] + (int)MathF.Round(shares[i] * (rowCross - GetCrossSpan(i)));
                _shapes.Add((shapes[i], alongU ? new PointF(along, cross) : new PointF(cross, along)));
                along += GetAlongSize(i);
            }

            along += last ? gaps[4 * (n - 1)] : gaps[4 * members[^1] + 1];
            _plots.Add(ToPlotRect(0, rowStart, along, rowStart + rowCross));
            if (last)
            {
                float crossStart = rowStart + (exitHigh ? rowCross - exitCross : 0);
                var plot = ToPlotRect(along - gaps[4 * (n - 1)], crossStart, along + GetAlongSize(n - 1) + exitEnd, crossStart + exitCross);
                float exitAlong = (alongU ? plot.EndU : plot.EndV) - exitEnd - GetAlongSize(n - 1), exitCrossAt = (alongU ? plot.EndV : plot.EndU) - exitSide - GetCrossSize(n - 1);
                _shapes.Add((shapes[^1], alongU ? new PointF(exitAlong, exitCrossAt) : new PointF(exitCrossAt, exitAlong)));
                _plots.Add(plot);
            }

            rowStart += rowCross;
        }

        _yard.Clear();
        _yard.UnionWith(_plots.SelectMany(GetCells));
        _fence.Clear();
        var blocks = _plots.SelectMany(rect => GetCells(rect).Where(cell => (cell.U - rect.U) % FencePiece == 0 && (cell.V - rect.V) % FencePiece == 0)).ToHashSet();
        foreach (var block in blocks.OrderBy(block => block.U).ThenBy(block => block.V))
        {
            foreach (var side in Sides)
            {
                var normal = GetSideNormal(side);
                if (blocks.Contains(new Cell(block.U + normal.X * FencePiece, block.V + normal.Y * FencePiece)))
                    continue;

                bool alongV = side is OutdoorSide.NorthEast or OutdoorSide.SouthWest;
                int line = alongV ? block.U + Math.Max(normal.X, 0) * FencePiece : block.V + Math.Max(normal.Y, 0) * FencePiece;
                _fence.Add(new OutdoorFencePiece(side, line, alongV ? block.V : block.U));
            }
        }
    }

    private void PlaceOpenings(float gateShare, float tornShare, int approach, int sideways)
    {
        var pieces = _fence.ToHashSet();
        bool IsInsideRun(OutdoorFencePiece piece, int before, int after) =>
            Enumerable.Range(-before, before + after + 1).All(k => pieces.Contains(piece with { Start = piece.Start + k * FencePiece }));

        var (exit, origin) = _shapes[^1];
        var breach = new PointF(origin.X + exit.Width - BreachFromEnd, origin.Y + exit.Depth);
        float GetBreachDistance(OutdoorFencePiece piece) => MathF.Max(MathF.Abs(GetFenceCenter(piece).X - breach.X), MathF.Abs(GetFenceCenter(piece).Y - breach.Y));
        bool IsOutsideYard(OutdoorFencePiece piece, int depth, int along) => Enumerable.Range(1, depth).All(k => Enumerable.Range(piece.Start - FencePiece, along + 2 * FencePiece)
            .All(at => !_yard.Contains(piece.Side == OutdoorSide.SouthWest ? new Cell(piece.Line - k, at) : new Cell(at, piece.Line + k - 1))));
        var gates = _fence
            .Where(piece => piece.Side == OutdoorSide.SouthWest && IsInsideRun(piece, 1, 2) && IsOutsideYard(piece, approach + FencePiece, 2 * FencePiece))
            .OrderBy(piece => piece.Line)
            .ThenBy(piece => piece.Start)
            .ToArray();

        var runs = _fence
            .Where(piece => piece.Side == OutdoorSide.SouthEast && IsInsideRun(piece, 1, 1) && IsOutsideYard(piece, FencePiece, FencePiece))
            .OrderBy(piece => piece.Line)
            .ThenBy(piece => piece.Start)
            .ToArray();

        var far = runs.Where(piece => GetBreachDistance(piece) >= TornReach).ToArray();
        var torn = far.Length > 0 ? far : [runs.MaxBy(GetBreachDistance)];
        var first = gates[(int)(gateShare * gates.Length)];
        _gate = [first, first with { Start = first.Start + FencePiece }];
        _torn = torn[(int)(tornShare * torn.Length)];
        var gate = GetGateCenter();
        _start = new PointF(gate.X - approach, gate.Y + sideways);
    }

    private PointF GetGateCenter()
    {
        var (a, b) = (GetFenceCenter(_gate[0]), GetFenceCenter(_gate[^1]));
        return new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    }

    private bool FitsMap()
    {
        var points = _plots
            .SelectMany(rect => new[] { new PointF(rect.U, rect.V), new PointF(rect.EndU, rect.V), new PointF(rect.U, rect.EndV), new PointF(rect.EndU, rect.EndV) })
            .Append(new PointF(_start.X - 1, _start.Y - 1))
            .Append(new PointF(_start.X + 1, _start.Y + 1))
            .ToArray();

        float minX = points.Min(p => StepX * (p.X + p.Y)), maxX = points.Max(p => StepX * (p.X + p.Y));
        float minY = points.Min(p => StepY * (p.Y - p.X)), maxY = points.Max(p => StepY * (p.Y - p.X));
        SizeF need = new(maxX - minX + 2 * Margin, maxY - minY + 2 * Margin), least = _template.Size, most = _template.MaxSize;
        _size = new SizeF(Math.Clamp(MathF.Ceiling(need.Width / SizeStep) * SizeStep, least.Width, most.Width), Math.Clamp(MathF.Ceiling(need.Height / SizeStep) * SizeStep, least.Height, most.Height));
        _lattice = new Lattice(StepX, StepY, (_size.Width - maxX - minX) / 2, (_size.Height - maxY - minY) / 2);
        return need.Width <= most.Width && need.Height <= most.Height;
    }

    private void PlaceBuildings()
    {
        var t = _template;
        var footprints = _shapes
            .Select(placed => (Origin: new Cell((int)MathF.Floor(placed.Origin.X), (int)placed.Origin.Y), Shift: placed.Origin.X - MathF.Floor(placed.Origin.X)))
            .Select((at, i) => (at.Origin, at.Shift, Rects: _shapes[i].Shape.GetRects(at.Origin)))
            .ToArray();

        foreach ((var _, float shift, var rects) in footprints)
        {
            _interiors.UnionWith(rects.SelectMany(GetCells).SelectMany(cell => shift > 0 ? [cell, cell with { U = cell.U + 1 }] : new[] { cell }));
        }

        int spawners = _rng.NextInclusive(t.SpawnerCount);
        for (int i = footprints.Length - 1; i >= 0; i--)
        {
            (var origin, float shift, var rects) = footprints[i];
            var own = rects.SelectMany(GetCells).ToHashSet();
            var faces = GetInnerFaces(own);
            bool IsOpenYard(EdgeKey edge, int depth) => Enumerable.Range(1, depth).All(step => _yard.Contains(GetCellOutside(edge, step)) && !_interiors.Contains(GetCellOutside(edge, step)));
            var used = new List<EdgeKey>();
            EdgeKey? breach = null;
            if (i == footprints.Length - 1)
            {
                var shape = _shapes[i].Shape;
                var edge = new EdgeKey('v', origin.U + shape.Width - BreachFromEnd, origin.V + shape.Depth);
                if (!faces.Contains(edge) || !Enumerable.Range(-BreachClearance, BreachClearance + BreachFromEnd).All(k => IsOpenYard(edge with { A = edge.A + k }, t.Pocket)))
                    throw new InvalidOperationException("The exit building does not have a south-east wall over its pocket.");

                breach = edge;
                used.Add(edge);
                _reserved.UnionWith(Enumerable.Range(-FiringReach, FiringReach + PocketHalfWidth + 1).SelectMany(k => Enumerable.Range(1, t.Pocket).Select(step => GetCellOutside(edge with { A = edge.A + k }, step))));
                _blastFree.UnionWith(GetSquare(GetCellOutside(edge, 1), BlastFreeReach));
            }

            var spawn = spawners > 0 && breach is null ? PickEdges(faces.Where(edge => edge.Axis == 'v' && IsOpenYard(edge, SpawnTriggerReach)), 1, used).Cast<EdgeKey?>().FirstOrDefault() : null;
            spawners -= spawn is null ? 0 : 1;
            if (spawn is not null)
                _blastFree.UnionWith(GetSquare(GetCellOutside(spawn.Value, SpawnTriggerReach), BlastFreeReach));

            var candidates = faces.Where(edge => IsOpenYard(edge, 2)).ToArray();
            var doubles = i == 0 ? candidates.Where(edge => edge.Axis == 'v' && candidates.Contains(edge with { A = edge.A - 1 })).ToArray() : [];
            var doors = PickEdges(doubles, 1, used).Select(edge => new OutdoorDoor(edge, OutdoorDoorKind.Double)).ToList();
            used.AddRange(doors.Select(door => door.Edge with { A = door.Edge.A - 1 }));
            doors.AddRange(PickEdges(candidates, i == 0 ? 2 - doors.Count : _rng.NextSingle() < t.SecondDoorShare ? 2 : 1, used).Select(edge => new OutdoorDoor(edge, OutdoorDoorKind.Small)));
            _reserved.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            _openings.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            bool isTall = i < (int)MathF.Ceiling(footprints.Length * t.TallShare) && i < footprints.Length - 1;
            _buildings.Insert(0, CreateBuilding(_shapes[i].Shape, origin, shift, isTall, doors.ToArray(), breach, spawn));
        }
    }

    private void LayFence()
    {
        var posts = new List<(PointF Point, Angle Direction)>();
        var pieces = _fence.ToHashSet();
        foreach (var piece in _fence)
        {
            var center = GetFenceCenter(piece);
            var world = _lattice.ToWorld(center.X, center.Y);
            int gate = Array.IndexOf(_gate, piece);
            if (gate >= 0 || piece == _torn)
            {
                _map.Add(gate >= 0 ? KnownObject.LatticeFence : KnownObject.TornLattice, world.X, world.Y, 0, gate == 1 ? Angle.South : Angle.North);
                _openings.UnionWith(GetSquare(new Cell((int)MathF.Floor(center.X), (int)MathF.Floor(center.Y)), OpeningClearance));
            }
            else
            {
                LayFencePiece(piece);
            }

            if (piece.Side != OutdoorSide.NorthWest && pieces.Contains(piece with { Start = piece.Start + FencePiece }))
            {
                var post = piece.Side is OutdoorSide.NorthEast or OutdoorSide.SouthWest ? new PointF(center.X, center.Y + 1) : new PointF(center.X + 1, center.Y);
                posts.Add((post, piece.Side switch { OutdoorSide.SouthWest => Angle.West, OutdoorSide.NorthEast => Angle.East, _ => Angle.South }));
            }
        }

        _reserved.UnionWith(_openings);
        var openings = _gate
            .Append(_torn)
            .Select(GetFenceCenter)
            .ToArray();

        var lit = posts.Where(post => openings.All(opening => MathF.Max(MathF.Abs(opening.X - post.Point.X), MathF.Abs(opening.Y - post.Point.Y)) > FencePiece)).ToArray();
        for (int i = _rng.Next(LampSpacing); i < lit.Length; i += LampSpacing)
        {
            var world = _lattice.ToWorld(lit[i].Point.X, lit[i].Point.Y);
            _map.Add(KnownObject.StreetLamp, world.X, world.Y, 0, lit[i].Direction, unique: false);
        }
    }

    private void LayScenes()
    {
        var t = _template;
        var exit = _buildings[^1];
        var breach = exit.Breach!.Value;
        _placed.Add((t.BreachScene, new PointF(breach.A + 0.5f + exit.Shift, breach.B + 0.5f)));
        _placed.Add((t.PocketScene, new PointF(breach.A + BreachFromEnd + TightCells - PocketSceneReach, breach.B + t.Pocket - PocketSceneDepth)));
        KeepWalkClear(new Cell(_torn.Start, _torn.Line - 1), GetCellOutside(breach, 1));
        _fenceRing.UnionWith(_fence.Where(piece => piece.Side is OutdoorSide.SouthEast or OutdoorSide.SouthWest)
            .SelectMany(piece => Enumerable.Range(piece.Start, FencePiece).Select(along => piece.Side == OutdoorSide.SouthEast ? new Cell(along, piece.Line - 1) : new Cell(piece.Line, along))));
        CreateOccupancy(GetMapCells().Where(cell => !_interiors.Contains(cell)), ToCell(_start), _fence.Where(piece => !_gate.Contains(piece) && piece != _torn));
        var anchors = GetBuildingAnchors();
        HashSet<(int Line, int At)> FenceFaces(OutdoorSide side) => _fence.Where(piece => piece.Side == side).SelectMany(piece => new[] { (piece.Line, piece.Start), (piece.Line, piece.Start + 1) }).ToHashSet();
        AddFaceAnchors(anchors, FenceFaces(OutdoorSide.NorthEast), FenceFaces(OutdoorSide.NorthWest), 0, false);
        anchors[OutdoorSceneKind.Open].AddRange(_plots.SelectMany(rect => GetCells(rect.Inflate(OpenReach))).Distinct().Where(cell => !_interiors.Contains(cell)).Select(cell => new PointF(cell.U + 0.5f, cell.V + 0.5f)));
        PlaceScenes(t.Scenes.OrderBy(_ => _rng.Next()).Prepend(t.CashRow), _placed.Count + 1 + _buildings.Count * _rng.NextInclusive(t.ScenesPerBuilding), anchors);
        var open = anchors[OutdoorSceneKind.Open].Where(anchor => _yard.Contains(ToCell(anchor))).ToArray();
        var key = t.KeyScene.Length == 0 ? null : TryPlaceScene(new OutdoorScene(OutdoorSceneKind.Open, t.KeyScene), open.Where(anchor => GetChebyshevDistance(anchor, new PointF(breach.A + exit.Shift, breach.B)) >= t.KeyReach).ToArray());
        if (key is not null)
        {
            _placed.Add((t.KeyScene, key.Value));
        }

        PlacePacks(open, _start);
        LayPlacedScenes();
    }

    private void KeepWalkClear(Cell from, Cell to)
    {
        var clear = _yard.Where(cell => GetSquare(cell, 1).All(near => _yard.Contains(near) && !_interiors.Contains(near))).ToHashSet();
        var first = clear.MinBy(cell => Math.Abs(cell.U - from.U) + Math.Abs(cell.V - from.V));
        var last = clear.MinBy(cell => Math.Abs(cell.U - to.U) + Math.Abs(cell.V - to.V));
        var previous = new Dictionary<Cell, Cell> { [first] = first };
        var queue = new Queue<Cell>([first]);
        while (queue.TryDequeue(out var cell) && cell != last)
        {
            foreach (var next in Sides.Select(GetSideNormal).Select(normal => new Cell(cell.U + normal.X, cell.V + normal.Y)).Where(next => clear.Contains(next) && previous.TryAdd(next, cell)))
            {
                queue.Enqueue(next);
            }
        }

        if (!previous.ContainsKey(last))
            throw new InvalidOperationException("The breach pocket cannot be reached from the torn piece.");

        for (var cell = last; cell != first; cell = previous[cell])
        {
            _reserved.UnionWith(GetSquare(cell, 1));
        }

        _reserved.UnionWith(GetSquare(first, 1));
    }

    private void DrawGrassBands()
    {
        var t = _template;
        foreach (var building in _buildings)
        {
            foreach (var side in Sides)
            {
                var normal = GetSideNormal(side);
                foreach (var run in GetFaces(building.Cells, side).GroupBy(edge => edge.Axis == 'u' ? edge.A : edge.B).Where(_ => _rng.NextSingle() < t.BandShare))
                {
                    AddBand(run.Select(edge => normal.X + normal.Y < 0 ? new Cell(edge.A + Math.Min(normal.X, 0), edge.B + Math.Min(normal.Y, 0)) : new Cell(edge.A, edge.B)), normal, _rng.NextInclusive(t.BuildingBand));
                }
            }
        }

        foreach (var run in _fence.GroupBy(piece => (piece.Side, piece.Line)).Where(_ => _rng.NextSingle() < t.BandShare))
        {
            var normal = GetSideNormal(run.Key.Side);
            var inward = new Point(-normal.X, -normal.Y);
            AddBand(run.SelectMany(piece => Enumerable.Range(piece.Start, FencePiece))
                .Select(along => normal.X != 0 ? new Cell(run.Key.Line + Math.Min(-normal.X, 0), along) : new Cell(along, run.Key.Line + Math.Min(-normal.Y, 0))), inward, _rng.NextInclusive(t.FenceBand));
        }

        _grass.ExceptWith(_openings);
        _grass.ExceptWith(_interiors);
        return;
        
        void AddBand(IEnumerable<Cell> cells, Point inward, int depth) => _grass.UnionWith(cells.SelectMany(cell => Enumerable.Range(0, depth).Select(k => new Cell(cell.U + inward.X * k, cell.V + inward.Y * k))));
    }

    private bool IsOnRoad(PointF world) => _road.Zip(_road.Skip(1)).Any(pair =>
        new MapSegment(_lattice.ToWorld(pair.First.X, pair.First.Y), _lattice.ToWorld(pair.Second.X, pair.Second.Y)).MeasureDistance(world) < RoadHalfWidth);
}
