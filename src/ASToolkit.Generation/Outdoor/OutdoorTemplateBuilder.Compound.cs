using ASToolkit.Generation.Geometry;
using static ASToolkit.Formats.KnownObject;

namespace ASToolkit.Generation.Outdoor;

internal sealed partial class OutdoorTemplateBuilder
{
    public static OutdoorTemplate CompoundTemplate => CampaignTemplate with
    {
        Size = new(2000, 2000),
        MaxSize = new(4000, 3000),
        Ambient = new(0x00696974, 0),
        BuildingCount = (6, 9),
        RowCount = (2, 3),
        Gap = (3, 6),
        Finishes =
        [
            new(BasementWallSlash, BasementWallBack, BasementBeam, SmallDoorWall, DoubleDoorWall, Earth, 1, BreakableWall, Doors: DoorSet.Yard),
            new(BasementWallSlash, BasementWallBack, BasementBeam, SmallDoorWall, DoubleDoorWall, BasementFloor, 1, BreakableWall, Doors: DoorSet.Yard),
            new(BasementWallSlash, BasementWallBack, BasementBeam, SmallDoorWall, DoubleDoorWall, BasementFloorAlt, 1, BreakableWall, Doors: DoorSet.Yard),
            new(BasementWallSlash, BasementWallBack, BasementBeam, SmallDoorWall, DoubleDoorWall, MilitaryBaseFloor, 2, BreakableWall, Doors: DoorSet.Yard),
            new(BasementWall2Slash, BasementWall2Back, BasementBeam2, SmallDoorWall2, DoubleDoorWall2, BasementFloor, 1, BreakableWall2, Doors: DoorSet.Yard)
        ],
        FinishShares = [3, 1, 1, 1, 1],
        CrateContents = [Shotgun, Health, Money, Money, Money],
        BreachScene = [new(DynamiteSite, 0, 0.4f, 0, 0), new(ObjectMarker, -0.06f, 1.48f, 0, 0)],
        KeyScene = [new(Dynamite, 0, 0, 13, 0), new(ObjectMarker, -0.12f, 1.02f, 0, 0)],
        KeyReach = 18,
        PackCount = (3, 4),
        PackSize = (10, 21),
        PackYellow = (1, 2),
        PackSpread = 2.5f,
        PackStartReach = 23,
        PackSpacing = 12,
        SpawnerCount = (1, 2),
        SpawnerMonsters = (10, 17),
        SpawnerMix = [Monster1, YellowMonster1, RedMonster1],
        SpawnerShares = [22, 4, 1],
        SpawnerTriggerRadius = 210
    };
}
