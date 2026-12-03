using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Exterior;

internal sealed class CampaignBuilder : ExteriorBuilder
{
    private const int FencePieceSize = 2;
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
    private static readonly float[] PocketShifts = [0, 0.5f, -0.5f, 1, -1, 1.5f, -1.5f, 2];

    private readonly HashSet<Point> _yard = [];
    private readonly HashSet<Point> _openings = [];
    private readonly HashSet<Point> _grass = [];
    private readonly HashSet<Point> _fenceRing = [];
    private readonly List<Rectangle> _plots = [];
    private readonly List<FencePiece> _fence = [];
    private readonly List<PlacedShape> _shapes = [];
    private FencePiece[] _gate = [];
    private FencePiece _torn;
    private PointF _start;
    private PointF[] _road = [];

    public CampaignBuilder(Random rng, ExteriorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
        : base(rng, template, armies, objects, model)
    {
    }

    private int TightCells => (int)MathF.Ceiling(_template.TightGap);

    public override (MapResourceBuilder Map, LevelScript Script) Build()
    {
        DrawYard();
        if (Failure is null)
        {
            PlaceBuildings();
        }

        if (Failure is not null)
        {
            return default;
        }

        LayFence();
        _buildings.ForEach(LayBuilding);
        LayScenes();
        if (Failure is not null)
        {
            return default;
        }

        DrawGrassBands();
        LayTiles(KnownObject.Grass, GrassTileStep, GrassRowStep, 0);
        LayGrassClumps();
        var exit = _buildings[^1];
        var trigger = _grid.ToWorld(new Vector2(exit.Breach!.Value.At.X + exit.Shift, exit.Breach.Value.At.Y - 0.75f));
        return FinishLevel(_start, KnownObject.PlayerLegs, new LevelScript
        {
            MusicLines = LevelScriptWriter.GetMusicLines(1, false), DoorsOpen = false, Exit = new TriggerArea(Point.Truncate(new PointF(trigger)), _template.ExitRadius)
        });
    }

    protected override bool IsGrass(Vector2 position)
    {
        var cell = _grid.GetCell(position);

        return !_interiors.Contains(cell) && (_yard.Contains(cell) ? _grass.Contains(cell) : !IsOnRoad(position));
    }

    protected override bool CanPieceStand(Point cell, KnownObject id, bool isRemains) =>
        _yard.Contains(cell) ? !_fenceRing.Contains(cell) : isRemains && !GetSquare(cell, 1).Any(_yard.Contains) && !IsOnRoad(_grid.GetCenter(cell));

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
            if (IsInsideMap())
                break;

            if (step == FitSteps)
            {
                Fail("The yard does not fit the map.");
                return;
            }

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

    private Shape FitExitShape(Shape exit) => exit with
    {
        Notches = exit.Notches.Where(notch => notch.Corner != Corner.East)
            .Select(notch => notch.Corner == Corner.South ? notch with { Width = Math.Min(notch.Width, exit.Width - BreachFromEnd - BreachClearance) } : notch)
            .Where(notch => notch.Width >= _template.NotchSide.Min).ToArray()
    };

    private Shape ShrinkShape(Shape shape)
    {
        int least = _template.ShortSide.Min;
        return ClampNotches(shape.Width >= shape.Depth ? shape with { Width = Math.Max(least, shape.Width - 1) } : shape with { Depth = Math.Max(least, shape.Depth - 1) });
    }

    private void ArrangePlots(List<Shape> shapes, int rows, bool alongU, bool exitHigh, int[] gaps, float[] shares)
    {
        int n = shapes.Count, perRow = (int)MathF.Ceiling((n - 1) / (float)rows);
        float exitEnd = alongU ? _template.TightGap : _template.Pocket, exitSide = alongU ? _template.Pocket : _template.TightGap;

        _shapes.Clear();
        _plots.Clear();
        int rowStart = 0;
        for (int r = 0; r < rows; r++)
        {
            int[] members = Enumerable.Range(r * perRow, Math.Min(perRow, n - 1 - r * perRow)).ToArray();
            bool last = r == rows - 1;
            int rowCross = members.Max(GetCrossSpan), exitCross = GetCrossSpan(n - 1);
            if (last && Math.Abs(exitCross - rowCross) < FencePieceSize)
                rowCross = exitCross = Math.Max(rowCross, exitCross);

            int along = 0;
            foreach (int i in members)
            {
                along += gaps[4 * i];
                int cross = rowStart + gaps[4 * i + 2] + (int)MathF.Round(shares[i] * (rowCross - GetCrossSpan(i)));
                _shapes.Add(new PlacedShape(shapes[i], alongU ? new PointF(along, cross) : new PointF(cross, along)));
                along += GetAlongSize(i);
            }

            along += last ? gaps[4 * (n - 1)] : gaps[4 * members[^1] + 1];
            _plots.Add(ToPlotRect(0, rowStart, along, rowStart + rowCross));
            if (last)
            {
                float crossStart = rowStart + (exitHigh ? rowCross - exitCross : 0);
                var plot = ToPlotRect(along - gaps[4 * (n - 1)], crossStart, along + GetAlongSize(n - 1) + exitEnd, crossStart + exitCross);
                float exitAlong = (alongU ? plot.Right : plot.Bottom) - exitEnd - GetAlongSize(n - 1), exitCrossAt = (alongU ? plot.Bottom : plot.Right) - exitSide - GetCrossSize(n - 1);
                _shapes.Add(new PlacedShape(shapes[^1], alongU ? new PointF(exitAlong, exitCrossAt) : new PointF(exitCrossAt, exitAlong)));
                _plots.Add(plot);
            }

            rowStart += rowCross;
        }

        _yard.Clear();
        _yard.UnionWith(_plots.SelectMany(GetCells));
        _fence.Clear();
        var blocks = _plots.SelectMany(rect => GetCells(rect).Where(cell => (cell.X - rect.X) % FencePieceSize == 0 && (cell.Y - rect.Y) % FencePieceSize == 0)).ToHashSet();
        foreach (var block in blocks.OrderBy(block => block.X).ThenBy(block => block.Y))
        {
            foreach (var side in Sides)
            {
                var normal = GetSideNormal(side);
                if (blocks.Contains(new Point(block.X + normal.X * FencePieceSize, block.Y + normal.Y * FencePieceSize)))
                    continue;

                bool alongV = side is Side.NorthEast or Side.SouthWest;
                int line = alongV ? block.X + Math.Max(normal.X, 0) * FencePieceSize : block.Y + Math.Max(normal.Y, 0) * FencePieceSize;
                _fence.Add(new FencePiece(side, line, alongV ? block.Y : block.X));
            }
        }

        return;

        int GetAlongSize(int i) => alongU ? shapes[i].Width : shapes[i].Depth;
        int GetCrossSize(int i) => alongU ? shapes[i].Depth : shapes[i].Width;
        int GetCrossSpan(int i) => gaps[4 * i + 2] + GetCrossSize(i) + (i == n - 1 ? (int)MathF.Ceiling(exitSide) : gaps[4 * i + 3]);

        int SnapToFencePiece(float x, bool up) => (int)(up ? MathF.Ceiling(x / FencePieceSize) : MathF.Floor(x / FencePieceSize)) * FencePieceSize;

        Rectangle ToPlotRect(float a0, float c0, float a1, float c1) => alongU
            ? Rectangle.FromLTRB(SnapToFencePiece(a0, false), SnapToFencePiece(c0, false), SnapToFencePiece(a1, true), SnapToFencePiece(c1, true))
            : Rectangle.FromLTRB(SnapToFencePiece(c0, false), SnapToFencePiece(a0, false), SnapToFencePiece(c1, true), SnapToFencePiece(a1, true));
    }

    private void PlaceOpenings(float gateShare, float tornShare, int approach, int sideways)
    {
        var pieces = _fence.ToHashSet();
        var (exit, origin) = _shapes[^1];
        var breach = new PointF(origin.X + exit.Width - BreachFromEnd, origin.Y + exit.Depth);

        var gates = _fence
            .Where(piece => piece.Side == Side.SouthWest && IsInsideRun(piece, 1, 2) && IsOutsideYard(piece, approach + FencePieceSize, 2 * FencePieceSize))
            .OrderBy(piece => piece.Line)
            .ThenBy(piece => piece.Start)
            .ToArray();

        var runs = _fence
            .Where(piece => piece.Side == Side.SouthEast && IsInsideRun(piece, 1, 1) && IsOutsideYard(piece, FencePieceSize, FencePieceSize))
            .OrderBy(piece => piece.Line)
            .ThenBy(piece => piece.Start)
            .ToArray();

        var far = runs.Where(piece => GetBreachDistance(piece) >= TornReach).ToArray();
        var torn = far.Length > 0 ? far : [runs.MaxBy(GetBreachDistance)];
        var first = gates[(int)(gateShare * gates.Length)];
        _gate = [first, first with { Start = first.Start + FencePieceSize }];
        _torn = torn[(int)(tornShare * torn.Length)];
        var gate = GetGateCenter();
        _start = new PointF(gate.X - approach, gate.Y + sideways);
        return;

        bool IsInsideRun(FencePiece piece, int before, int after) => Enumerable.Range(-before, before + after + 1).All(k => pieces.Contains(piece with { Start = piece.Start + k * FencePieceSize }));

        float GetBreachDistance(FencePiece piece) => MathF.Max(MathF.Abs(GetFenceCenter(piece).X - breach.X), MathF.Abs(GetFenceCenter(piece).Y - breach.Y));

        bool IsOutsideYard(FencePiece piece, int depth, int along) => Enumerable.Range(1, depth).All(k => Enumerable.Range(piece.Start - FencePieceSize, along + 2 * FencePieceSize)
            .All(at => !_yard.Contains(piece.Side == Side.SouthWest ? new Point(piece.Line - k, at) : new Point(at, piece.Line + k - 1))));
    }

    private PointF GetGateCenter()
    {
        var (a, b) = (GetFenceCenter(_gate[0]), GetFenceCenter(_gate[^1]));
        return new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    }

    private bool IsInsideMap()
    {
        var step = _grid.Step;
        var points = _plots
            .SelectMany(rect => new[] { new PointF(rect.X, rect.Y), new PointF(rect.Right, rect.Y), new PointF(rect.X, rect.Bottom), new PointF(rect.Right, rect.Bottom) })
            .Append(_start - new SizeF(1, 1))
            .Append(_start + new SizeF(1, 1))
            .ToArray();

        float minX = points.Min(p => step.X * (p.X + p.Y)), maxX = points.Max(p => step.X * (p.X + p.Y));
        float minY = points.Min(p => step.Y * (p.Y - p.X)), maxY = points.Max(p => step.Y * (p.Y - p.X));
        SizeF need = new(maxX - minX + 2 * Margin, maxY - minY + 2 * Margin), least = _template.Size, most = _template.MaxSize;
        _size = new SizeF(Math.Clamp(MathF.Ceiling(need.Width / SizeStep) * SizeStep, least.Width, most.Width), Math.Clamp(MathF.Ceiling(need.Height / SizeStep) * SizeStep, least.Height, most.Height));
        _grid = _grid with { Origin = new Vector2((_size.Width - maxX - minX) / 2, (_size.Height - maxY - minY) / 2) };
        return need.Width <= most.Width && need.Height <= most.Height;
    }

    private void PlaceBuildings()
    {
        var t = _template;
        var footprints = _shapes
            .Select(placed => (Origin: new Point((int)MathF.Floor(placed.Origin.X), (int)placed.Origin.Y), Shift: placed.Origin.X - MathF.Floor(placed.Origin.X)))
            .Select((at, i) => (at.Origin, at.Shift, Rects: _shapes[i].Shape.GetRects(at.Origin)))
            .ToArray();

        foreach ((var _, float shift, var rects) in footprints)
        {
            _interiors.UnionWith(rects.SelectMany(GetCells).SelectMany(cell => shift > 0 ? [cell, cell with { X = cell.X + 1 }] : new[] { cell }));
        }

        int spawners = _rng.NextInclusive(t.SpawnerCount);
        for (int i = footprints.Length - 1; i >= 0; i--)
        {
            (var origin, float shift, var rects) = footprints[i];
            var own = rects.SelectMany(GetCells).ToHashSet();
            var faces = GetInnerFaces(own);
            var used = new List<GridEdge>();
            GridEdge? breach = null;
            if (i == footprints.Length - 1)
            {
                var shape = _shapes[i].Shape;
                var edge = new GridEdge(EdgeAxis.V, new Point(origin.X + shape.Width - BreachFromEnd, origin.Y + shape.Depth));
                if (!faces.Contains(edge) || !Enumerable.Range(-BreachClearance, BreachClearance + BreachFromEnd).All(k => IsOpenYard(edge with { At = edge.At with { X = edge.At.X + k } }, t.Pocket)))
                {
                    Fail("The exit building does not have a south-east wall over its pocket.");
                    return;
                }

                breach = edge;
                used.Add(edge);
                _reserved.UnionWith(Enumerable.Range(-FiringReach, FiringReach + PocketHalfWidth + 1).SelectMany(k => Enumerable.Range(1, t.Pocket).Select(step => GetCellOutside(edge with { At = edge.At with { X = edge.At.X + k } }, step))));
                _blastFree.UnionWith(GetSquare(GetCellOutside(edge, 1), BlastFreeReach));
            }

            var spawn = spawners > 0 && breach is null ? PickEdges(faces.Where(edge => edge.Axis == EdgeAxis.V && IsOpenYard(edge, SpawnTriggerReach)), 1, used).Cast<GridEdge?>().FirstOrDefault() : null;
            spawners -= spawn is null ? 0 : 1;
            if (spawn is not null)
                _blastFree.UnionWith(GetSquare(GetCellOutside(spawn.Value, SpawnTriggerReach), BlastFreeReach));

            var candidates = faces.Where(edge => IsOpenYard(edge, 2)).ToArray();
            var doubles = i == 0 ? candidates.Where(edge => edge.Axis == EdgeAxis.V && candidates.Contains(edge with { At = edge.At with { X = edge.At.X - 1 } })).ToArray() : [];
            var doors = PickEdges(doubles, 1, used).Select(edge => new Entrance(edge, true)).ToList();
            used.AddRange(doors.Select(door => door.Edge with { At = door.Edge.At with { X = door.Edge.At.X - 1 } }));
            doors.AddRange(PickEdges(candidates, i == 0 ? 2 - doors.Count : _rng.NextSingle() < t.SecondDoorShare ? 2 : 1, used).Select(edge => new Entrance(edge, false)));
            _reserved.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            _openings.UnionWith(used.Select(edge => GetCellOutside(edge, 1)));
            bool isTall = i < (int)MathF.Ceiling(footprints.Length * t.TallShare) && i < footprints.Length - 1;
            _buildings.Insert(0, CreateBuilding(_shapes[i].Shape, origin, shift, isTall, doors.ToArray(), breach, spawn));
            continue;
            bool IsOpenYard(GridEdge edge, int depth) => Enumerable.Range(1, depth).All(step => _yard.Contains(GetCellOutside(edge, step)) && !_interiors.Contains(GetCellOutside(edge, step)));
        }
    }

    private void LayFence()
    {
        var posts = new List<FencePost>();
        var pieces = _fence.ToHashSet();
        foreach (var piece in _fence)
        {
            var center = GetFenceCenter(piece);
            int gate = _gate.IndexOf(piece);
            if (gate >= 0 || piece == _torn)
            {
                _map.Add(gate >= 0 ? KnownObject.LatticeFence : KnownObject.TornLattice, _grid.ToWorld(center.ToVector2()), 0, gate == 1 ? Angle.South : Angle.North);
                _openings.UnionWith(GetSquare(ToCell(center), OpeningClearance));
            }
            else
            {
                LayFencePiece(piece);
            }

            if (piece.Side != Side.NorthWest && pieces.Contains(piece with { Start = piece.Start + FencePieceSize }))
            {
                var post = piece.Side is Side.NorthEast or Side.SouthWest ? new PointF(center.X, center.Y + 1) : new PointF(center.X + 1, center.Y);
                posts.Add(new FencePost(post, piece.Side switch { Side.SouthWest => Angle.West, Side.NorthEast => Angle.East, _ => Angle.South }));
            }
        }

        _reserved.UnionWith(_openings);
        var openings = _gate
            .Append(_torn)
            .Select(GetFenceCenter)
            .ToArray();

        var lit = posts.Where(post => openings.All(opening => MathF.Max(MathF.Abs(opening.X - post.Point.X), MathF.Abs(opening.Y - post.Point.Y)) > FencePieceSize)).ToArray();
        for (int i = _rng.Next(LampSpacing); i < lit.Length; i += LampSpacing)
        {
            _map.Add(KnownObject.StreetLamp, _grid.ToWorld(lit[i].Point.ToVector2()), 0, lit[i].Direction, false);
        }
    }

    private void LayScenes()
    {
        var t = _template;
        var exit = _buildings[^1];
        var breach = exit.Breach!.Value;
        _placed.Add(new PlacedScene(t.BreachScene, new PointF(breach.At.X + 0.5f + exit.Shift, breach.At.Y + 0.5f)));
        KeepWalkClear(new Point(_torn.Start, _torn.Line - 1), GetCellOutside(breach, 1));
        if (Failure is not null)
        {
            return;
        }

        _fenceRing.UnionWith(_fence.Where(piece => piece.Side is Side.SouthEast or Side.SouthWest)
            .SelectMany(piece => Enumerable.Range(piece.Start, FencePieceSize).Select(along => piece.Side == Side.SouthEast ? new Point(along, piece.Line - 1) : new Point(piece.Line, along))));

        CreateOccupancy(GetMapCells().Where(cell => !_interiors.Contains(cell)), ToCell(_start), _fence.Where(piece => !_gate.Contains(piece) && piece != _torn));
        var pocketAnchor = new PointF(breach.At.X + BreachFromEnd + TightCells - PocketSceneReach + exit.Shift, breach.At.Y + t.Pocket - PocketSceneDepth);
        if (!TryPlacePocket(new Scene(SceneKind.Open, t.PocketScene), pocketAnchor, out var pocket))
        {
            Fail("The parked truck does not fit beside the exit breach.");
            return;
        }

        _placed.Add(new PlacedScene(t.PocketScene, pocket));

        var anchors = GetBuildingAnchors();
        AddFaceAnchors(anchors, FenceFaces(Side.NorthEast), FenceFaces(Side.NorthWest), 0, false);
        anchors[SceneKind.Open].AddRange(_plots.SelectMany(rect => GetCells(Rectangle.Inflate(rect, OpenReach, OpenReach))).Distinct().Where(cell => !_interiors.Contains(cell)).Select(cell => new PointF(cell.X + 0.5f, cell.Y + 0.5f)));
        PlaceScenes(t.Scenes.OrderBy(_ => _rng.Next()).Prepend(t.CashRow), _placed.Count + 1 + _buildings.Count * _rng.NextInclusive(t.ScenesPerBuilding), anchors);
        var open = anchors[SceneKind.Open].Where(anchor => _yard.Contains(ToCell(anchor))).ToArray();
        if (t.KeyScene.Length > 0 && TryPlaceScene(new Scene(SceneKind.Open, t.KeyScene), open.Where(anchor => GetChebyshevDistance(anchor, new PointF(breach.At.X + exit.Shift, breach.At.Y)) >= t.KeyReach).ToArray(), out var key))
            _placed.Add(new PlacedScene(t.KeyScene, key));

        PlacePacks(open, _start);
        LayPlacedScenes();
        return;
        HashSet<FaceSpot> FenceFaces(Side side) => _fence.Where(piece => piece.Side == side).SelectMany(piece => new[] { new FaceSpot(piece.Line, piece.Start), new FaceSpot(piece.Line, piece.Start + 1) }).ToHashSet();
    }

    private bool TryPlacePocket(Scene scene, PointF anchor, out PointF placed)
    {
        foreach (float shift in PocketShifts)
        {
            if (TryPlaceScene(scene, [anchor with { X = anchor.X + shift }], out placed, isSetPiece: true))
            {
                return true;
            }
        }

        placed = default;
        return false;
    }

    private void KeepWalkClear(Point from, Point to)
    {
        var clear = _yard.Where(cell => GetSquare(cell, 1).All(near => _yard.Contains(near) && !_interiors.Contains(near))).ToHashSet();
        var first = clear.MinBy(cell => Math.Abs(cell.X - from.X) + Math.Abs(cell.Y - from.Y));
        var last = clear.MinBy(cell => Math.Abs(cell.X - to.X) + Math.Abs(cell.Y - to.Y));
        var previous = new Dictionary<Point, Point> { [first] = first };
        var queue = new Queue<Point>([first]);
        while (queue.TryDequeue(out var cell) && cell != last)
        {
            foreach (var next in Sides.Select(GetSideNormal).Select(normal => cell + new Size(normal)).Where(next => clear.Contains(next) && previous.TryAdd(next, cell)))
            {
                queue.Enqueue(next);
            }
        }

        if (!previous.ContainsKey(last))
        {
            Fail("The breach pocket cannot be reached from the torn piece.");
            return;
        }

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
                foreach (var run in GetFaces(building.Cells, side).GroupBy(edge => edge.Line).Where(_ => _rng.NextSingle() < t.BandShare))
                {
                    AddBand(run.Select(edge => normal.X + normal.Y < 0 ? new Point(edge.At.X + Math.Min(normal.X, 0), edge.At.Y + Math.Min(normal.Y, 0)) : edge.At), normal, _rng.NextInclusive(t.BuildingBand));
                }
            }
        }

