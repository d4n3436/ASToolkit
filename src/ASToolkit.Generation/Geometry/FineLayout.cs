using ASToolkit.Generation.Layout;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Geometry;

/// <summary>
/// Represents a layout on the wall set's cell lattice.
/// </summary>
public sealed class FineLayout
{
    private Dictionary<int, Cell[]> _regions = [];
    private bool _regionsBuilt;

    /// <summary>
    /// Gets the region of every floor cell.
    /// </summary>
    public required IReadOnlyDictionary<Cell, int> Cells { get; init; }

    /// <summary>
    /// Gets the wall edges by kind.
    /// </summary>
    public required IReadOnlyDictionary<EdgeKey, EdgeKind> Edges { get; init; }

    /// <summary>
    /// Gets the edges of each link, by link index.
    /// </summary>
    public required IReadOnlyList<EdgeKey[]> LinkEdges { get; init; }

    /// <summary>
    /// Gets the walls that carry a fake door, each with a value that indicates whether the door is double.
    /// </summary>
    public Dictionary<EdgeKey, bool> FakeDoors { get; } = [];

    /// <summary>
    /// Gets or sets the lattice that places the cells on the map.
    /// </summary>
    public required Lattice Lattice { get; set; }

    /// <summary>
    /// Returns the cell on the given region's side of a link's middle doorway edge.
    /// </summary>
    /// <param name="link">The index of the link in the plan.</param>
    /// <param name="region">The region the link enters.</param>
    /// <returns>The cell next to the doorway.</returns>
    public Cell GetDoorwayCell(int link, int region)
    {
        var edges = LinkEdges[link];
        var (a, b) = edges[edges.Length / 2].Cells;
        return Cells.GetValueOrDefault(a, -1) == region ? a : b;
    }

    /// <summary>
    /// Returns the map spans of the doorways of a plan's doors, arches and fences, one for each lattice edge.
    /// </summary>
    /// <param name="plan">The plan the layout was laid out from.</param>
    /// <returns>The spans.</returns>
    public MapSegment[] GetDoorwaySpans(LayoutPlan plan) => plan.Links
        .Select((link, index) => (link.Kind, Edges: LinkEdges[index]))
        .Where(link => link.Kind is LinkKind.Door or LinkKind.Arch or LinkKind.Fence)
        .SelectMany(link => link.Edges)
        .Select(edge => edge.Axis == 'v'
            ? new MapSegment(Lattice.ToWorld(edge.A, edge.B), Lattice.ToWorld(edge.A + 1, edge.B))
            : new MapSegment(Lattice.ToWorld(edge.A, edge.B), Lattice.ToWorld(edge.A, edge.B + 1)))
        .ToArray();

    /// <summary>
    /// Returns the cells of a region.
    /// </summary>
    /// <param name="region">The index of the region.</param>
    /// <returns>The cells of the region.</returns>
    public IReadOnlyList<Cell> GetRegionCells(int region)
    {
        if (!_regionsBuilt)
        {
            _regions = Cells
                .GroupBy(p => p.Value)
                .ToDictionary(g => g.Key, g => g.Select(p => p.Key).OrderBy(c => c.U).ThenBy(c => c.V).ToArray());
            _regionsBuilt = true;
        }

        return _regions.TryGetValue(region, out var cells) ? cells : [];
    }

    /// <summary>
    /// Determines whether any edge of a cell carries a wall or door.
    /// </summary>
    /// <param name="c">The cell.</param>
    /// <returns><see langword="true"/> if any edge of the cell carries a wall or door; otherwise, <see langword="false"/>.</returns>
    public bool IsWalled(Cell c) => EdgeKey.GetNeighbors(c).HasEdge(Edges);

