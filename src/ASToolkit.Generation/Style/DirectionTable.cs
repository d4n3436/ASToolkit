using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the directions decor objects take against each side of a wall and on open floor.
/// </summary>
public sealed class DirectionTable
{
    /// <summary>
    /// The least number of placements of an object the table holds before it judges the object's directions and frames.
    /// </summary>
    public const int MinSamples = 5;
    
    /// <summary>
    /// The distance from a wall, in cells, closer than which a frame that leans on a wall may stand.
    /// </summary>
    public const float LeanDistance = 1;

    /// <summary>
    /// The least number of placements of an object in one frame against one side of a wall before the table holds that frame's distance range.
    /// </summary>
    public const int MinDistanceSamples = 3;

    private const float RareShare = 0.05f;

    private readonly ObjectTable _objects;
    private readonly Dictionary<(KnownObject Id, WallSides Side), ReadOnlyMemory<byte>> _dirs;
    private readonly Dictionary<(KnownObject Id, WallSides Side), Dictionary<int, int>> _frames;
    private readonly Dictionary<KnownObject, ReadOnlyMemory<byte>> _open;
    private readonly IReadOnlySet<(KnownObject Id, int Frame)> _leaning;
    private readonly Dictionary<(KnownObject Id, WallSides Side, int Frame), (float Min, float Max)> _distances;
    private readonly Dictionary<KnownObject, float> _wallReaches;

    /// <summary>
    /// Initializes a new instance of the <see cref="DirectionTable"/> class.
    /// </summary>
    /// <param name="objects">The object table.</param>
    /// <param name="dirs">The direction values of each object's placements against each side of a wall, in order.</param>
    /// <param name="open">The direction values of each object's placements on open floor, in order.</param>
    /// <param name="leaning">The frames that mostly stand against a wall.</param>
    /// <param name="distances">The least and the greatest distance from the wall of each object against each side of a wall, by frame.</param>
    /// <param name="wallReaches">The greatest distance from a wall of each object that mostly stands against one.</param>
    public DirectionTable(ObjectTable objects, Dictionary<(KnownObject, WallSides), ReadOnlyMemory<byte>> dirs, Dictionary<KnownObject, ReadOnlyMemory<byte>> open,
        IReadOnlySet<(KnownObject, int)> leaning, Dictionary<(KnownObject, WallSides, int), (float, float)> distances, Dictionary<KnownObject, float> wallReaches)
    {
        _objects = objects;
        _dirs = dirs;
        _frames = dirs.Where(p => objects.TryFind(p.Key.Item1, out _))
            .ToDictionary(p => p.Key, p =>
            {
                objects.TryFind(p.Key.Item1, out var obj);
                return p.Value.ToArray().GroupBy(value => obj.GetFrame(new Angle(value), int.MaxValue)).ToDictionary(g => g.Key, g => g.Count());
            });
        _open = open;
        _leaning = leaning;
        _distances = distances;
        _wallReaches = wallReaches;
    }

    /// <summary>
    /// Determines whether an object with a direction at a point faces a way the table turns it against the nearest wall, stands off that wall as far
    /// as the table stands it when it is solid, and has a wall to lean on if its frame mostly leans on one.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="dir">The direction of the object.</param>
    /// <param name="edges">The wall edges with their kinds.</param>
    /// <param name="u">The u coordinate of the object on the lattice.</param>
    /// <param name="v">The v coordinate of the object on the lattice.</param>
    /// <returns><see langword="true"/> if the object fits; otherwise, <see langword="false"/>.</returns>
    public bool Fits(KnownObject id, Angle dir, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float u, float v) => Fits(id, dir, edges.FindNearestWall(u, v));

    /// <summary>
    /// Determines whether an object with a direction fits against the nearest wall, given as its side and distance.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="dir">The direction of the object.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns><see langword="true"/> if the object fits; otherwise, <see langword="false"/>.</returns>
    public bool Fits(KnownObject id, Angle dir, (WallSides Side, float Distance)? wall)
    {
        if (!_objects.TryFind(id, out var obj) || obj.FramesPerDirection == 0)
        {
            return true;
        }

        int frame = obj.GetFrame(dir, int.MaxValue);
        if (wall.HasValue && _frames.TryGetValue((id, wall.Value.Side), out var frames) && _dirs[(id, wall.Value.Side)].Length >= MinSamples && !frames.ContainsKey(frame))
        {
            return false;
        }

        if (obj.IsSolid && wall.HasValue && _distances.TryGetValue((id, wall.Value.Side, frame), out var range)
            && (wall.Value.Distance < range.Min - EdgeMapExtensions.WallSlack || wall.Value.Distance > range.Max + EdgeMapExtensions.WallSlack))
        {
            return false;
        }

        return !_leaning.Contains((id, frame)) || wall is { Distance: < LeanDistance };
    }

