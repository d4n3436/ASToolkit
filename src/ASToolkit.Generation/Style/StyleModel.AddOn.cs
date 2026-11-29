using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

public sealed partial class StyleModel
{
    private static IReadOnlyList<DonorCandidate> CreateAddOnFirstLevels() =>
    [
        new("ADDON/Level_01.map", WallSet.Outdoor, LevelStyle.Ungated, 564, 400),
        new("ADDON2/Level_01.map", WallSet.Outdoor, LevelStyle.Ungated, 7852, 1700)
    ];

    private static WallClearanceTable CreateAddOnOutdoorClearance() => new(
        new Dictionary<KnownObject, (float, float)>
        {
            [KnownObject.EmbeddedShadow] = (0.5625f, 0.61428547f), [KnownObject.Container] = (1.6999998f, 1.6999998f),
            [KnownObject.Barrel] = (0.53033006f, 0.5482149f), [KnownObject.Cylinder] = (0.6339283f, 0.6339283f),
            [KnownObject.Crate] = (0.07508543f, 0.5910711f), [KnownObject.BrokenKeypad] = (0.1875f, 0.1875f),
            [KnownObject.Container2Alt] = (0.02321434f, 0.02321434f), [KnownObject.StreetLamp] = (0.055355072f, 0.21964264f),
            [KnownObject.SmallBloodPool] = (0.04140091f, 0.4334507f), [KnownObject.VerticalBloodPool] = (1.1928573f, 1.1928573f),
            [KnownObject.SoldierCorpse] = (0.119644165f, 0.119644165f), [KnownObject.Truck] = (1.0714283f, 1.0714283f),
            [KnownObject.Container2] = (1.4125004f, 1.4125004f), [KnownObject.ZDummy] = (0.42321396f, 0.42321396f),
            [KnownObject.BigOutdoorLight] = (1.1704952f, 1.1704952f), [KnownObject.LargeBloodPool] = (1.1514853f, 1.1514853f),
            [KnownObject.Plant] = (0.18035698f, 0.21607208f), [KnownObject.Playground] = (1.5494322f, 1.5494322f),
            [KnownObject.Trees] = (0.18214417f, 0.2857151f), [KnownObject.WoodenDoor] = (0.21785736f, 0.21785736f),
            [KnownObject.GreenBloodPool] = (0.38928604f, 0.38928604f)
        },
        new Dictionary<KnownObject, (float, float)>
        {
            [KnownObject.GreenArmor] = (6f, 8.25f), [KnownObject.YellowArmor] = (6f, 8.25f), [KnownObject.RedArmor] = (6f, 8.25f),
            [KnownObject.Invulnerability] = (6f, 8.25f), [KnownObject.Health] = (6f, 9.900001f), [KnownObject.BigHealth] = (6f, 9.900001f),
            [KnownObject.MegaHealth] = (6f, 9.900001f), [KnownObject.Medkit] = (6f, 8.25f), [KnownObject.Drone] = (6f, 8.25f),
            [KnownObject.SpeedUp] = (6f, 8.25f), [KnownObject.SlowDown] = (6f, 8.25f), [KnownObject.FreezeMonsters] = (6f, 8.25f),
            [KnownObject.ExtraLife] = (6f, 8.25f), [KnownObject.Bomb] = (6f, 8.25f), [KnownObject.SecondBomb] = (6f, 8.25f),
            [KnownObject.Adrenaline] = (6f, 8.25f), [KnownObject.Money] = (6f, 8.25f), [KnownObject.LifeImplant] = (6f, 8.25f),
            [KnownObject.StrengthImplant] = (6f, 8.25f), [KnownObject.SpeedImplant] = (6f, 8.25f), [KnownObject.AccuracyImplant] = (6f, 8.25f),
            [KnownObject.Flashlight] = (6f, 8.25f), [KnownObject.NightVision] = (6f, 8.25f), [KnownObject.Shotgun] = (6f, 7.59f),
            [KnownObject.GrenadeLauncher] = (6f, 7.59f), [KnownObject.Minigun] = (6f, 14.85f), [KnownObject.RocketLauncher] = (6f, 7.59f),
            [KnownObject.FreezeRifle] = (6f, 21.45f), [KnownObject.PlasmaRifle] = (6f, 21.45f), [KnownObject.FlameThrower] = (6f, 21.45f),
            [KnownObject.MagmaMinigun] = (6f, 21.45f), [KnownObject.Dynamite] = (6f, 8.25f), [KnownObject.ShotgunAmmo] = (6f, 8.25f),
            [KnownObject.GrenadeLauncherAmmo] = (6f, 8.25f), [KnownObject.MinigunAmmo] = (6f, 8.25f), [KnownObject.RocketLauncherAmmo] = (6f, 8.25f),
            [KnownObject.FreezeRifleAmmo] = (6f, 8.25f), [KnownObject.PlasmaRifleAmmo] = (6f, 8.25f), [KnownObject.FlameThrowerAmmo] = (6f, 8.25f),
            [KnownObject.MagmaMinigunAmmo] = (6f, 8.25f), [KnownObject.Container] = (160f, 29.7f), [KnownObject.Barrel] = (67f, 6.6000004f),
            [KnownObject.Cylinder] = (160f, 9.240001f), [KnownObject.Plant] = (4f, 9.900001f), [KnownObject.Crate] = (62f, 11.55f),
            [KnownObject.RadioactiveBarrel] = (67f, 9.240001f), [KnownObject.Truck] = (160f, 29.7f), [KnownObject.Container2] = (59f, 29.7f),
            [KnownObject.Container2Alt] = (7f, 29.7f), [KnownObject.StreetLamp] = (11f, 2.64f), [KnownObject.Windows] = (11f, 13.200001f),
            [KnownObject.Boards] = (11f, 13.200001f), [KnownObject.Books] = (11f, 13.200001f), [KnownObject.GymEquipment] = (11f, 13.200001f),
            [KnownObject.Toilet] = (11f, 13.200001f), [KnownObject.Telephone] = (11f, 6.6000004f), [KnownObject.RecordPlayer] = (11f, 6.6000004f),
            [KnownObject.TrashCan] = (11f, 6.6000004f), [KnownObject.Television] = (11f, 9.240001f)
        });
}
