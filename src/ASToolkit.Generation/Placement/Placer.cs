using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using ASToolkit.Formats;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Placement;

internal sealed class Placer
{
    private const int MaxTries = 25;
    private const int SpotTries = 12;
    private const float SpotStart = 0.3f;
    private const float SpotSpread = 0.4f;
    private const float ClearSpotStart = 0.05f;
    private const float ClearSpotSpread = 0.9f;
    private const float Clearance = 0.15f;
    private const float SolidReach = 60;
    private readonly Occupancy _occupancy;
    private readonly MapWriter _map;
    private readonly Random _rng;
    private readonly List<Vector2> _laid = [];
    private readonly Dictionary<Point, List<Vector2>> _solids = [];

    public Placer(Occupancy occupancy, MapWriter map, Random rng)
    {
        _occupancy = occupancy;
        _map = map;
        _rng = rng;
    }

    public void IndexSolids(IEnumerable<Vector2> solids)
    {
        _solids.Clear();
        foreach (var solid in solids)
        {
            var bucket = GetBucket(solid);
            if (!_solids.TryGetValue(bucket, out var bucketed))
            {
                bucketed = [];
                _solids.Add(bucket, bucketed);
            }

            bucketed.Add(solid);
        }
    }

    public Vector2? FindSpot(Point cell, PlacementOptions options = PlacementOptions.None)
    {
        bool isClear = options.HasFlag(PlacementOptions.Clear);
        float start = isClear ? ClearSpotStart : SpotStart, spread = isClear ? ClearSpotSpread : SpotSpread;
        for (int i = 0; i < SpotTries; i++)
        {
            var point = _occupancy.Grid.ToWorld(new Vector2(cell.X + start + spread * _rng.NextSingle(), cell.Y + start + spread * _rng.NextSingle()));
            if (isClear ? _occupancy.GetClearance(point) >= Clearance : !_occupancy.IsInWall(point))
            {
                return point;
            }
        }

        return null;
    }

    public Vector2[] GetSpots(IEnumerable<Point> cells, PlacementOptions options = PlacementOptions.None) => cells
        .Select(cell => FindSpot(cell))
        .OfType<Vector2>()
        .Where(point => IsAccepted(point, options))
        .ToArray();

    public bool IsAccepted(Vector2 point, PlacementOptions options) =>
        (!options.HasFlag(PlacementOptions.Clear) || _occupancy.GetClearance(point) >= Clearance)
        && (!options.HasFlag(PlacementOptions.Seen) || _occupancy.IsVisible(point))
        && (!options.HasFlag(PlacementOptions.BySolid) || IsBySolid(point));

    public bool CanPlaceIn(KnownObject id, Point cell)
    {
        var spot = FindSpot(cell);
        return spot is not null && _occupancy.CanPlace(id, spot.Value, _occupancy.GetRestingHeight(id));
    }

    public bool PlaceInAnyCell(KnownObject id, IEnumerable<Point> cells, PlacementOptions options) => TryPlace(id, GetSpots(cells, options), options, out _);

    public bool TryPlace(KnownObject id, IReadOnlyList<Vector2> candidates, PlacementOptions options, out Vector2 placed)
    {
        int[] order = Enumerable.Range(0, candidates.Count).ToArray();
        _rng.Shuffle(order);

        foreach (int index in order.AsSpan(0, Math.Min(order.Length, MaxTries)))
        {
            var direction = GetDirection(options);
            if (_occupancy.CanPlace(id, candidates[index], _occupancy.GetRestingHeight(id), direction: direction))
            {
                placed = candidates[index];
                Place(id, placed, direction, options);
                return true;
            }
        }

        placed = default;
        return false;
    }

    public bool PlaceWholeGroup(ReadOnlySpan<KnownObject> ids, ReadOnlySpan<Vector2> points, PlacementOptions options)
    {
        _laid.Clear();
        foreach (var id in ids)
        {
            int count = _laid.Count;
            foreach (var point in points)
            {
                if (IsAccepted(point, options) && _occupancy.CanPlace(id, point, 0) && !Occupancy.IsNearAny(_laid, point, Occupancy.PickupGap))
                {
                    _laid.Add(point);
                    break;
                }
            }

            if (_laid.Count == count)
            {
                return false;
            }
        }

        PlaceGroup(ids, CollectionsMarshal.AsSpan(_laid), options);
        return true;
    }

    public void PlaceGroup(ReadOnlySpan<KnownObject> ids, ReadOnlySpan<Vector2> points, PlacementOptions options)
    {
        for (int index = 0; index < points.Length; index++)
        {
            Place(ids[index], points[index], GetDirection(options), options);
        }
    }

    public void Place(KnownObject id, Vector2 point, Angle direction, PlacementOptions options = PlacementOptions.None, ReadOnlyMemory<byte> payload = default)
    {
        float z = _occupancy.GetRestingHeight(id);
        bool isMonster = options.HasFlag(PlacementOptions.Monster);
        _occupancy.AddObject(id, point, z, direction);
        _map.Add(id, point, z, direction, false, isMonster && payload.IsEmpty ? MapWriter.MonsterPayload : payload, isMonster ? Army.Monsters : null);
        if (options.HasFlag(PlacementOptions.TakeCell))
        {
            _occupancy.Taken.Add(_occupancy.Grid.GetCell(point));
        }
    }

    private static Point GetBucket(Vector2 point) => new((int)MathF.Floor(point.X / SolidReach), (int)MathF.Floor(point.Y / SolidReach));

    private bool IsBySolid(Vector2 point)
    {
        var bucket = GetBucket(point);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (!_solids.TryGetValue(bucket + new Size(dx, dy), out var bucketed))
                    continue;

                foreach (var solid in bucketed)
                {
                    if (Vector2.Distance(solid, point) <= SolidReach)
                        return true;
                }
            }
        }

        return false;
    }

    private Angle GetDirection(PlacementOptions options) => options.HasFlag(PlacementOptions.Turned) ? new Angle((byte)_rng.Next(Angle.FullTurn)) : default;
}
