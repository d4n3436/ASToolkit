using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Engine;

namespace ASToolkit.Bot;

internal readonly struct ClearMoveCellFilter : ICellFilter
{
    private readonly Map _map;
    private readonly WalkGrid _grid;
    private readonly Vector3 _point;

    public ClearMoveCellFilter(Map map, WalkGrid grid, Vector3 point)
    {
        _map = map;
        _grid = grid;
        _point = point;
    }

    public bool IsAccepted(int cell) => _map.CanMove(_grid.Walker, _point, _grid.GetCenter(cell), anticipateDoors: true);
}
