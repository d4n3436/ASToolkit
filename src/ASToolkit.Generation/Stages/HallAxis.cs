using System.Drawing;
using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Stages;

internal sealed class HallAxis
{
    private readonly Grid _grid;
    private readonly IReadOnlyList<Point> _cells;
    private readonly bool _isAlongX;
    private readonly float _middleX;
    private readonly float _middleY;
    private readonly float _half;
    private readonly int _entrySign;

    public HallAxis(Grid grid, IReadOnlyList<Point> cells, IReadOnlyDictionary<Point, int> distance)
    {
        _grid = grid;
        _cells = cells;
        int minX = cells.Min(cell => cell.X), maxX = cells.Max(cell => cell.X) + 1;
        int minY = cells.Min(cell => cell.Y), maxY = cells.Max(cell => cell.Y) + 1;
        _isAlongX = maxX - minX >= maxY - minY;
        _middleX = (minX + maxX) / 2f;
        _middleY = (minY + maxY) / 2f;
        _half = Math.Max(1, (_isAlongX ? maxX - minX : maxY - minY) / 2f);
        var entry = cells
            .Where(distance.ContainsKey)
            .DefaultIfEmpty(cells[0])
            .MinBy(cell => distance.GetValueOrDefault(cell));

        _entrySign = GetPosition(entry) >= 0 ? 1 : -1;
    }

    public float GetEntryShare(Point cell) => _entrySign * GetPosition(cell);

    public Vector2 GetFarPoint(float share)
    {
        float along = -_entrySign * share * _half;
        (float x, float y) = _isAlongX ? (_middleX + along, _middleY) : (_middleX, _middleY + along);
        return _grid.GetCenter(_cells.MinBy(cell => MathF.Abs(cell.X + 0.5f - x) + MathF.Abs(cell.Y + 0.5f - y)));
    }

    private float GetPosition(Point cell) => ((_isAlongX ? cell.X : cell.Y) + 0.5f - (_isAlongX ? _middleX : _middleY)) / _half;
}
