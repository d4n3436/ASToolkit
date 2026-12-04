using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;
using MapWriter = ASToolkit.Generation.Structure.MapWriter;

namespace ASToolkit.Generation.Exterior;

internal abstract partial class ExteriorBuilder
{
    protected const int BlastFreeReach = 7;
    protected const int SpawnTriggerReach = 3;
    protected static readonly Side[] Sides = Enum.GetValues<Side>();
    protected static readonly HashSet<KnownObject> Explosives = [KnownObject.Barrel, KnownObject.Cylinder];
    protected static readonly HashSet<KnownObject> Decor = [KnownObject.EmbeddedShadow, KnownObject.SmallBloodPool, KnownObject.BloodPool, KnownObject.LargeBloodPool,
        KnownObject.VerticalBloodPool, KnownObject.VolumetricLampLight, KnownObject.BlastMark];

    protected readonly Random _rng;
    protected readonly ExteriorTemplate _template;
    protected readonly ObjectTable _objects;
    protected readonly StyleModel _model;
    protected readonly MapWriter _map;
    protected readonly StructureBuilder _structure;
    protected readonly HashSet<Point> _interiors = [];
    protected readonly HashSet<Point> _reserved = [];
    protected readonly HashSet<Point> _blastFree = [];
    protected readonly List<Building> _buildings = [];
    protected readonly List<PlacedScene> _placed = [];
    protected Grid _grid = Grid.Basement;
    protected SizeF _size;
    private const float StoreyHeight = 90;
    private const int PlaceTries = 30;
    private const int LightSpacing = 6;
    private const int SpawnWallPause = 800;
    private const float PackStep = 0.75f;
    private const float PackJitter = 0.1f;
    private const int WindowStep = 2;
    private const float ClumpStepX = 50;
    private const float ClumpStepY = 48;
    private const float ClumpJitter = 8;
    private const float TuftStep = 25;
    private const float TuftReach = 30;
    private const float TuftChance = 0.6f;
    private const float GroundWindowZ = 30;
    private const float UpperWindowZ = 124;
    private static readonly SizeF ScreenSize = new(800, 600);
    private readonly List<Point> _lights = [];

    protected ExteriorBuilder(Random rng, ExteriorTemplate template, ArmyTable armies, ObjectTable objects, StyleModel model)
    {
        _rng = rng;
        _template = template;
        _objects = objects;
        _model = model;
        _size = template.Size;
        _map = new MapWriter(armies);
        _structure = new StructureBuilder(new Level(), rng, _map);
    }

    public abstract (MapResourceBuilder Map, LevelScript Script) Build();

    protected static Point GetSideNormal(Side side) => side switch
    {
        Side.NorthEast => new Point(1, 0),
        Side.SouthEast => new Point(0, 1),
        Side.SouthWest => new Point(-1, 0),
        _ => new Point(0, -1)
    };

    protected static IEnumerable<Point> GetCells(Rectangle rect) => Enumerable.Range(rect.X, rect.Width).SelectMany(u => Enumerable.Range(rect.Y, rect.Height).Select(v => new Point(u, v)));

    protected static IEnumerable<Point> GetSquare(Point center, int reach) => GetCells(new Rectangle(center.X - reach, center.Y - reach, 2 * reach + 1, 2 * reach + 1));

    protected static PointF GetFenceCenter(FencePiece piece) =>
        piece.Side is Side.NorthEast or Side.SouthWest ? new PointF(piece.Line - 0.25f, piece.Start + 1.25f) : new PointF(piece.Start + 0.75f, piece.Line + 0.25f);

    protected static Point ToCell(PointF point) => new((int)MathF.Floor(point.X), (int)MathF.Floor(point.Y));

    protected static int GetChebyshevDistance(PointF a, PointF b) => (int)MathF.Max(MathF.Abs(a.X - b.X), MathF.Abs(a.Y - b.Y));

    protected static GridEdge[] GetFaces(HashSet<Point> cells, Side side)
    {
        var normal = GetSideNormal(side);
        return cells
            .Where(c => !cells.Contains(c + new Size(normal)))
            .Select(c => normal.X != 0 ? new GridEdge(EdgeAxis.U, c with { X = c.X + Math.Max(normal.X, 0) }) : new GridEdge(EdgeAxis.V, c with { Y = c.Y + Math.Max(normal.Y, 0) }))
            .ToArray();
    }

    protected static IEnumerable<GridEdge[]> GetFaceRuns(HashSet<Point> cells, Side side) => GetFaces(cells, side)
        .GroupBy(edge => edge.Line)
        .Select(run => run.OrderBy(edge => edge.Along).ToArray());

    protected static Dictionary<Point, Point> FloodFill(Point first, HashSet<Point> passable)
    {
        var previous = new Dictionary<Point, Point> { [first] = first };
        var queue = new Queue<Point>([first]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var next in Sides.Select(GetSideNormal).Select(normal => cell + new Size(normal)).Where(next => passable.Contains(next) && previous.TryAdd(next, cell)))
            {
                queue.Enqueue(next);
            }
        }

