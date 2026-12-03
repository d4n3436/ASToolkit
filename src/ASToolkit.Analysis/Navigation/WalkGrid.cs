using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents the walkable cell grid of a loaded map.
/// </summary>
public sealed class WalkGrid
{
    /// <summary>
    /// Represents the side of a cell in pixels.
    /// </summary>
    public const int CellSize = 8;

    /// <summary>
    /// Represents the number of cells next to a cell, diagonals included.
    /// </summary>
    public const int NeighborCount = 8;

    private const float MovedDistanceSquared = 1e-6f;
    private const int RefreshInterval = 64;
    private const int LineSamplesPerCell = 2;

    private static readonly Point[] NeighborSteps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)];

    private readonly Map _map;
    private readonly WalkCellFlags[] _flags;
    private readonly short[] _ground;
    private readonly byte[] _edges;
    private readonly int[] _edgeStamps;
    private readonly int[] _neighborOffsets;
    private readonly List<ObstacleWatch> _watched = [];
    private readonly HashSet<Sprite> _seen = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Vid, bool> _isWatchable = new(ReferenceEqualityComparer.Instance);
    private readonly int[] _layerCounts = new int[Map.LayerCount];
    private ClosedGates _edgeClosed;
    private int _edgeEpoch = 1;
    private int _refreshedAt = -RefreshInterval;
    private int _closedAt = -1;
    private ClosedGates _closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="WalkGrid"/> class.
    /// </summary>
    /// <param name="map">The loaded map.</param>
    public WalkGrid(Map map)
    {
        _map = map;
        Walker = map.FindVid(KnownObject.PlayerLegs) ?? throw new InvalidOperationException("The map does not have the player's legs object.");
        Columns = (int)MathF.Ceiling(map.Size.Width / CellSize);
        Rows = (int)MathF.Ceiling(map.Size.Height / CellSize);
        _flags = new WalkCellFlags[Columns * Rows];
        _ground = new short[Columns * Rows];
        _edges = new byte[Columns * Rows];
        _edgeStamps = new int[Columns * Rows];
        _neighborOffsets = NeighborSteps.Select(step => step.X + step.Y * Columns).ToArray();
        AddNewSprites(isInvalidating: false);
    }

    /// <summary>
    /// Gets the object the cells are sampled for.
    /// </summary>
    public Vid Walker { get; }

    /// <summary>
    /// Gets the number of cell columns.
    /// </summary>
    public int Columns { get; }

    /// <summary>
    /// Gets the number of cell rows.
    /// </summary>
    public int Rows { get; }

    /// <summary>
    /// Gets the number of cells.
    /// </summary>
    public int Count => _flags.Length;

    /// <summary>
    /// Gets the version of the sampled cells.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Gets the gates that are closed in the map's current state.
    /// </summary>
    public ClosedGates ClosedGates
    {
        get
        {
            if (_closedAt == _map.CurrentTime)
                return _closed;

            _closed = ClosedGates.BreakableWalls | ClosedGates.Destructibles;

            if (_map.DoorsLocked)
            {
                _closed |= ClosedGates.Doors;
            }

            if (_map.FencesUp)
            {
                _closed |= ClosedGates.Fences;
            }

            _closedAt = _map.CurrentTime;

            return _closed;
        }
    }

    /// <summary>
    /// Determines whether an object blocks the walker.
    /// </summary>
    /// <param name="vid">The shared data of the object.</param>
    /// <returns><see langword="true"/> if the object is a solid obstacle; otherwise, <see langword="false"/>.</returns>
    public static bool IsObstacle(Vid vid) => vid.Id == KnownObject.Crate ||
        !(vid.SpriteType.HasFlag(OldSpriteType.Unit) || vid.SpriteType.HasFlag(OldSpriteType.Avia) || vid.SpriteType.HasFlag(OldSpriteType.Cannon) || vid.Class == SpriteClass.Man);

    /// <summary>
    /// Determines whether a sprite is a solid obstacle that overlaps a walker's box on the collision layers of the walker.
    /// </summary>
    /// <param name="walker">The shared data of the walker.</param>
    /// <param name="position">The position of the center of the walker's base.</param>
    /// <param name="sprite">The sprite to test.</param>
    /// <param name="isHeightIgnored">Whether the test only compares the boxes on the ground plane.</param>
    /// <returns><see langword="true"/> if the sprite blocks the walker; otherwise, <see langword="false"/>.</returns>
    public static bool IsBlocking(Vid walker, Vector3 position, Sprite sprite, bool isHeightIgnored = false)
    {
        var vid = sprite.Vid;
        var obstacle = sprite.Position;

        if ((vid.MoveMask & walker.MoveMask) == 0 || sprite.Animation >= SpriteAnimation.Death || !IsObstacle(vid) ||
            MathF.Abs(obstacle.X - position.X) >= vid.Half.X + walker.Half.X || MathF.Abs(obstacle.Y - position.Y) >= vid.Half.Y + walker.Half.Y)
            return false;

        return isHeightIgnored || position.Z <= obstacle.Z + vid.Size.Z && obstacle.Z <= position.Z + walker.Size.Z;
    }

    /// <summary>
    /// Returns the cell nearest to a point.
    /// </summary>
    /// <param name="point">The point in map coordinates.</param>
    /// <returns>The index of the cell, or -1 if the point is outside the map.</returns>
    public int GetCell(Vector2 point)
    {
        int column = (int)MathF.Round(point.X / CellSize);
        int row = (int)MathF.Round(point.Y / CellSize);

        return column >= 0 && row >= 0 && column < Columns && row < Rows ? row * Columns + column : -1;
    }

    /// <summary>
    /// Returns the center of a cell.
    /// </summary>
    /// <param name="cell">The index of the cell.</param>
    /// <returns>The center in map coordinates.</returns>
    public Vector2 GetCenter(int cell)
    {
        (int row, int column) = Math.DivRem(cell, Columns);

        return new Vector2(column * CellSize, row * CellSize);
    }

    /// <summary>
    /// Determines whether the walker fits on a cell with some gates closed.
    /// </summary>
    /// <param name="cell">The index of the cell.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <returns><see langword="true"/> if the walker fits; otherwise, <see langword="false"/>.</returns>
    public bool IsPassable(int cell, ClosedGates closed)
    {
        var flags = SampleCell(cell);

        return (flags & (WalkCellFlags.Blocked | GetGateFlags(closed))) == 0;
    }

    /// <summary>
    /// Finds the cells the walker can step to from a cell.
    /// </summary>
    /// <param name="cell">The index of the cell the walker is on.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <param name="known">Marks each cell already known to the caller, as a value of 0 or more.</param>
    /// <param name="neighbors">Receives, for each of the eight sides, the index of the cell reached by the step, or -1 if the walker can't step there or the cell is already known to the caller.</param>
    public void ExpandCell(int cell, ClosedGates closed, ReadOnlySpan<int> known, Span<int> neighbors)
    {
        if (closed != _edgeClosed)
        {
            _edgeClosed = closed;
            _edgeEpoch++;
        }

        if (_edgeStamps[cell] != _edgeEpoch)
        {
            _edges[cell] = FindEdges(cell, closed);
            _edgeStamps[cell] = _edgeEpoch;
        }

        int edges = _edges[cell];

        for (int side = 0; side < NeighborCount; side++)
        {
            int next = cell + _neighborOffsets[side];
            neighbors[side] = (edges >> side & 1) != 0 && known[next] < 0 ? next : -1;
        }
    }

    /// <summary>
    /// Determines whether the walker can go straight from one point to another over passable cells.
    /// </summary>
    /// <param name="from">The start in map coordinates.</param>
    /// <param name="to">The end in map coordinates.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <param name="ignoredEnd">The length in pixels at the end of the line that may be blocked.</param>
    /// <returns><see langword="true"/> if every cell on the line is passable; otherwise, <see langword="false"/>.</returns>
    public bool HasClearLine(Vector2 from, Vector2 to, ClosedGates closed, float ignoredEnd = 0)
    {
        float length = Vector2.Distance(from, to);
        int samples = Math.Max(1, (int)MathF.Ceiling(length * LineSamplesPerCell / CellSize));
        int previous = -1;

        for (int sample = 0; sample <= samples; sample++)
        {
            if (length * (1 - sample / (float)samples) < ignoredEnd)
                break;

            int cell = GetCell(Vector2.Lerp(from, to, sample / (float)samples));

            if (cell == previous)
                continue;

            if (cell < 0 || !IsPassable(cell, closed) || previous >= 0 && !IsGroundWalkable(previous, cell))
                return false;

            previous = cell;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a straight line crosses a cell with a gate that counts as closed.
    /// </summary>
    /// <param name="from">The start in map coordinates.</param>
    /// <param name="to">The end in map coordinates.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <returns><see langword="true"/> if a cell on the line has a closed gate; otherwise, <see langword="false"/>.</returns>
    public bool CrossesGate(Vector2 from, Vector2 to, ClosedGates closed)
    {
        float length = Vector2.Distance(from, to);
        int samples = Math.Max(1, (int)MathF.Ceiling(length * LineSamplesPerCell / CellSize));
        int previous = -1;

        for (int sample = 0; sample <= samples; sample++)
        {
            int cell = GetCell(Vector2.Lerp(from, to, sample / (float)samples));

            if (cell < 0 || cell == previous)
                continue;

            if ((SampleCell(cell) & GetGateFlags(closed)) != 0)
                return true;

            previous = cell;
        }

        return false;
    }

    /// <summary>
    /// Finds the passable cell closest to a point.
    /// </summary>
    /// <param name="point">The point in map coordinates.</param>
    /// <param name="radius">The farthest distance in pixels from the point to look.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <returns>The index of the cell, or -1 if there is none within the radius.</returns>
    public int FindPassableCell(Vector2 point, float radius, ClosedGates closed) => FindPassableCell(point, radius, closed, new AcceptAllCells());

    /// <summary>
    /// Finds the passable cell closest to a point among the cells accepted by a filter.
    /// </summary>
    /// <typeparam name="TFilter">The type of the filter.</typeparam>
    /// <param name="point">The point in map coordinates.</param>
    /// <param name="radius">The farthest distance in pixels from the point to look.</param>
    /// <param name="closed">The gates that count as walls.</param>
    /// <param name="filter">The filter for the cells to consider.</param>
    /// <returns>The index of the cell, or -1 if there is none within the radius.</returns>
    public int FindPassableCell<TFilter>(Vector2 point, float radius, ClosedGates closed, TFilter filter)
        where TFilter : ICellFilter
    {
        int centerColumn = (int)MathF.Round(point.X / CellSize);
        int centerRow = (int)MathF.Round(point.Y / CellSize);
        int reach = (int)MathF.Ceiling(radius / CellSize);
        int best = -1;
        float nearest = radius * radius;

        for (int ring = 0; ring <= reach && ring * CellSize <= MathF.Sqrt(nearest) + CellSize; ring++)
        {
            for (int row = centerRow - ring; row <= centerRow + ring; row++)
            {
                int step = Math.Abs(row - centerRow) == ring ? 1 : 2 * ring;

                for (int column = centerColumn - ring; column <= centerColumn + ring; column += step)
                {
                    if (column < 0 || row < 0 || column >= Columns || row >= Rows)
                        continue;

                    int cell = row * Columns + column;
                    float distance = Vector2.DistanceSquared(GetCenter(cell), point);

                    if ((distance < nearest || distance.IsExactly(nearest) && cell > best) && IsPassable(cell, closed) && filter.IsAccepted(cell))
                    {
                        nearest = distance;
                        best = cell;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Samples the cells around sprites that appeared, moved or were destroyed since the last refresh.
    /// </summary>
    /// <returns><see langword="true"/> if an obstacle appeared or disappeared; otherwise, <see langword="false"/>.</returns>
    public bool RefreshChangedCells()
    {
        if (_map.CurrentTime - _refreshedAt < RefreshInterval)
            return false;

        _refreshedAt = _map.CurrentTime;
        bool hasChanged = AddNewSprites(isInvalidating: true);
        bool hasMoved = false;

        foreach (var watch in _watched)
        {
            var sprite = watch.Sprite;
            bool isPresent = IsPresent(sprite);
            bool hasAppeared = isPresent != watch.IsPresent;

            if (!hasAppeared && Vector3.DistanceSquared(sprite.Position, watch.Position) <= MovedDistanceSquared)
                continue;

            InvalidateAround(watch.Position.AsVector2(), GetExtent(sprite.Vid));
            InvalidateAround(sprite.Position.AsVector2(), GetExtent(sprite.Vid));
            watch.IsPresent = isPresent;
            watch.Position = sprite.Position;
            hasChanged |= hasAppeared && IsWalkabilityChange(sprite.Vid);
            hasMoved = true;
        }

        if (hasChanged || hasMoved)
        {
            Version++;
        }

        return hasChanged;
    }

    private static WalkCellFlags GetGateFlags(ClosedGates gates) =>
        (gates.HasFlag(ClosedGates.Doors) ? WalkCellFlags.Doors : WalkCellFlags.None)
        | (gates.HasFlag(ClosedGates.Fences) ? WalkCellFlags.Fences : WalkCellFlags.None)
        | (gates.HasFlag(ClosedGates.BreakableWalls) ? WalkCellFlags.BreakableWalls : WalkCellFlags.None)
        | (gates.HasFlag(ClosedGates.Destructibles) ? WalkCellFlags.Destructibles : WalkCellFlags.None);

    private static ClosedGates GetGate(KnownObject id) => id switch
    {
        KnownObject.SmallDoor or KnownObject.DoubleDoor => ClosedGates.Doors,
        KnownObject.Fence or KnownObject.FenceLowerStep or KnownObject.FenceUpperStep => ClosedGates.Fences,
        KnownObject.BreakableWall or KnownObject.BreakableWall2 => ClosedGates.BreakableWalls,
        _ => ClosedGates.None
    };

    private static bool IsPresent(Sprite sprite) => sprite.Animation < SpriteAnimation.Death && sprite.ReferenceCount > 0;

    private static Vector2 GetExtent(Vid vid)
    {
        var extent = vid.Half;

        foreach (var point in vid.HeightPoints)
        {
            extent = Vector2.Max(extent, new Vector2(Math.Abs(point.X), Math.Abs(point.Y)));
        }

        return extent;
    }

    private byte FindEdges(int cell, ClosedGates closed)
    {
        int row = Math.DivRem(cell, Columns, out int column);
        int edges = 0;
        Span<bool> isOpen = stackalloc bool[4];

        for (int side = 0; side < NeighborCount; side++)
        {
            int next = GetNeighbor(column, row, side);
            bool isStep = next >= 0 && IsPassable(next, closed);

            if (side < 4)
            {
                isOpen[side] = isStep;
            }
            else
            {
                isStep &= isOpen[side == 4 || side == 5 ? 0 : 1] && isOpen[side == 4 || side == 6 ? 2 : 3];
            }

            if (isStep && IsGroundWalkable(cell, next))
            {
                edges |= 1 << side;
            }
        }

        return (byte)edges;
    }

    private int GetNeighbor(int column, int row, int side)
    {
        column += NeighborSteps[side].X;
        row += NeighborSteps[side].Y;

        return column >= 0 && row >= 0 && column < Columns && row < Rows ? row * Columns + column : -1;
    }

    private bool IsGroundWalkable(int from, int to)
    {
        if (((SampleCell(from) | SampleCell(to)) & WalkCellFlags.Gates) != 0)
            return true;

        int rise = _ground[to] - _ground[from];

        return rise <= Walker.StepHeight && -rise <= Walker.DropHeight;
    }

    private WalkCellFlags SampleCell(int cell)
    {
        if (_flags[cell].HasFlag(WalkCellFlags.Sampled))
            return _flags[cell];

        var center = GetCenter(cell);
        float ground = _map.GetGroundZForMoveTo(Walker, center);
        var half = Walker.Half;
        var reach = half + _map.Sprites.LargestHalf;
        var flags = ground > Walker.StepHeight ? WalkCellFlags.Sampled | WalkCellFlags.Blocked : WalkCellFlags.Sampled;

        var point = new Vector3(center, ground);

        foreach (var sprite in _map.Sprites.GetNear(center - reach, center + reach))
        {
            var vid = sprite.Vid;

            if (!IsBlocking(Walker, point, sprite, isHeightIgnored: true))
                continue;

            var gate = GetGate(vid.Id);

            if (gate == ClosedGates.None && vid.MaxHp > 0)
            {
                gate = ClosedGates.Destructibles;
            }

            if (gate != ClosedGates.None)
            {
                flags |= GetGateFlags(gate);
            }
            else if (IsBlocking(Walker, point, sprite))
            {
                flags |= WalkCellFlags.Blocked;
            }
        }

        _ground[cell] = (short)Math.Clamp(ground, short.MinValue, short.MaxValue);
        _flags[cell] = flags;

        return flags;
    }

    private void InvalidateAround(Vector2 center, Vector2 half)
    {
        var reach = half + Walker.Half + new Vector2(CellSize);
        int firstColumn = Math.Max(0, (int)MathF.Floor((center.X - reach.X) / CellSize));
        int lastColumn = Math.Min(Columns - 1, (int)MathF.Floor((center.X + reach.X) / CellSize));
        int firstRow = Math.Max(0, (int)MathF.Floor((center.Y - reach.Y) / CellSize));
        int lastRow = Math.Min(Rows - 1, (int)MathF.Floor((center.Y + reach.Y) / CellSize));

        if (firstColumn > lastColumn || firstRow > lastRow)
            return;

        for (int row = firstRow; row <= lastRow; row++)
        {
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                _flags[row * Columns + column] = WalkCellFlags.None;
            }
        }

        int firstEdgeColumn = Math.Max(0, firstColumn - 1);
        int lastEdgeColumn = Math.Min(Columns - 1, lastColumn + 1);
        for (int row = Math.Max(0, firstRow - 1); row <= Math.Min(Rows - 1, lastRow + 1); row++)
        {
            Array.Clear(_edgeStamps, row * Columns + firstEdgeColumn, lastEdgeColumn - firstEdgeColumn + 1);
        }
    }

    private static bool IsGateOrSpawnWall(Vid vid) => GetGate(vid.Id) != ClosedGates.None || vid.Id is KnownObject.SpawnWallSlash or KnownObject.SpawnWallBack;

    private bool IsWalkabilityChange(Vid vid) => vid.HeightPoints.Count != 0 || IsGateOrSpawnWall(vid) || IsObstacle(vid) && (vid.MoveMask & Walker.MoveMask) != 0;

    private bool IsWatchable(Vid vid)
    {
        if (!_isWatchable.TryGetValue(vid, out bool isWatchable))
        {
            isWatchable = vid.CanBePushed || IsGateOrSpawnWall(vid) || IsObstacle(vid) && vid.MaxHp > 0 && (vid.MoveMask & Walker.MoveMask) != 0;
            _isWatchable[vid] = isWatchable;
        }

        return isWatchable;
    }

    private bool AddNewSprites(bool isInvalidating)
    {
        bool hasAdded = false;

        for (int layer = 0; layer < Map.LayerCount; layer++)
        {
            var sprites = _map.GetLayer(layer);

            if (sprites.Count == _layerCounts[layer])
                continue;

            int first = _layerCounts[layer];
            _layerCounts[layer] = sprites.Count;
            for (int index = first; index < sprites.Count; index++)
            {
                var sprite = sprites[index];

                if (sprite is null || !_seen.Add(sprite))
                    continue;

                var vid = sprite.Vid;

                if (IsWatchable(vid))
                {
                    _watched.Add(new ObstacleWatch(sprite, IsPresent(sprite)));
                }

                if (isInvalidating && (vid.HeightPoints.Count != 0 || IsWatchable(vid)))
                {
                    InvalidateAround(sprite.Position.AsVector2(), GetExtent(vid));
                    hasAdded |= IsWalkabilityChange(vid);
                }
            }
        }

        return hasAdded;
    }
}
