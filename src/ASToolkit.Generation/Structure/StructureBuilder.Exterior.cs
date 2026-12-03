using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    public StructureBuilder(Level level, Random rng, MapWriter map)
    {
        _level = level;
        _rng = rng;
        _map = map;
    }

    public void Adopt(Grid grid, IEnumerable<Point> floor, IReadOnlyDictionary<GridEdge, EdgeKind> edges)
    {
        _grid = grid;
        _floor.UnionWith(floor);
        foreach (var pair in edges)
        {
            _edges[pair.Key] = pair.Value;
        }
    }

    public void LayExterior(Grid grid, IReadOnlyDictionary<GridEdge, EdgeKind> edges, IReadOnlyDictionary<GridEdge, bool> fakeDoors, IEnumerable<Point> cells, IEnumerable<Point> jambs, Finish finish, float z)
    {
        _grid = grid;
        _finish = finish;
        _z = z;
        _edges.Clear();
        _fakeDoors.Clear();
        _closets.Clear();
        _closets.UnionWith(cells);
        foreach (var pair in fakeDoors)
        {
            _fakeDoors[pair.Key] = pair.Value;
        }

        foreach (var pair in edges)
        {
            _edges[pair.Key] = pair.Value;
        }

        _visible = _edges.Keys.Order(Comparer<GridEdge>.Create(CompareEdges)).ToArray();
        _shown = _edges.ToDictionary();
        LayWalls([]);
        foreach (var jamb in jambs)
        {
            _map.Add(finish.Beam, _grid.ToWorld(jamb.ToVector2() + new Vector2(0.25f)), z, BeamDirs[_rng.Next(BeamDirs.Length)]);
        }

        _edges.Clear();
        _closets.Clear();
        _fakeDoors.Clear();
    }
}
