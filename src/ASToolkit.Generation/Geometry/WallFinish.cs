using ASToolkit.Formats;

namespace ASToolkit.Generation.Geometry;

internal readonly record struct WallFinish(KnownObject SlashWall, KnownObject BackWall, KnownObject Beam, KnownObject SmallDoorWall, KnownObject DoubleDoorWall, KnownObject Roof, float RoofStep, KnownObject Breakable, KnownObject? Window = null, KnownObject? DoorLeaf = null, DoorSet? Doors = null);
