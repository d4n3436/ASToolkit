using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Placement;

internal sealed class Placer
{
    private const int MaxTries = 25;

    private readonly Occupancy _occupancy;
    private readonly MapWriter _map;

    public Placer(Occupancy occupancy, MapWriter map, Random rng)
    {
        _occupancy = occupancy;
        _map = map;
        Rng = rng;
    }

    public Random Rng { get; }

    public Occupancy Occupancy => _occupancy;

    public MapWriter Map => _map;

    public Vector2[] GetSpots(IEnumerable<Point> cells)
    {
        var spots = new List<Vector2>();
        foreach (var cell in cells)
        {
            var spot = _occupancy.FindSpot(cell, Rng);
            if (spot is not null)
            {
                spots.Add(spot.Value);
            }
        }

        return spots.ToArray();
    }

    public bool TryPlace(KnownObject id, IReadOnlyList<Vector2> candidates, out Vector2 placed, Angle? direction = null, ReadOnlyMemory<byte> payload = default, Army? army = null,
        float z = 0, bool shouldTake = true)
    {
        int[] order = new int[candidates.Count];
        for (int index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        Rng.Shuffle(order);
        int tried = 0;
        foreach (int index in order)
        {
            if (tried++ == MaxTries)
            {
                break;
            }

            var facing = direction ?? new Angle((byte)Rng.Next(Angle.FullTurn));
            if (_occupancy.CanPlace(id, candidates[index], z == 0 ? _occupancy.GetRestingHeight(id) : z, direction: facing))
            {
                placed = candidates[index];
                CommitObject(id, placed, z, facing, payload, army);
                if (shouldTake)
                {
                    _occupancy.Taken.Add(_occupancy.Grid.GetCell(placed));
                }

                return true;
            }
        }

        placed = default;
        return false;
    }

    public void CommitObject(KnownObject id, Vector2 point, float z, Angle? direction, ReadOnlyMemory<byte> payload, Army? army)
    {
        z = z == 0 ? _occupancy.GetRestingHeight(id) : z;
        var facing = direction ?? new Angle((byte)Rng.Next(Angle.FullTurn));
        _occupancy.AddObject(id, point, z, facing);
        _map.Add(id, point, z, facing, false, payload, army);
    }
}