    /// <summary>
    /// Returns the walking distance in cells from a cell to every cell reached without crossing a blocking edge or a blocked cell.
    /// </summary>
    /// <param name="start">The cell to measure from.</param>
    /// <param name="blocked">The cells that can't be walked through.</param>
    /// <returns>The walking distance of every reached cell.</returns>
    public Dictionary<Cell, int> MeasureWalk(Cell start, IReadOnlySet<Cell> blocked)
    {
        var distance = new Dictionary<Cell, int> { [start] = 0 };
        var queue = new Queue<Cell>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (next, edge) in EdgeKey.GetNeighbors(cell))
            {
                if (!Cells.ContainsKey(next) ||
                    distance.ContainsKey(next) ||
                    Edges.TryGetValue(edge, out var kind) && kind.IsBlocking ||
                    blocked.Contains(next))
                    continue;
                
                distance[next] = distance[cell] + 1;
                queue.Enqueue(next);
            }
        }

        return distance;
    }

    /// <summary>
    /// Builds the fine layout of a plan.
    /// </summary>
    /// <param name="plan">The layout plan.</param>
    /// <returns>The fine layout.</returns>
    public static FineLayout Build(LayoutPlan plan)
    {
        int n = plan.Settings.UnitCells;
        var cells = new Dictionary<Cell, int>();
        foreach ((var unit, int region) in plan.Occupancy)
        {
            for (int i = 0; i < n; i++)
            {
                for (int innerIndex = 0; innerIndex < n; innerIndex++)
                {
                    cells[new Cell(n * unit.U + i, n * unit.V + innerIndex)] = region;
                }
            }
        }

        var opened = new HashSet<EdgeKey>();
        var kinds = new Dictionary<EdgeKey, EdgeKind>();
        var linkEdges = new List<EdgeKey[]>();
        foreach (var link in plan.Links)
        {
            var fine = link.Edges
                .SelectMany(Split)
                .OrderBy(k => k.A)
                .ThenBy(k => k.B)
                .ToArray();
            
            linkEdges.Add(fine);
            switch (link.Kind)
            {
                case LinkKind.SecretWall or LinkKind.SpawnWall:
                    foreach (var fineCell in fine)
                    {
                        kinds[fineCell] = link.Kind == LinkKind.SecretWall ? EdgeKind.SecretWall : EdgeKind.SpawnWall;
                    }

                    break;
                case LinkKind.Door when fine.Length == 2:
                    kinds[fine[1]] = EdgeKind.DoubleDoor;
                    kinds[fine[0]] = EdgeKind.DoubleDoorEnd;
                    break;
                case LinkKind.Door:
                    foreach (var innerFineCell in fine)
                    {
                        kinds[innerFineCell] = EdgeKind.Door;
                    }

                    break;
                case LinkKind.Arch:
                    foreach (var archFineCell in fine)
                    {
                        kinds[archFineCell] = EdgeKind.Doorway;
                    }

                    break;
                default:
                    opened.UnionWith(fine);
                    break;
            }
        }

        var edges = new Dictionary<EdgeKey, EdgeKind>();
        foreach (var jammed in plan.JammedDoors.SelectMany(Split))
        {
            kinds[jammed] = EdgeKind.ShutDoor;
        }

        foreach (var cell in cells.Keys)
        {
            foreach (var (_, k) in EdgeKey.GetNeighbors(cell))
            {
                var (a, b) = k.Cells;
                int ra = cells.GetValueOrDefault(a, -1);
                int rb = cells.GetValueOrDefault(b, -1);
                if (ra != rb && !opened.Contains(k))
                {
                    edges[k] = kinds.GetValueOrDefault(k, EdgeKind.Wall);
                }
            }
        }

        return new FineLayout { Cells = cells, Edges = edges, LinkEdges = linkEdges, Lattice = new Lattice(0, 0) };

        EdgeKey[] Split(EdgeKey k) => Enumerable.Range(0, n)
            .Select(i => k.Axis == 'v' ? new EdgeKey('v', n * k.A + i, n * k.B) : new EdgeKey('u', n * k.A, n * k.B + i)).ToArray();
    }
}
