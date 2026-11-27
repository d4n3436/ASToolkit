using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;
using ASToolkit.Core;

namespace ASToolkit.Analysis.Reference;

/// <summary>
/// Represents how close the objects of each wall set stand to each other and to doorways in a set of levels.
/// </summary>
public sealed class ObjectRelationTable
{
    private const float FloorHeight = 5;
    private const int MinCount = 10;
    private const float LowQuantile = 0.05f;
    private const int BucketSize = 80;
    private const float TouchingShare = 0.5f;

    private readonly Dictionary<(WallSet WallSet, BlockingClass Blocking), float> _doorClearances;
    private readonly Dictionary<(WallSet WallSet, KnownObject Id, KnownObject Other, bool Raised), float> _spacings;

    private ObjectRelationTable(Dictionary<(WallSet, BlockingClass), float> doorClearances, Dictionary<(WallSet, KnownObject, KnownObject, bool), float> spacings)
    {
        _doorClearances = doorClearances;
        _spacings = spacings;
    }

    /// <summary>
    /// Measures the relations of the objects of every basement and concrete level of a set.
    /// </summary>
    /// <param name="levels">The reference levels.</param>
    /// <param name="objects">The object table.</param>
    /// <returns>The table.</returns>
    public static ObjectRelationTable Build(IEnumerable<ReferenceLevel> levels, ObjectTable objects)
    {
        var doorDistances = new Dictionary<(WallSet, BlockingClass), List<float>>();
        var spacings = new Dictionary<(WallSet, KnownObject, KnownObject, bool), float>();
        foreach (var level in levels.Where(level => level.Model.WallSet != WallSet.Outdoor))
        {
            var wallSet = level.Model.WallSet;
            var pieces = level.Map.Sprites.Where(sprite => IsPiece(sprite.Id)).ToArray();
            var buckets = new Dictionary<Point, List<int>>();
            for (int i = 0; i < pieces.Length; i++)
            {
                var key = GetBucket(pieces[i].Position.X, pieces[i].Position.Y);
                if (!buckets.TryGetValue(key, out var bucket))
                {
                    bucket = [];
                    buckets[key] = bucket;
                }

                bucket.Add(i);
            }

            var doorways = level.Survey.GetDoorways().Where(doorway => doorway.Kind.IsPassage).Select(doorway => doorway.Span).ToArray();
            for (int i = 0; i < pieces.Length; i++)
            {
                AddSpacings(spacings, wallSet, pieces, buckets, i, objects);
                var position = pieces[i].Position;
                var blocking = objects.GetBlocking(pieces[i].Id);
                if (position.Z < FloorHeight && blocking != BlockingClass.WalkThrough && doorways.Length > 0)
                {
                    if (!doorDistances.TryGetValue((wallSet, blocking), out var distances))
                    {
                        distances = [];
                        doorDistances[(wallSet, blocking)] = distances;
                    }

                    distances.Add(doorways.Min(doorway => doorway.MeasureDistance(new PointF(position.X, position.Y))));
                }
            }
        }

        var doorClearances = new Dictionary<(WallSet, BlockingClass), float>();
        foreach (var (key, distances) in doorDistances.Where(pair => pair.Value.Count >= MinCount))
        {
            distances.Sort();
            doorClearances[key] = distances[(int)(LowQuantile * (distances.Count - 1))];
        }

        return new ObjectRelationTable(doorClearances, spacings);
    }

    /// <summary>
    /// Returns the distance from a doorway that all but the closest 5% of the floor pieces of a blocking class keep in the levels of a wall set.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="blocking">The blocking class.</param>
    /// <returns>The distance, or null if too few pieces of the class stand in the levels.</returns>
    public float? GetDoorClearance(WallSet wallSet, BlockingClass blocking) =>
        _doorClearances.TryGetValue((wallSet, blocking), out float distance) ? distance : null;

    /// <summary>
    /// Returns how close the levels of a wall set stand two decor objects that block the player at the same height, as the share of their summed
    /// sizes that their centers keep apart along the nearer axis, at most one half.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="id">The ID of the first object.</param>
    /// <param name="other">The ID of the second object.</param>
    /// <param name="raised">Whether the objects stand raised above the floor.</param>
    /// <returns>The share of the summed sizes.</returns>
    public float GetSpacing(WallSet wallSet, KnownObject id, KnownObject other, bool raised) =>
        _spacings.GetValueOrDefault((wallSet, (KnownObject)Math.Min((int)id, (int)other), (KnownObject)Math.Max((int)id, (int)other), raised), TouchingShare);

    private static bool IsPiece(KnownObject id) =>
        id != KnownObject.Earth && !KnownObject.Floors.Contains(id) && !KnownObject.BasementWalls.Contains(id) && !KnownObject.ConcreteWalls.Contains(id);

    // Keep, per pair of blocking objects at the same height, the smallest share of their summed sizes that their centers stood apart
    private static void AddSpacings(Dictionary<(WallSet, KnownObject, KnownObject, bool), float> spacings, WallSet wallSet, MergedMapSprite[] pieces,
        Dictionary<Point, List<int>> buckets, int index, ObjectTable objects)
    {
        var piece = pieces[index];
        if (!piece.Id.IsDecor || objects.GetBlocking(piece.Id) == BlockingClass.WalkThrough || !objects.TryFind(piece.Id, out var obj))
            return;

        bool raised = piece.Position.Z >= FloorHeight;
        foreach (int otherIndex in GetNear(buckets, piece.Position.X, piece.Position.Y))
        {
            var other = pieces[otherIndex];
            if (otherIndex <= index || !other.Id.IsDecor || other.Position.Z >= FloorHeight != raised || objects.GetBlocking(other.Id) == BlockingClass.WalkThrough
                || !objects.TryFind(other.Id, out var otherObj))
            {
                continue;
            }

            float spacing = Math.Max(Math.Abs(other.Position.X - piece.Position.X) / Math.Max(1, obj.Size.X + otherObj.Size.X),
                Math.Abs(other.Position.Y - piece.Position.Y) / Math.Max(1, obj.Size.Y + otherObj.Size.Y));
            var key = (wallSet, (KnownObject)Math.Min((int)piece.Id, (int)other.Id), (KnownObject)Math.Max((int)piece.Id, (int)other.Id), raised);
            if (spacing < spacings.GetValueOrDefault(key, TouchingShare))
            {
                spacings[key] = spacing;
            }
        }
    }

    private static Point GetBucket(float x, float y) => new((int)MathF.Floor(x / BucketSize), (int)MathF.Floor(y / BucketSize));

    private static IEnumerable<int> GetNear(Dictionary<Point, List<int>> buckets, float x, float y)
    {
        (int bx, int by) = GetBucket(x, y);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (buckets.TryGetValue(new Point(bx + dx, by + dy), out var bucket))
                {
                    foreach (int index in bucket)
                    {
                        yield return index;
                    }
                }
            }
        }
    }
}
