using System.Numerics;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents a breadth-first search over a <see cref="WalkGrid"/>.
/// </summary>
public sealed class PathSearch
{
    private const float SimplifyReach = 600;

    private readonly WalkGrid _grid;
    private readonly int[] _steps;
    private readonly int[] _parent;
    private readonly int[] _origin;
    private readonly int[] _order;
    private readonly int[] _next = new int[WalkGrid.NeighborCount];
    private int _reachedCount;
    private int _visibleCount;
    private int _source = -1;
    private int _sourceCount;
    private int _searchedSteps;
    private int _limit;
    private int _version = -1;
    private ClosedGates _closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PathSearch"/> class.
    /// </summary>
    /// <param name="grid">The grid to search.</param>
    public PathSearch(WalkGrid grid)
    {
        _grid = grid;
        _steps = new int[grid.Count];
        _parent = new int[grid.Count];
        _origin = new int[grid.Count];
        _order = new int[grid.Count];
        Array.Fill(_steps, -1);
    }

    /// <summary>
    /// Gets the cells reached by the last search, nearest first.
    /// </summary>
    public ReadOnlySpan<int> Reached => _order.AsSpan(0, _visibleCount);

    /// <summary>
    /// Searches from one cell.
    /// </summary>
    /// <param name="source">The index of the cell to start from, or -1 for a search that reaches nothing.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <param name="maxSteps">The most steps to go from the source.</param>
    /// <returns>The number of cells reached.</returns>
    public int SearchFrom(int source, ClosedGates closed, int maxSteps = int.MaxValue)
    {
        if (source >= 0 && source == _source && _sourceCount == 1 && closed == _closed && _version == _grid.Version && maxSteps <= _searchedSteps)
        {
            _limit = maxSteps;
            _visibleCount = CountWithin(maxSteps);

            return _visibleCount;
        }

        return SearchFrom([source], closed, maxSteps);
    }

    /// <summary>
    /// Searches from several cells at once and records which source each reached cell came from.
    /// </summary>
    /// <param name="sources">The indexes of the cells to start from.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <param name="maxSteps">The most steps to go from a source.</param>
    /// <returns>The number of cells reached.</returns>
    public int SearchFrom(ReadOnlySpan<int> sources, ClosedGates closed, int maxSteps = int.MaxValue)
    {
        for (int index = 0; index < _reachedCount; index++)
        {
            _steps[_order[index]] = -1;
        }

        _reachedCount = 0;
        _source = sources.Length == 1 ? sources[0] : -1;
        _sourceCount = sources.Length;
        _closed = closed;
        _searchedSteps = maxSteps;
        _limit = maxSteps;
        _version = _grid.Version;

        for (int index = 0; index < sources.Length; index++)
        {
            int source = sources[index];

            if (source < 0 || _steps[source] >= 0)
                continue;

            _steps[source] = 0;
            _parent[source] = -1;
            _origin[source] = index;
            _order[_reachedCount++] = source;
        }

        for (int head = 0; head < _reachedCount; head++)
        {
            int cell = _order[head];
            int steps = _steps[cell] + 1;

            if (steps > maxSteps)
                break;

            _grid.ExpandCell(cell, closed, _steps, _next);

            foreach (int next in _next)
            {
                if (next < 0 || _steps[next] >= 0)
                    continue;

                _steps[next] = steps;
                _parent[next] = cell;
                _origin[next] = _origin[cell];
                _order[_reachedCount++] = next;
            }
        }

        _visibleCount = _reachedCount;

        return _reachedCount;
    }

    /// <summary>
    /// Returns the number of steps the last search needed to reach a cell.
    /// </summary>
    /// <param name="cell">The index of the cell.</param>
    /// <returns>The number of steps, or -1 if the search didn't reach the cell.</returns>
    public int GetSteps(int cell) => cell >= 0 && _steps[cell] >= 0 && _steps[cell] <= _limit ? _steps[cell] : -1;

    /// <summary>
    /// Returns the index in the list of sources of the source from which the last search reached a cell.
    /// </summary>
    /// <param name="cell">The index of a cell reached by the search.</param>
    /// <returns>The position of the source.</returns>
    public int GetOrigin(int cell) => _origin[cell];

    /// <summary>
    /// Finds the reached cell nearest to a point.
    /// </summary>
    /// <param name="point">The point in map coordinates.</param>
    /// <param name="radius">The farthest distance in pixels from the point.</param>
    /// <returns>The index of the cell, or -1 if the search didn't reach a cell within the radius.</returns>
    public int FindReachedNear(Vector2 point, float radius)
    {
        int first = _grid.GetCell(point);

        if (first >= 0 && GetSteps(first) >= 0)
            return first;

        var best = new BestCell(MathF.BitDecrement(-radius * radius));

        foreach (int cell in Reached)
        {
            best.Offer(cell, -Vector2.DistanceSquared(_grid.GetCenter(cell), point));
        }

        return best.Cell;
    }

    /// <summary>
    /// Attempts to get the cells from the source of the last search to a reached cell.
    /// </summary>
    /// <param name="goal">The index of the cell to end at.</param>
    /// <param name="path">Receives the cell centers in walking order.</param>
    /// <returns><see langword="true"/> if the search reached the goal; otherwise, <see langword="false"/>.</returns>
    public bool TryGetPath(int goal, List<Vector2> path)
    {
        path.Clear();

        if (GetSteps(goal) < 0)
            return false;

        for (int cell = goal; cell >= 0; cell = _parent[cell])
        {
            path.Add(_grid.GetCenter(cell));
        }

        path.Reverse();

        return true;
    }

    /// <summary>
    /// Removes the points of a path a walker can skip because a straight line to a later point is clear.
    /// </summary>
    /// <param name="path">The path to shorten.</param>
    /// <param name="closed">The gates that count as walls.</param>
    public void SimplifyPath(List<Vector2> path, ClosedGates closed)
    {
        if (path.Count < 3)
            return;

        int write = 1;
        var anchor = path[0];

        for (int read = 1; read < path.Count; read++)
        {
            bool canSkip = read < path.Count - 1 && Vector2.DistanceSquared(anchor, path[read + 1]) <= SimplifyReach * SimplifyReach && _grid.HasClearLine(anchor, path[read + 1], closed);

            if (canSkip)
                continue;

            anchor = path[read];
            path[write++] = anchor;
        }

        path.RemoveRange(write, path.Count - write);
    }

    private int CountWithin(int maxSteps)
    {
        int count = 0;

        while (count < _reachedCount && _steps[_order[count]] <= maxSteps)
        {
            count++;
        }

        return count;
    }
}
