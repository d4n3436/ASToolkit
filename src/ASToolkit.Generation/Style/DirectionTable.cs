using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a table of the directions decor objects have against each side of a wall and on open floor.
/// </summary>
public sealed class DirectionTable
{
    /// <summary>
    /// Represents the minimum number of placements of an object needed by the table to judge the object's directions and frames.
    /// </summary>
    public const int MinSamples = 5;

    /// <summary>
    /// Represents the distance from a wall, in cells, below which a frame that leans on a wall may be placed.
    /// </summary>
    public const float LeanDistance = 1;

    private const float RareShare = 0.05f;

    private readonly ObjectTable _objects;
    private readonly Dictionary<WallSideKey, ReadOnlyMemory<byte>> _dirs;
    private readonly Dictionary<WallSideKey, Dictionary<int, int>> _frames;
    private readonly Dictionary<KnownObject, ReadOnlyMemory<byte>> _open;
    private readonly IReadOnlySet<ObjectFrame> _leaning;

    /// <summary>
    /// Initializes a new instance of the <see cref="DirectionTable"/> class.
    /// </summary>
    /// <param name="objects">The object table.</param>
    /// <param name="dirs">The direction values of each object's placements against each side of a wall, in order.</param>
    /// <param name="open">The direction values of each object's placements on open floor, in order.</param>
    /// <param name="leaning">The frames that are mostly placed against a wall.</param>
    public DirectionTable(ObjectTable objects, Dictionary<WallSideKey, ReadOnlyMemory<byte>> dirs, Dictionary<KnownObject, ReadOnlyMemory<byte>> open, IReadOnlySet<ObjectFrame> leaning)
    {
        _objects = objects;
        _dirs = dirs;
        _frames = dirs.Where(p => objects.TryFind(p.Key.Id, out _))
            .ToDictionary(p => p.Key, p =>
            {
                objects.TryFind(p.Key.Id, out var gameObject);
                return p.Value.ToArray().GroupBy(value => gameObject.GetFrame(new Angle(value), int.MaxValue)).ToDictionary(g => g.Key, g => g.Count());
            });
        _open = open;
        _leaning = leaning;
    }

    /// <summary>
    /// Determines whether an object with a direction fits against the nearest wall, given as its side and distance.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="direction">The direction of the object.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns><see langword="true"/> if the object fits; otherwise, <see langword="false"/>.</returns>
    public bool IsDirectionAllowed(KnownObject id, Angle direction, NearestWall? wall)
    {
        if (!_objects.TryFind(id, out var gameObject) || gameObject.FramesPerDirection == 0)
        {
            return true;
        }

        int frame = gameObject.GetFrame(direction, int.MaxValue);
        if (wall.HasValue && _frames.TryGetValue(new WallSideKey(id, wall.Value.Side), out var frames) && _dirs[new WallSideKey(id, wall.Value.Side)].Length >= MinSamples && !frames.ContainsKey(frame))
        {
            return false;
        }

        return !_leaning.Contains(new ObjectFrame(id, frame)) || wall is { Distance: < LeanDistance };
    }

    /// <summary>
    /// Determines whether an object uses that frame in at least one of every twenty placements against the nearest wall, given as its side and distance.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <param name="direction">The direction of the object.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns><see langword="true"/> if the frame is common against that side of the wall; otherwise, <see langword="false"/>.</returns>
    public bool IsCommon(KnownObject id, Angle direction, NearestWall? wall)
    {
        if (!wall.HasValue || !_objects.TryFind(id, out var gameObject) || gameObject.FramesPerDirection == 0 || !_frames.TryGetValue(new WallSideKey(id, wall.Value.Side), out var frames))
        {
            return true;
        }

        int total = frames.Values.Sum();
        return total < MinSamples || frames.GetValueOrDefault(gameObject.GetFrame(direction, int.MaxValue)) >= RareShare * total;
    }

    /// <summary>
    /// Picks a direction listed in the table for an object beside a given nearest wall, picked by how often the object uses it, or any fitting direction if the table doesn't have one.
    /// </summary>
    /// <param name="rng">The random number generator.</param>
    /// <param name="id">The object ID.</param>
    /// <param name="wall">The side and the distance of the nearest wall, or null if there isn't one.</param>
    /// <returns>The direction.</returns>
    public Angle PickDirection(Random rng, KnownObject id, NearestWall? wall)
    {
        var seen = (wall.HasValue ? _dirs.GetValueOrDefault(new WallSideKey(id, wall.Value.Side)) : _open.GetValueOrDefault(id)).Span;
        Span<sbyte> passes = stackalloc sbyte[256];
        int count = 0;
        foreach (byte value in seen)
        {
            var direction = new Angle(value);
            if (passes[direction.Value] == 0)
            {
                passes[direction.Value] = (sbyte)(IsDirectionAllowed(id, direction, wall) && IsCommon(id, direction, wall) ? 1 : -1);
            }

            if (passes[direction.Value] > 0)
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
        if (_objects.TryFind(id, out var gameObject) && gameObject.Directions > 0)
        {
            dirs = Enumerable.Range(0, gameObject.Directions)
                .Select(i => new Angle((byte)(i * 256 / gameObject.Directions)))
                .Where(d => IsDirectionAllowed(id, d, wall))
                .ToArray();
        }

        return dirs.Length > 0 ? dirs[rng.Next(dirs.Length)] : rng.NextAngle();
    }
}