        foreach (var run in _fence.GroupBy(piece => (piece.Side, piece.Line)).Where(_ => _rng.NextSingle() < t.BandShare))
        {
            var normal = GetSideNormal(run.Key.Side);
            AddBand(run.SelectMany(piece => Enumerable.Range(piece.Start, FencePieceSize))
                .Select(along => normal.X != 0 ? new Point(run.Key.Line + Math.Min(-normal.X, 0), along) : new Point(along, run.Key.Line + Math.Min(-normal.Y, 0))), new Point(-normal.X, -normal.Y),
                _rng.NextInclusive(t.FenceBand));
        }

        _grass.ExceptWith(_openings);
        _grass.ExceptWith(_interiors);
        return;

        void AddBand(IEnumerable<Point> cells, Point inward, int depth) => _grass.UnionWith(cells.SelectMany(cell => Enumerable.Range(0, depth).Select(k => new Point(cell.X + inward.X * k, cell.Y + inward.Y * k))));
    }

    private bool IsOnRoad(Vector2 world)
    {
        for (int index = 1; index < _road.Length; index++)
        {
            if (world.MeasureDistanceToSegment(_grid.ToWorld(_road[index - 1].ToVector2()), _grid.ToWorld(_road[index].ToVector2())) < RoadHalfWidth)
            {
                return true;
            }
        }

        return false;
    }
}