        return previous;
    }

    protected static Point GetCellOutside(GridEdge edge, int step) => edge.Axis == EdgeAxis.U ? edge.At with { X = edge.At.X - step } : edge.At with { Y = edge.At.Y + step - 1 };

    protected static GridEdge[] GetInnerFaces(HashSet<Point> cells)
    {
        var faces = GetFaces(cells, Side.SouthWest).Concat(GetFaces(cells, Side.SouthEast)).ToHashSet();
        return faces
            .Where(edge => edge.Axis == EdgeAxis.U
                ? faces.Contains(edge with { At = edge.At with { Y = edge.At.Y - 1 } }) && faces.Contains(edge with { At = edge.At with { Y = edge.At.Y + 1 } })
                : faces.Contains(edge with { At = edge.At with { X = edge.At.X - 1 } }) && faces.Contains(edge with { At = edge.At with { X = edge.At.X + 1 } }))
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.At.X)
            .ThenBy(edge => edge.At.Y)
            .ToArray();
    }

    protected static void AddFaceAnchors(Dictionary<SceneKind, List<PointF>> anchors, HashSet<FaceSpot> southWest, HashSet<FaceSpot> southEast, float shift, bool hasWraps)
    {
        anchors[SceneKind.SouthWest].AddRange(southWest.Select(face => new PointF(face.Line + shift, face.At + 0.5f)));
        anchors[SceneKind.SouthEast].AddRange(southEast.Select(face => new PointF(face.At + 0.5f + shift, face.Line)));
        anchors[SceneKind.Corner].AddRange(southWest.Where(face => southEast.Contains(new FaceSpot(face.At, face.Line - 1))).Select(face => new PointF(face.Line + shift, face.At)));
        anchors[SceneKind.Wrap].AddRange(southWest
            .Where(face => hasWraps && southEast.Contains(new FaceSpot(face.At + 1, face.Line)) && !southWest.Contains(face with { At = face.At + 1 }) && !southEast.Contains(new FaceSpot(face.At + 1, face.Line - 1)))
            .Select(face => new PointF(face.Line + shift, face.At + 1)));
    }

    protected void LayFencePiece(FencePiece piece)
    {
        var center = GetFenceCenter(piece);
        _map.Add(KnownObject.LatticeWall, _grid.ToWorld(center.ToVector2()), 0, piece.Side switch { Side.SouthWest => Angle.North, Side.NorthEast => Angle.South, Side.NorthWest => Angle.West, _ => Angle.East },
            false);
    }

    protected List<GridEdge> PickEdges(IEnumerable<GridEdge> candidates, int count, List<GridEdge> used)
    {
        var picked = new List<GridEdge>();
        var options = candidates.ToList();
        while (picked.Count < count)
        {
            options.RemoveAll(option => !IsFreeOfUsedEdges(option));
            if (options.Count == 0)
                break;

            var edge = options[_rng.Next(options.Count)];
            picked.Add(edge);
            used.Add(edge);
        }

        return picked;
        
        bool IsFreeOfUsedEdges(GridEdge edge) => used.All(other => !other.IsNear(edge, 2));
    }

    protected Shape DrawShape()
    {
        int longSide = _rng.NextInclusive(_template.LongSide), shortSide = Math.Min(longSide, _rng.NextInclusive(_template.ShortSide));
        bool alongU = _rng.Next(2) == 0;
        return DrawNotchedShape(alongU ? longSide : shortSide, alongU ? shortSide : longSide);
    }

    protected Shape DrawNotchedShape(int width, int depth) => DrawNotchedShape(width, depth, _template.NotchCorners);

    protected Shape DrawNotchedShape(int width, int depth, Corner[] corners)
    {
        var t = _template;
        var notches = corners
            .OrderBy(_ => _rng.Next())
            .Take(_rng.NextWeighted(t.NotchCountShares))
            .Select(corner => new Notch(corner, _rng.NextInclusive(t.NotchSide), _rng.NextInclusive(t.NotchSide)))
            .ToArray();

        return ClampNotches(new Shape(width, depth, notches));
    }

    protected Shape ClampNotches(Shape shape)
    {
        var kept = new List<Notch>();
        foreach (var notch in shape.Notches)
        {
            int width = Math.Min(notch.Width, shape.Width - 3 - kept.Where(other => IsLow(other) == IsLow(notch)).Sum(other => other.Width));
            int depth = Math.Min(notch.Depth, shape.Depth - 3 - kept.Where(other => IsHigh(other) == IsHigh(notch)).Sum(other => other.Depth));
            if (width >= _template.NotchSide.Min && depth >= _template.NotchSide.Min)
                kept.Add(notch with { Width = width, Depth = depth });
        }

        return shape with { Notches = kept.ToArray() };

        static bool IsHigh(Notch n) => n.Corner is Corner.East or Corner.North;

        static bool IsLow(Notch n) => n.Corner is Corner.West or Corner.North;
    }

    protected Building CreateBuilding(Shape shape, Point origin, float shift, bool isTall, Entrance[] doors, GridEdge? breach, GridEdge? spawn)
    {
        var rects = shape.GetRects(origin);
        return new Building(rects, rects.SelectMany(GetCells).ToHashSet(), shift, _template.Finishes[_rng.NextWeighted(_template.FinishShares)], isTall ? _template.BigStoreys : 1,
            isTall ? _template.BigRoofZ : _template.SmallRoofZ, doors, breach, spawn);
    }

    protected IEnumerable<KnownObject> DrawSpawnerMonsters() =>
        Enumerable.Range(0, _rng.NextInclusive(_template.SpawnerMonsters)).Select(_ => _template.SpawnerMix[_rng.NextWeighted(_template.SpawnerShares)]).ToArray();

    protected Dictionary<SceneKind, List<PointF>> GetBuildingAnchors()
    {
        var anchors = Enum.GetValues<SceneKind>().ToDictionary(kind => kind, _ => new List<PointF>());
        foreach (var building in _buildings)
        {
            AddFaceAnchors(anchors, GetFaces(building.Cells, Side.SouthWest).Select(edge => new FaceSpot(edge.At.X, edge.At.Y)).ToHashSet(), GetFaces(building.Cells, Side.SouthEast).Select(edge => new FaceSpot(edge.At.Y, edge.At.X)).ToHashSet(),
                building.Shift, true);
            anchors[SceneKind.NorthWest].AddRange(GetFaces(building.Cells, Side.NorthWest).Select(edge => new PointF(edge.At.X + 0.5f + building.Shift, edge.At.Y)));
        }

        return anchors;
    }

    protected abstract bool CanPieceStand(Point cell, KnownObject id, bool isRemains);

    protected bool IsInsideMap(Point cell)
    {
        var point = _grid.GetCenter(cell);
        return point.X >= _grid.Step.X && point.X <= _size.Width - _grid.Step.X && point.Y >= _grid.Step.Y && point.Y <= _size.Height - _grid.Step.Y;
    }

    protected IEnumerable<Point> GetMapCells()
    {
        var corners = new[] { new Vector2(0, 0), new Vector2(_size.Width, 0), new Vector2(0, _size.Height), new Vector2(_size.Width, _size.Height) }.Select(_grid.ToGrid).ToArray();
        int minU = (int)MathF.Floor(corners.Min(corner => corner.X)), maxU = (int)MathF.Ceiling(corners.Max(corner => corner.X));
        int minV = (int)MathF.Floor(corners.Min(corner => corner.Y)), maxV = (int)MathF.Ceiling(corners.Max(corner => corner.Y));
        return Enumerable.Range(minU, maxU - minU + 1)
            .SelectMany(u => Enumerable.Range(minV, maxV - minV + 1).Select(v => new Point(u, v)))
            .Where(IsInsideMap);
    }

    protected abstract bool IsGrass(Vector2 position);

    protected void LayTiles(KnownObject tile, float step, float rowStep, float z, bool isGrassOnly = false)
    {
        for (int row = 0; row * rowStep < _size.Height + rowStep; row++)
        {
            for (float x = row % 2 * step / 2; x < _size.Width + step; x += step)
            {
                if (!isGrassOnly || IsGrass(new Vector2(x, row * rowStep)) && IsGrass(new Vector2(x - step / 2, row * rowStep)) && IsGrass(new Vector2(x + step / 2, row * rowStep)))
                    _map.Add(tile, new Vector2(x, row * rowStep), z, _rng.NextAngle(), false);
            }
        }
    }

    protected void LayGrassClumps()
    {
        for (int row = 0; row * ClumpStepY < _size.Height; row++)
        {
            for (float x = row % 2 * ClumpStepX / 2; x < _size.Width; x += ClumpStepX)
            {
                float px = x + DrawJitter(), py = row * ClumpStepY + DrawJitter();
                if (IsGrass(new Vector2(px, py)))
                    _map.Add(KnownObject.VolumetricGrass, new Vector2(px, py), 0, _rng.NextAngle(), false);
            }
        }

        for (float y = 0; y < _size.Height; y += TuftStep)
        {
            for (float x = 0; x < _size.Width; x += TuftStep)
            {
                bool edge = !IsGrass(new Vector2(x + TuftReach, y)) || !IsGrass(new Vector2(x - TuftReach, y)) || !IsGrass(new Vector2(x, y + TuftReach)) || !IsGrass(new Vector2(x, y - TuftReach));
                if (IsGrass(new Vector2(x, y)) && edge && _rng.NextSingle() < TuftChance)
                    _map.Add(KnownObject.FlatGrass, new Vector2(x + DrawJitter(), y + DrawJitter()), 1, _rng.NextAngle(), false);
            }
        }

        return;

        float DrawJitter() => (_rng.NextSingle() * 2 - 1) * ClumpJitter;
    }

    protected (MapResourceBuilder Map, LevelScript Script) FinishLevel(PointF start, KnownObject legs, LevelScript script)
    {
        var world = _grid.ToWorld(start.ToVector2());
        _map.Add(legs, world, 0, _template.StartDirection);
        var map = _map.ToMap(Vector2.Clamp(world - (ScreenSize / 2).ToVector2(), Vector2.Zero, (_size - ScreenSize).ToVector2()),
            _template.Ambient);

        map.Size = _size;
        return (map, script);
    }
}
