using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Geometry;

internal sealed record DoorSet(Dictionary<KnownObject, Dictionary<Angle, WallSpot>> Keypads, Angle BackFrame)
{
    public static DoorSet Lab { get; } = new(new()
    {
        [KnownObject.SmallDoor] = new() { [0] = new(new PointF(0, 7), 6, 0), [128] = new(new PointF(3, 1), 6, 128) },
        [KnownObject.DoubleDoor] = new() { [0] = new(new PointF(-2, 5), 4, 0), [64] = new(new PointF(0, 0), 4, 128) },
        [KnownObject.SmallDoorFrame] = new() { [0] = new(new PointF(-1, 1), 4, 0), [128] = new(new PointF(5, 4), 10, 128) },
        [KnownObject.DoubleDoorFrame] = new() { [0] = new(new PointF(-2, 6), 5, 0), [128] = new(new PointF(3, 2), 10, 128) }
    }, Angle.South);

    public static DoorSet Yard { get; } = new(new()
    {
        [KnownObject.SmallDoorFrame] = new() { [0] = new(new PointF(-1, 1), 4, 0), [64] = new(new PointF(7, 4), 10, 64) },
        [KnownObject.DoubleDoorFrame] = new() { [0] = new(new PointF(1, -3), -5, 192), [64] = new(new PointF(1, -3), -5, 192) }
    }, Angle.East);
}
