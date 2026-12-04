using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Placement;

internal sealed class Placer
{
    private const int MaxTries = 25;

    public Placer(Occupancy occupancy, MapWriter map, Random rng)
    {
        Occupancy = occupancy;
        Map = map;
        Rng = rng;
    }

    public Random Rng { get; }

    public Occupancy Occupancy { get; }

    public MapWriter Map { get; }

    public Vector2[] GetSpots(IEnumerable<Point> cells) => cells
        .Select(cell => Occupancy.FindSpot(cell, Rng))
        .OfType<Vector2>()
        .ToArray();

    public bool TryPlace(KnownObject id, IReadOnlyList<Vector2> candidates, out Vector2 placed, Angle? direction = null, ReadOnlyMemory<byte> payload = default, Army? army = null,
        float z = 0, bool shouldTake = true)
    {
        int[] order = Enumerable.Range(0, candidates.Count).ToArray();
        Rng.Shuffle(order);
        int tried = 0;
        foreach (int index in order)
        {
            if (tried++ == MaxTries)
            {
                break;
            }

            var facing = direction ?? new Angle((byte)Rng.Next(Angle.FullTurn));
            if (Occupancy.CanPlace(id, candidates[index], z == 0 ? Occupancy.GetRestingHeight(id) : z, direction: facing))
            {
                placed = candidates[index];
                CommitObject(id, placed, z, facing, payload, army);
                if (shouldTake)
                {
                    Occupancy.Taken.Add(Occupancy.Grid.GetCell(placed));
                }

                return true;
            }
        }

        placed = default;
        return false;
    }

    public void CommitObject(KnownObject id, Vector2 point, float z, Angle? direction, ReadOnlyMemory<byte> payload, Army? army)
    {
        z = z == 0 ? Occupancy.GetRestingHeight(id) : z;
        var facing = direction ?? new Angle((byte)Rng.Next(Angle.FullTurn));
        Occupancy.AddObject(id, point, z, facing);
        Map.Add(id, point, z, facing, false, payload, army);
    }
}
