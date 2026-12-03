using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    private static readonly Size[] Around = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(-1, -1), new(1, -1), new(-1, 1)];

    private static Dictionary<Point, int> GetCellsWithin(IEnumerable<Point> cells, int reach)
    {
        var steps = cells.ToDictionary(cell => cell, _ => 0);
        var frontier = steps.Keys.ToArray();
        for (int step = 1; step <= reach; step++)
        {
            var next = new List<Point>();
            foreach (var cell in frontier)
            {
                foreach (var offset in Around)
                {
                    var neighbor = cell + offset;
                    if (steps.TryAdd(neighbor, step))
                    {
                        next.Add(neighbor);
                    }
                }
            }

            frontier = next.ToArray();
        }

        return steps;
    }

    private void AddTiles(KnownObject id, float z, IEnumerable<Vector2> spots)
    {
        foreach (var spot in spots)
        {
            _map.Add(id, spot, z, _rng.NextAngle(), isUnique: false);
        }
    }

    private void BuildRoof()
    {
        int z = _grid.IsBasement ? BasementRoofZ : ConcreteRoofZ;
        var centers = _cells.Keys.Select(_grid.GetCenter).ToArray();
        var area = RectangleF.FromLTRB(centers.Min(center => center.X) - RoofMargin, centers.Min(center => center.Y) - RoofMargin,
            centers.Max(center => center.X) + RoofMargin, centers.Max(center => center.Y) + RoofMargin + z);

        var corners = new[] { new Vector2(area.Left, area.Top), new Vector2(area.Right, area.Top), new Vector2(area.Left, area.Bottom), new Vector2(area.Right, area.Bottom) }
            .Select(_grid.GetCell)
            .ToArray();

        int minX = corners.Min(corner => corner.X);
        int minY = corners.Min(corner => corner.Y);
        var hidden = new List<Point>();
        for (int x = minX; x <= corners.Max(corner => corner.X); x++)
        {
            for (int y = minY; y <= corners.Max(corner => corner.Y); y++)
            {
                var cell = new Point(x, y);
                var center = _grid.GetCenter(cell);
                if (!_floor.Contains(cell) && area.Contains(center.X, center.Y))
                {
                    hidden.Add(cell);
                }
            }
        }

        if (_grid.IsBasement)
        {
            AddTiles(KnownObject.Earth, z, hidden.Select(cell => _grid.GetCenter(cell) + BasementRoofShift));
            return;
        }

        var steps = GetCellsWithin(_floor, ConcreteEdgingSteps);
        var edging = hidden.Where(steps.ContainsKey).SelectMany(cell => ConcreteCellFill.Select(offset => _grid.GetCenter(cell) + offset));
        var step = Grid.Basement.Step;
        int left = (int)MathF.Floor(area.Left / step.X);
        int right = (int)MathF.Ceiling(area.Right / step.X);
        int top = (int)MathF.Floor(area.Top / step.Y);
        int bottom = (int)MathF.Ceiling(area.Bottom / step.Y);
        var far = new List<Vector2>();
        for (int column = left; column <= right; column++)
        {
            for (int row = top; row <= bottom; row++)
            {
                var spot = new Vector2(step.X * column, step.Y * row);
                if (((column + row) & 1) == 1 && (!steps.TryGetValue(_grid.GetCell(spot), out int ring) || ring == ConcreteEdgingSteps))
                {
                    far.Add(spot);
                }
            }
        }

        AddTiles(KnownObject.Earth, z, edging.Concat(far));
    }
}