    /// <summary>
    /// Determines whether an object at a point stands within reach of a wall, or is one that stands away from walls at least one time in ten.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="edges">The wall edges with their kinds.</param>
    /// <param name="u">The u coordinate of the object on the lattice.</param>
    /// <param name="v">The v coordinate of the object on the lattice.</param>
    /// <returns><see langword="true"/> if the object stands within reach of a wall or is allowed away from walls; otherwise, <see langword="false"/>.</returns>
    public bool IsByWall(KnownObject id, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float u, float v) => IsByWall(id, edges.FindNearestWall(u, v));

    /// <summary>
    /// Determines whether an object stands within reach of the nearest wall, given as its side and distance.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns><see langword="true"/> if the object stands within reach of the wall or is allowed away from walls; otherwise, <see langword="false"/>.</returns>
    public bool IsByWall(KnownObject id, (WallSides Side, float Distance)? wall) =>
        !_wallReaches.TryGetValue(id, out float reach) || wall?.Distance <= reach + EdgeMapExtensions.WallSlack;

    /// <summary>
    /// Determines whether an object with a direction at a point takes that frame at least one time in twenty against the same side of a wall.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="dir">The direction of the object.</param>
    /// <param name="edges">The wall edges with their kinds.</param>
    /// <param name="u">The u coordinate of the object on the lattice.</param>
    /// <param name="v">The v coordinate of the object on the lattice.</param>
    /// <returns><see langword="true"/> if the frame is common against that side of the wall; otherwise, <see langword="false"/>.</returns>
    public bool IsCommon(KnownObject id, Angle dir, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float u, float v) => IsCommon(id, dir, edges.FindNearestWall(u, v));

    /// <summary>
    /// Determines whether an object takes that frame at least one time in twenty against the nearest wall, given as its side and distance.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="dir">The direction of the object.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns><see langword="true"/> if the frame is common against that side of the wall; otherwise, <see langword="false"/>.</returns>
    public bool IsCommon(KnownObject id, Angle dir, (WallSides Side, float Distance)? wall)
    {
        if (!wall.HasValue || !_objects.TryFind(id, out var obj) || obj.FramesPerDirection == 0 || !_frames.TryGetValue((id, wall.Value.Side), out var frames))
        {
            return true;
        }

        int total = frames.Values.Sum();
        return total < MinSamples || frames.GetValueOrDefault(obj.GetFrame(dir, int.MaxValue)) >= RareShare * total;
    }

    /// <summary>
    /// Picks a direction the table holds for an object in a similar spot, drawn by how often the object takes it, or any fitting direction if the
    /// table doesn't hold one.
    /// </summary>
    /// <param name="rng">The random number generator.</param>
    /// <param name="id">The object ID.</param>
    /// <param name="edges">The wall edges with their kinds.</param>
    /// <param name="u">The u coordinate of the object on the lattice.</param>
    /// <param name="v">The v coordinate of the object on the lattice.</param>
    /// <returns>The direction.</returns>
    public Angle PickDirection(Random rng, KnownObject id, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, float u, float v)
    {
        var wall = edges.FindNearestWall(u, v);
        var seen = (wall.HasValue ? _dirs.GetValueOrDefault((id, wall.Value.Side)) : _open.GetValueOrDefault(id)).Span;
        Span<sbyte> passes = stackalloc sbyte[256];
        int count = 0;
        foreach (byte value in seen)
        {
            var dir = new Angle(value);
            if (passes[dir.Value] == 0)
            {
                passes[dir.Value] = (sbyte)(Fits(id, dir, wall) && IsCommon(id, dir, wall) ? 1 : -1);
            }

            if (passes[dir.Value] > 0)
            {
                count++;
            }
        }

        if (count > 0)
        {
            int pick = rng.Next(count);
            foreach (byte value in seen)
            {
                if (passes[value] > 0 && pick-- == 0)
                {
                    return new Angle(value);
                }
            }
        }

        Angle[] dirs = [];
        if (_objects.TryFind(id, out var obj) && obj.Directions > 0)
        {
            dirs = Enumerable.Range(0, obj.Directions)
                .Select(i => new Angle((byte)(i * 256 / obj.Directions)))
                .Where(d => Fits(id, d, wall))
                .ToArray();
        }

        return dirs.Length > 0 ? dirs[rng.Next(dirs.Length)] : rng.NextAngle();
    }
}
