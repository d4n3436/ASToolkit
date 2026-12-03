using System.Numerics;
using ASToolkit.Analysis.Navigation;

namespace ASToolkit.Bot;

internal readonly struct NearCellFilter : ICellFilter
{
    private readonly WalkGrid _grid;
    private readonly PathSearch _search;
    private readonly NearCellMode _mode;
    private readonly Vector2 _point;
    private readonly Vector2 _hero;
    private readonly Vector2 _skipped;

    public NearCellFilter(WalkGrid grid, PathSearch search, NearCellMode mode, Vector2 point, Vector2 hero, Vector2 skipped)
    {
        _grid = grid;
        _search = search;
        _mode = mode;
        _point = point;
        _hero = hero;
        _skipped = skipped;
    }

    public bool IsAccepted(int cell)
    {
        var center = _grid.GetCenter(cell);
        bool isWanted = _mode switch
        {
            NearCellMode.Reached => _search.GetSteps(cell) >= 0,
            NearCellMode.OutsidePocket => _search.GetSteps(cell) < 0 && !(center - _hero).IsWithin(_skipped),
            _ => true
        };

        return isWanted && _grid.HasClearLine(center, _point, _grid.ClosedGates & (ClosedGates.Doors | ClosedGates.Fences), WalkGrid.CellSize);
    }
}
