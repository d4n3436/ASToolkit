using System.Drawing;
using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed class FurnitureRoom
{
    public static readonly NeighborStep[] Neighbors = [new(new Size(1, 0), WallSides.UpperBack), new(new Size(0, -1), WallSides.UpperSlash), new(new Size(-1, 0), WallSides.LowerBack), new(new Size(0, 1), WallSides.LowerSlash)];

    public static readonly WallSides[] Sides = [WallSides.UpperBack, WallSides.UpperSlash, WallSides.LowerBack, WallSides.LowerSlash];

    private readonly Grid _grid;
    private readonly WallGrid _wallGrid;

    public FurnitureRoom(Grid grid, WallGrid wallGrid, IReadOnlySet<Point> floor, IEnumerable<Point> cells, IReadOnlySet<Point> reserved)
    {
        _grid = grid;
        _wallGrid = wallGrid;
        Cells = cells.ToHashSet();
        Faces = Cells.ToDictionary(cell => cell, GetFaces);
        Kept = Cells.Where(reserved.Contains).ToHashSet();
        foreach (var cell in Cells)
        {
            for (int index = 0; index < Neighbors.Length; index++)
            {
                var (next, edge) = GetNeighbor(cell, index);
                if (Cells.Contains(next) || !floor.Contains(next) || _wallGrid.IsClosed(edge))
                {
                    continue;
                }

                Kept.Add(cell);
                Openings.Add(cell);
                for (int other = 0; other < Neighbors.Length; other++)
                {
                    var (inside, _) = GetNeighbor(cell, other);
                    Openings.Add(inside);
                }
            }
        }

        var queue = new Queue<Point>(Cells.Where(cell => Faces[cell] != 0));
        foreach (var cell in queue)
        {
            WallSteps[cell] = 0;
        }

        while (queue.TryDequeue(out var cell))
        {
            for (int index = 0; index < Neighbors.Length; index++)
            {
                var (next, _) = GetNeighbor(cell, index);
                if (Cells.Contains(next) && WallSteps.TryAdd(next, WallSteps[cell] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        Bounds = GetBounds(Cells);
        int minU = Bounds.Left - 1, maxU = Bounds.Right, minV = Bounds.Top - 1, maxV = Bounds.Bottom;
        var outside = new HashSet<Point> { new(minU, minV) };
        var open = new Queue<Point>(outside);
        while (open.TryDequeue(out var cell))
        {
            for (int index = 0; index < Neighbors.Length; index++)
            {
                var (next, _) = GetNeighbor(cell, index);
                if (next.X >= minU && next.X <= maxU && next.Y >= minV && next.Y <= maxV && !Cells.Contains(next) && outside.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        Pillars = Enumerable.Range(minU, maxU - minU + 1)
            .SelectMany(u => Enumerable.Range(minV, maxV - minV + 1).Select(v => new Point(u, v)))
            .Where(cell => !Cells.Contains(cell) && !outside.Contains(cell))
            .ToHashSet();

        Interior = Cells.Where(cell => Faces[cell] == 0 && Neighbors.All(neighbor => Cells.Contains(cell + neighbor.Step))).ToArray();
        foreach (var face in Sides)
        {
            var run = new List<Point>();
            foreach (var cell in Cells.Where(cell => (Faces[cell] & face) != 0).OrderBy(cell => GetCoordinateAcrossFace(cell, face)).ThenBy(cell => GetCoordinateAlongFace(cell, face)))
            {
                if (run.Count > 0 && (GetCoordinateAlongFace(cell, face) != GetCoordinateAlongFace(run[^1], face) + 1 || GetCoordinateAcrossFace(cell, face) != GetCoordinateAcrossFace(run[^1], face)))
                {
                    Walls.Add(new WallLine(face, run.ToArray()));
                    run.Clear();
                }

                run.Add(cell);
            }

            if (run.Count > 0)
            {
                Walls.Add(new WallLine(face, run.ToArray()));
            }
        }
    }

    public HashSet<Point> Cells { get; }

    public Rectangle Bounds { get; }

    public int HalfCells => Cells.Count * 4;

    public int WallHalfCells => Faces.Values.Sum(faces => Enumerable.Range(0, 4).Count(half =>
        (faces & WallSides.LowerBack) != 0 && half % 2 == 0 || (faces & WallSides.UpperBack) != 0 && half % 2 == 1 || (faces & WallSides.UpperSlash) != 0 && half / 2 == 0 || (faces & WallSides.LowerSlash) != 0 && half / 2 == 1));

    public Dictionary<Point, WallSides> Faces { get; }

    public Dictionary<Point, int> WallSteps { get; } = [];

    public Point[] Interior { get; }

    public HashSet<Point> Openings { get; } = [];

    public HashSet<Point> Kept { get; }

    public HashSet<Point> Pillars { get; }

    public List<WallLine> Walls { get; } = [];

    public static Point GetNormal(WallSides face) => face switch
    {
        WallSides.UpperBack => new Point(1, 0),
        WallSides.UpperSlash => new Point(0, -1),
        WallSides.LowerBack => new Point(-1, 0),
        _ => new Point(0, 1)
    };

    public static Point GetBeyond(Point cell, WallSides face) => cell + new Size(GetNormal(face));

    public static int GetCoordinateAlongFace(Point cell, WallSides face) => face is WallSides.UpperBack or WallSides.LowerBack ? cell.Y : cell.X;

    public static int GetCoordinateAcrossFace(Point cell, WallSides face) => face is WallSides.UpperBack or WallSides.LowerBack ? cell.X : cell.Y;

    public static PointF FromWall(Point wall, WallSides face, float distance, float along) => face switch
    {
        WallSides.UpperBack => new PointF(wall.X + 1 - distance, along),
        WallSides.UpperSlash => new PointF(along, wall.Y + distance),
        WallSides.LowerBack => new PointF(wall.X + distance, along),
        _ => new PointF(along, wall.Y + 1 - distance)
    };

    public static (Point Cell, GridEdge Edge) GetNeighbor(Point cell, int index)
    {
        var next = cell + Neighbors[index].Step;
        return (next, GridEdge.Between(cell, next));
    }

    public WallLine[] GetWalls(bool far) => Walls.Where(wall => (wall.Face & WallSides.Far) != 0 == far).ToArray();

    public Point GetCell(PointF point) => _grid.GetCell(ToWorld(point));

    public PointF ToLattice(Vector2 world) => new(_grid.ToGrid(world));

    public Vector2 ToWorld(PointF point) => _grid.ToWorld(point.ToVector2());

    private static Rectangle GetBounds(HashSet<Point> cells) =>
        Rectangle.FromLTRB(cells.Min(cell => cell.X), cells.Min(cell => cell.Y), cells.Max(cell => cell.X) + 1, cells.Max(cell => cell.Y) + 1);

    private WallSides GetFaces(Point cell)
    {
        var faces = WallSides.None;
        foreach (var (step, face) in Neighbors)
        {
            faces |= _wallGrid.IsClosed(GridEdge.Between(cell, cell + step)) ? face : WallSides.None;
        }

        return faces;
    }
}
