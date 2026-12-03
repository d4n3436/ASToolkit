using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record CorpsePose(Dictionary<Angle, float> Pictures, Dictionary<Angle, Seat> Seats, float PieceShare, Dictionary<PieceFamily, SeatOffsets> Partners)
{
    public Angle DrawLying(Random rng)
    {
        var lying = Pictures.Where(picture => !Seats.ContainsKey(picture.Key)).ToArray();

        return lying[rng.NextWeighted(lying.Select(picture => picture.Value).ToArray())].Key;
    }
}
