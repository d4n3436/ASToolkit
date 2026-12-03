using ASToolkit.Formats;

namespace ASToolkit.Generation.Structure;

internal sealed record Finish(KnownObject Slash, KnownObject Back, KnownObject Beam, KnownObject SmallDoorWall, KnownObject DoubleDoorWall, KnownObject Roof, float RoofStep, KnownObject Breakable,
    KnownObject? Window = null, KnownObject? DoorLeaf = null, bool IsYard = false)
{
    public static Finish Lab { get; } = new(KnownObject.BasementWallSlash, KnownObject.BasementWallBack, KnownObject.BasementBeam, KnownObject.SmallDoorWall, KnownObject.DoubleDoorWall, default, 0,
        KnownObject.BreakableWall);
}
