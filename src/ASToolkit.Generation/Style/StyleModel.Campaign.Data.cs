using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

public sealed partial class StyleModel
{
    private static StyleModel CreateCampaign(ObjectTable objects) => new StyleModel(
        GenerationStyle.Campaign,
        new ObjectRelationTable(
            new Dictionary<DoorClearanceKey, float>
            {
                [new DoorClearanceKey(WallSet.Basement, BlockingClass.Solid)] = 28.284271f, [new DoorClearanceKey(WallSet.Basement, BlockingClass.Hittable)] = 42.941822f,
                [new DoorClearanceKey(WallSet.Concrete, BlockingClass.Solid)] = 82.0975f, [new DoorClearanceKey(WallSet.Concrete, BlockingClass.Hittable)] = 41.62932f
            },
            new Dictionary<SpacingKey, float>
            {
                [new SpacingKey(WallSet.Basement, KnownObject.Cabinet, KnownObject.Cabinet, false)] = 0.275f,
                [new SpacingKey(WallSet.Basement, KnownObject.Table, KnownObject.Chair, false)] = 0.4857143f,
                [new SpacingKey(WallSet.Basement, KnownObject.Shelves, KnownObject.Crate, false)] = 0.27272728f,
                [new SpacingKey(WallSet.Basement, KnownObject.Crate, KnownObject.Crate, false)] = 0.21428572f,
                [new SpacingKey(WallSet.Basement, KnownObject.ElectricPanel, KnownObject.WaterCylinder, false)] = 0.18965517f,
                [new SpacingKey(WallSet.Basement, KnownObject.ElectricPanel, KnownObject.Cabinet, false)] = 0.45f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Container, false)] = 0.30555555f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Cylinder, false)] = 0.3220339f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Barrel, true)] = 0.3f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Crate, false)] = 0.248f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Barrel, false)] = 0.25454545f,
                [new SpacingKey(WallSet.Basement, KnownObject.Barrel, KnownObject.Cabinet, false)] = 0.4f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cabinet, KnownObject.Crate, false)] = 0.34545454f,
                [new SpacingKey(WallSet.Basement, KnownObject.Shelves, KnownObject.ZDummy, false)] = 0.21666667f,
                [new SpacingKey(WallSet.Basement, KnownObject.Table, KnownObject.ComputerDead, true)] = 0.11111111f,
                [new SpacingKey(WallSet.Basement, KnownObject.ZDummy, KnownObject.ZDummy, false)] = 0.14285715f,
                [new SpacingKey(WallSet.Basement, KnownObject.Barrel, KnownObject.Cylinder, false)] = 0.33333334f,
                [new SpacingKey(WallSet.Basement, KnownObject.Barrel, KnownObject.Barrel, true)] = 0.375f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cylinder, KnownObject.Cylinder, false)] = 0.19642857f,
                [new SpacingKey(WallSet.Basement, KnownObject.TestTubes, KnownObject.TestTubes, true)] = 0.175f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cylinder, KnownObject.Crate, false)] = 0.3968254f,
                [new SpacingKey(WallSet.Basement, KnownObject.MonitorDead, KnownObject.TestTubes, true)] = 0.375f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Container2, false)] = 0.26666668f,
                [new SpacingKey(WallSet.Basement, KnownObject.Shelves, KnownObject.Container2Alt, false)] = 0.48181817f,
                [new SpacingKey(WallSet.Basement, KnownObject.Crate, KnownObject.Container2Alt, false)] = 0.224f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cylinder, KnownObject.Container2, false)] = 0.27118644f,
                [new SpacingKey(WallSet.Basement, KnownObject.Crate, KnownObject.Container2, false)] = 0.248f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container2, KnownObject.Container2Alt, false)] = 0.26666668f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Shelves, false)] = 0.36363637f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cylinder, KnownObject.Container2Alt, false)] = 0.29661018f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container, KnownObject.Container2Alt, false)] = 0.38333333f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container2Alt, KnownObject.Container2Alt, false)] = 0.25f,
                [new SpacingKey(WallSet.Basement, KnownObject.RadioactiveFlask, KnownObject.Container2Alt, false)] = 0.21186441f,
                [new SpacingKey(WallSet.Basement, KnownObject.RadioactiveBarrel, KnownObject.Container2Alt, false)] = 0.29661018f,
                [new SpacingKey(WallSet.Basement, KnownObject.Barrel, KnownObject.Container2, false)] = 0.48181817f,
                [new SpacingKey(WallSet.Basement, KnownObject.Barrel, KnownObject.Container2Alt, false)] = 0.26363635f,
                [new SpacingKey(WallSet.Basement, KnownObject.Cylinder, KnownObject.Shelves, false)] = 0.41666666f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container2, KnownObject.Container2, false)] = 0.35555556f,
                [new SpacingKey(WallSet.Basement, KnownObject.RadioactiveFlask, KnownObject.RadioactiveFlask, false)] = 0.4107143f,
                [new SpacingKey(WallSet.Basement, KnownObject.Crate, KnownObject.RadioactiveFlask, false)] = 0.42857143f,
                [new SpacingKey(WallSet.Basement, KnownObject.Crate, KnownObject.RadioactiveBarrel, false)] = 0.47619048f,
                [new SpacingKey(WallSet.Basement, KnownObject.BigComputer, KnownObject.BigComputer, false)] = 0.4875f,
                [new SpacingKey(WallSet.Basement, KnownObject.BigComputer, KnownObject.ElectricPanel, false)] = 0.44642857f,
                [new SpacingKey(WallSet.Basement, KnownObject.Container2Alt, KnownObject.Container2Alt, true)] = 0.37222221f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Crate, false)] = 0.256f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Container, false)] = 0.25f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container2, KnownObject.Container2Alt, false)] = 0.2611111f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container2Alt, KnownObject.Container2Alt, false)] = 0.2611111f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Container2Alt, false)] = 0.25555557f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.Container2Alt, false)] = 0.24f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Container2, false)] = 0.28333333f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.Container2, false)] = 0.248f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container2, KnownObject.Container2, false)] = 0.34444445f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cabinet, KnownObject.Cabinet, false)] = 0.3f,
                [new SpacingKey(WallSet.Concrete, KnownObject.BigComputer, KnownObject.BigComputer, false)] = 0.17857143f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Container2Alt, false)] = 0.27272728f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cylinder, KnownObject.Container2Alt, false)] = 0.2457627f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveBarrel, KnownObject.Container2Alt, false)] = 0.3983051f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cylinder, KnownObject.Cylinder, false)] = 0.19642857f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Cylinder, false)] = 0.1875f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Missile, KnownObject.Missile, false)] = 0.3392857f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.Crate, false)] = 0.24285714f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Barrel, false)] = 0.475f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Shelves, KnownObject.Crate, false)] = 0.38181818f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveBarrel, KnownObject.Container2, false)] = 0.38135594f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.RadioactiveBarrel, false)] = 0.3644068f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cylinder, KnownObject.Shelves, false)] = 0.47916666f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cabinet, KnownObject.Crate, false)] = 0.38181818f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Cylinder, false)] = 0.29661018f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container, KnownObject.Barrel, false)] = 0.3181818f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveBarrel, KnownObject.RadioactiveBarrel, false)] = 0.42857143f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cylinder, KnownObject.Crate, false)] = 0.26984128f,
                [new SpacingKey(WallSet.Concrete, KnownObject.TestTubes, KnownObject.TestTubes, true)] = 0.15f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container2Alt, KnownObject.Container2Alt, true)] = 0.16666667f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cabinet, KnownObject.Container2Alt, false)] = 0.4909091f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Crate, false)] = 0.3090909f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.RadioactiveBarrel, false)] = 0.2857143f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Container2Alt, KnownObject.ZDummy, false)] = 0.45762712f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.Container2Alt, true)] = 0.376f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Cylinder, KnownObject.Container2, false)] = 0.3898305f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Container2, false)] = 0.34545454f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveBarrel, KnownObject.Container2Alt, true)] = 0.33050847f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveFlask, KnownObject.RadioactiveFlask, true)] = 0.39285713f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveBarrel, KnownObject.RadioactiveFlask, true)] = 0.375f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.Crate, true)] = 0.25714287f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Barrel, KnownObject.Crate, true)] = 0.45454547f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Crate, KnownObject.RadioactiveBarrel, true)] = 0.4920635f,
                [new SpacingKey(WallSet.Concrete, KnownObject.MonitorDead, KnownObject.TestTubes, true)] = 0.425f,
                [new SpacingKey(WallSet.Concrete, KnownObject.Monitor, KnownObject.TestTubes, true)] = 0.475f,
                [new SpacingKey(WallSet.Concrete, KnownObject.RadioactiveFlask, KnownObject.RadioactiveFlask, false)] = 0.42857143f
            }),
        new Dictionary<WallSet, WallClearanceTable>
        {
            [WallSet.Basement] = new WallClearanceTable(
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.BloodPool] = (0.32678413f, 0.70178413f), [KnownObject.SmallBloodPool] = (0.003572464f, 0.41607094f),
                    [KnownObject.EmbeddedShadow] = (0.008928299f, 0.20356941f), [KnownObject.Barrel] = (0.20000076f, 0.2857132f),
                    [KnownObject.Shelves] = (0.35000038f, 0.4910698f), [KnownObject.Table] = (0.5398888f, 0.68392944f),
                    [KnownObject.Chair] = (0.014286041f, 0.88424414f), [KnownObject.ScatteredPaper] = (0.014286041f, 0.8857143f),
                    [KnownObject.WaterCylinder] = (0.5339298f, 0.5339298f), [KnownObject.Cabinet] = (0.22678566f, 0.28214264f),
                    [KnownObject.Crate] = (0.49696043f, 0.65714264f), [KnownObject.Transformer] = (0.6178551f, 0.6178551f),
                    [KnownObject.SoldierCorpse] = (0.7035713f, 0.7142868f), [KnownObject.ScientistCorpse] = (0.93392754f, 1.3571453f),
                    [KnownObject.Container2Alt] = (0.57678604f, 0.7017851f), [KnownObject.LargeBloodPool] = (0.99464417f, 0.99464417f),
                    [KnownObject.ElectricPanel] = (0.39285278f, 0.39285278f), [KnownObject.Container] = (0.4910698f, 0.61071396f),
                    [KnownObject.Cylinder] = (0.48571396f, 0.54999924f), [KnownObject.Plant] = (0.61428833f, 0.61428833f),
                    [KnownObject.ExperimentFlasks] = (0.7964287f, 0.7964287f), [KnownObject.BrokenKeypad] = (0.18928528f, 0.19464493f),
                    [KnownObject.RadioactiveFlask] = (0.617857f, 0.617857f), [KnownObject.Truck] = (1.3321419f, 1.3321419f),
                    [KnownObject.ZDummy] = (0.35535812f, 0.85178566f), [KnownObject.Boss1Death] = (1.0428572f, 1.0428572f),
                    [KnownObject.LyingGibs] = (1.1839294f, 1.1839294f), [KnownObject.RadioactiveBarrel] = (0.7410698f, 0.7410698f),
                    [KnownObject.Container2] = (0.8571434f, 0.8571434f), [KnownObject.BigComputer] = (0.1964302f, 0.20357132f),
                    [KnownObject.BioContainer] = (1.826786f, 1.826786f), [KnownObject.LyingRockDebris] = (0.58392906f, 1.2017899f)
                },
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.BigComputer] = (6f, 13.200001f), [KnownObject.ElectricPanel] = (73f, 13.200001f), [KnownObject.GreenArmor] = (24f, 8.25f),
                    [KnownObject.YellowArmor] = (24f, 8.25f), [KnownObject.RedArmor] = (24f, 8.25f), [KnownObject.Invulnerability] = (24f, 8.25f),
                    [KnownObject.Health] = (24f, 9.900001f), [KnownObject.BigHealth] = (24f, 9.900001f), [KnownObject.MegaHealth] = (24f, 9.900001f),
                    [KnownObject.Medkit] = (24f, 8.25f), [KnownObject.Drone] = (24f, 8.25f), [KnownObject.SpeedUp] = (24f, 8.25f),
                    [KnownObject.SlowDown] = (24f, 8.25f), [KnownObject.FreezeMonsters] = (24f, 8.25f), [KnownObject.ExtraLife] = (24f, 8.25f),
                    [KnownObject.Bomb] = (24f, 8.25f), [KnownObject.SecondBomb] = (24f, 8.25f), [KnownObject.Adrenaline] = (24f, 8.25f),
                    [KnownObject.Money] = (24f, 8.25f), [KnownObject.LifeImplant] = (24f, 8.25f), [KnownObject.StrengthImplant] = (24f, 8.25f),
                    [KnownObject.SpeedImplant] = (24f, 8.25f), [KnownObject.AccuracyImplant] = (24f, 8.25f), [KnownObject.Flashlight] = (24f, 8.25f),
                    [KnownObject.NightVision] = (24f, 8.25f), [KnownObject.Shotgun] = (24f, 7.59f), [KnownObject.GrenadeLauncher] = (24f, 7.59f),
                    [KnownObject.Minigun] = (24f, 14.85f), [KnownObject.RocketLauncher] = (24f, 7.59f), [KnownObject.FreezeRifle] = (24f, 21.45f),
                    [KnownObject.PlasmaRifle] = (24f, 21.45f), [KnownObject.FlameThrower] = (24f, 21.45f), [KnownObject.MagmaMinigun] = (24f, 21.45f),
                    [KnownObject.Dynamite] = (24f, 8.25f), [KnownObject.ShotgunAmmo] = (24f, 8.25f), [KnownObject.GrenadeLauncherAmmo] = (24f, 8.25f),
                    [KnownObject.MinigunAmmo] = (24f, 8.25f), [KnownObject.RocketLauncherAmmo] = (24f, 8.25f), [KnownObject.FreezeRifleAmmo] = (24f, 8.25f),
                    [KnownObject.PlasmaRifleAmmo] = (24f, 8.25f), [KnownObject.FlameThrowerAmmo] = (24f, 8.25f), [KnownObject.MagmaMinigunAmmo] = (24f, 8.25f),
                    [KnownObject.Container] = (7f, 29.7f), [KnownObject.Barrel] = (7f, 6.6000004f), [KnownObject.Cylinder] = (33f, 9.240001f),
                    [KnownObject.Shelves] = (15f, 6.6000004f), [KnownObject.Table] = (25f, 6.6000004f), [KnownObject.Chair] = (3f, 4.9500003f),
                    [KnownObject.WaterCylinder] = (126f, 9.900001f), [KnownObject.Cabinet] = (9f, 6.6000004f), [KnownObject.ExperimentFlasks] = (74f, 6.6000004f),
                    [KnownObject.Crate] = (45f, 11.55f), [KnownObject.TestTubes] = (74f, 6.6000004f), [KnownObject.LabEquipment] = (74f, 6.6000004f),
                    [KnownObject.Transformer] = (44f, 13.200001f), [KnownObject.RadioactiveBarrel] = (42f, 9.240001f),
                    [KnownObject.RadioactiveFlask] = (150f, 9.240001f), [KnownObject.Container2] = (28f, 29.7f), [KnownObject.Container2Alt] = (12f, 29.7f),
                    [KnownObject.BioContainer] = (140f, 29.7f), [KnownObject.PetrolGenerator] = (44f, 9.240001f), [KnownObject.NewChair] = (3f, 4.9500003f)
                }),
            [WallSet.Concrete] = new WallClearanceTable(
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.BloodPool] = (0.4201393f, 1.0298615f), [KnownObject.SmallBloodPool] = (0.004512787f, 0.7829857f),
                    [KnownObject.BigComputer] = (0.057289124f, 0.057289124f), [KnownObject.EmbeddedShadow] = (0.21215439f, 0.31180573f),
                    [KnownObject.Container] = (0.6399307f, 0.7364578f), [KnownObject.Barrel] = (0.3538189f, 0.4569435f),
                    [KnownObject.Cylinder] = (0.27708435f, 0.28541565f), [KnownObject.Shelves] = (0.32743073f, 0.36736298f),
                    [KnownObject.Table] = (0.40486145f, 0.41388702f), [KnownObject.Chair] = (0.63020825f, 0.99409485f),
                    [KnownObject.ScatteredPaper] = (0.9642353f, 0.9642353f), [KnownObject.Cabinet] = (0.2600708f, 0.3114586f),
                    [KnownObject.Crate] = (0.3777771f, 0.4263916f), [KnownObject.Transformer] = (0.36701202f, 0.36701202f),
                    [KnownObject.SoldierCorpse] = (0.4642372f, 0.46909714f), [KnownObject.ScientistCorpse] = (1.3003464f, 1.3052082f),
                    [KnownObject.RadioactiveBarrel] = (0.40138912f, 0.4364624f), [KnownObject.Missile] = (0.44270897f, 0.44270897f),
                    [KnownObject.Truck] = (0.7854166f, 0.7854166f), [KnownObject.Container2] = (0.73472214f, 0.7434025f),
                    [KnownObject.Container2Alt] = (0.6847229f, 0.7538185f), [KnownObject.ExperimentFlasks] = (0.2729149f, 0.2729149f),
                    [KnownObject.ZDummy] = (0.8232641f, 0.9156265f), [KnownObject.RadioactiveFlask] = (0.44097137f, 0.44097137f),
                    [KnownObject.BioContainer] = (0.91319275f, 0.91319275f), [KnownObject.LargeBloodPool] = (1.9625015f, 1.9625015f)
                },
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.BigComputer] = (1f, 13.200001f), [KnownObject.DynamiteSite] = (160f, 4.9500003f), [KnownObject.GreenArmor] = (100f, 8.25f),
                    [KnownObject.YellowArmor] = (100f, 8.25f), [KnownObject.RedArmor] = (100f, 8.25f), [KnownObject.Invulnerability] = (100f, 8.25f),
                    [KnownObject.Health] = (100f, 9.900001f), [KnownObject.BigHealth] = (100f, 9.900001f), [KnownObject.MegaHealth] = (100f, 9.900001f),
                    [KnownObject.Medkit] = (100f, 8.25f), [KnownObject.Drone] = (100f, 8.25f), [KnownObject.SpeedUp] = (100f, 8.25f),
                    [KnownObject.SlowDown] = (100f, 8.25f), [KnownObject.FreezeMonsters] = (100f, 8.25f), [KnownObject.ExtraLife] = (100f, 8.25f),
                    [KnownObject.Bomb] = (100f, 8.25f), [KnownObject.SecondBomb] = (100f, 8.25f), [KnownObject.Adrenaline] = (100f, 8.25f),
                    [KnownObject.Money] = (100f, 8.25f), [KnownObject.LifeImplant] = (100f, 8.25f), [KnownObject.StrengthImplant] = (100f, 8.25f),
                    [KnownObject.SpeedImplant] = (100f, 8.25f), [KnownObject.AccuracyImplant] = (100f, 8.25f), [KnownObject.Flashlight] = (100f, 8.25f),
                    [KnownObject.NightVision] = (100f, 8.25f), [KnownObject.Shotgun] = (100f, 7.59f), [KnownObject.GrenadeLauncher] = (100f, 7.59f),
                    [KnownObject.Minigun] = (100f, 14.85f), [KnownObject.RocketLauncher] = (100f, 7.59f), [KnownObject.FreezeRifle] = (100f, 21.45f),
                    [KnownObject.PlasmaRifle] = (100f, 21.45f), [KnownObject.FlameThrower] = (100f, 21.45f), [KnownObject.MagmaMinigun] = (100f, 21.45f),
                    [KnownObject.Dynamite] = (100f, 8.25f), [KnownObject.ShotgunAmmo] = (100f, 8.25f), [KnownObject.GrenadeLauncherAmmo] = (100f, 8.25f),
                    [KnownObject.MinigunAmmo] = (100f, 8.25f), [KnownObject.RocketLauncherAmmo] = (100f, 8.25f), [KnownObject.FreezeRifleAmmo] = (100f, 8.25f),
                    [KnownObject.PlasmaRifleAmmo] = (100f, 8.25f), [KnownObject.FlameThrowerAmmo] = (100f, 8.25f), [KnownObject.MagmaMinigunAmmo] = (100f, 8.25f),
                    [KnownObject.Container] = (37f, 29.7f), [KnownObject.Barrel] = (48f, 6.6000004f), [KnownObject.Cylinder] = (74f, 9.240001f),
                    [KnownObject.Shelves] = (52f, 6.6000004f), [KnownObject.Table] = (65f, 6.6000004f), [KnownObject.Chair] = (115f, 4.9500003f),
                    [KnownObject.Cabinet] = (39f, 6.6000004f), [KnownObject.ExperimentFlasks] = (81f, 6.6000004f), [KnownObject.Crate] = (37f, 11.55f),
                    [KnownObject.TestTubes] = (74f, 6.6000004f), [KnownObject.LabEquipment] = (74f, 6.6000004f),
                    [KnownObject.RadioactiveBarrel] = (57f, 9.240001f), [KnownObject.RadioactiveFlask] = (74f, 9.240001f),
                    [KnownObject.Missile] = (160f, 9.240001f), [KnownObject.Truck] = (87f, 29.7f), [KnownObject.Container2] = (56f, 29.7f),
                    [KnownObject.Container2Alt] = (33f, 29.7f), [KnownObject.BioContainer] = (70f, 29.7f), [KnownObject.NewChair] = (115f, 4.9500003f)
                }),
            [WallSet.Outdoor] = new WallClearanceTable(
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.EmbeddedShadow] = (0.5625f, 0.61428547f), [KnownObject.Container] = (4.47287f, 4.47287f),
                    [KnownObject.Barrel] = (0.65357137f, 0.65357137f), [KnownObject.Cylinder] = (0.80178547f, 0.80178547f),
                    [KnownObject.Crate] = (0.07508543f, 0.07508543f), [KnownObject.BrokenKeypad] = (0.1875f, 0.1875f),
                    [KnownObject.Container2Alt] = (1.1482143f, 1.1482143f), [KnownObject.StreetLamp] = (1.923214f, 1.923214f)
                },
                new Dictionary<KnownObject, (float, float)>
                {
                    [KnownObject.Barrel] = (160f, 6.6000004f), [KnownObject.Crate] = (160f, 11.55f), [KnownObject.RadioactiveBarrel] = (160f, 9.240001f),
                    [KnownObject.StreetLamp] = (160f, 2.64f), [KnownObject.Windows] = (160f, 13.200001f), [KnownObject.Boards] = (160f, 13.200001f),
                    [KnownObject.Books] = (160f, 13.200001f), [KnownObject.GymEquipment] = (160f, 13.200001f), [KnownObject.Toilet] = (160f, 13.200001f),
                    [KnownObject.Telephone] = (160f, 6.6000004f), [KnownObject.RecordPlayer] = (160f, 6.6000004f), [KnownObject.TrashCan] = (160f, 6.6000004f),
                    [KnownObject.Television] = (160f, 9.240001f)
                })
        },
        new Dictionary<WallSet, DirectionTable>
        {
            [WallSet.Basement] = new DirectionTable(
                objects,
                new Dictionary<WallSideKey, ReadOnlyMemory<byte>>
                {
                    [new WallSideKey(KnownObject.BloodPool, WallSides.UpperBack)] = new byte[]{ 0, 0, 0, 0, 0, 0, 102, 113, 197, 46, 174, 183, 0, 18, 64 },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.UpperSlash)] = new byte[]
                    {
                        33, 167, 26, 39, 22, 75, 16, 248, 74, 1, 164, 213, 121, 218, 137, 253, 94, 23, 134, 179, 193, 95, 189, 99, 142, 15, 215, 149, 104, 199, 134,
                        173, 55, 213, 238, 75, 91, 189, 116, 38, 84, 139, 34, 244, 153, 157, 90, 30, 171, 153, 145, 101, 184, 89, 173, 176, 34, 163, 61, 91, 63, 6,
                        72, 115, 88, 26, 36, 249, 152, 252, 153, 255, 45, 14, 165, 97, 94, 2, 36, 57, 202, 121, 105, 141, 176, 229, 102, 112, 138, 40, 7, 207, 180,
                        124, 152, 229, 109, 81, 64, 244, 50, 243, 190, 208, 118, 28, 145, 168, 216, 175, 28, 199, 150, 55
                    },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.UpperBack)] = new byte[]
                    {
                        150, 152, 144, 54, 35, 175, 150, 253, 15, 51, 213, 185, 231, 92, 3, 160, 72, 130, 197, 6, 182, 125, 45, 163, 60, 117, 60, 78, 176, 206, 49,
                        32, 172, 0, 37, 47, 44, 182, 2, 80, 127, 102, 157, 203, 166, 146, 169, 243, 39, 58, 84, 8, 220, 250, 207, 15, 201, 5, 96, 123, 148, 145, 87,
                        130, 174, 62, 28, 91, 30, 64, 121, 24, 8, 1, 194, 146, 162, 210, 120, 39, 130, 160, 138, 182, 65, 18, 77, 99, 101, 170, 180, 19, 10, 40, 74,
                        47, 91, 168, 232, 167, 12, 142, 167, 145, 86, 174, 167, 96, 140, 156, 87, 211, 62, 209, 166, 29, 195, 159, 233, 249, 187, 17, 21, 44, 139, 73,
                        29, 41, 253, 73, 168, 4, 29, 31, 69, 98, 178, 175, 177, 39, 149, 229, 19, 119, 197, 134, 13, 160, 73, 160, 212, 94, 32, 219, 80, 173, 22, 170,
                        160, 200, 155, 121, 26, 25, 23, 213, 219, 205, 58, 64, 147, 89, 243, 159, 124, 171, 136, 92, 157, 55, 237, 79, 248, 155, 7, 21, 19, 210, 2,
                        218, 132, 103, 201, 232, 242, 92, 153, 189, 111, 83, 82, 79, 226, 13, 128, 42, 172, 13, 221, 181, 230, 207, 142, 60, 141, 130, 155, 207, 240,
                        136, 108, 236, 24, 93, 156, 215, 80, 143, 110, 139, 246, 100, 79, 33, 238, 100, 190, 255, 2, 127, 254, 177, 36, 239, 85, 82, 233, 9, 66, 204,
                        249, 214, 145, 6, 234, 213, 145, 200, 147, 239, 47, 200, 108, 70, 226, 242, 1, 112, 225, 230, 106, 30, 96, 124, 225, 168, 34, 160, 45, 100,
                        82, 194, 118, 30, 36, 154, 52, 200, 197, 227, 83, 15, 133, 73, 55, 253, 56, 214, 140, 143, 90, 193, 181, 216, 207, 62, 84, 248, 234, 38, 49,
                        153, 159, 82, 207, 147, 159, 71, 152, 98, 171, 235, 158, 236, 113, 150, 85, 59, 245, 107, 127, 125, 120, 160, 89, 161, 226, 222, 53, 245, 47,
                        5, 15, 16, 58, 66, 71, 76, 77, 83, 113, 117, 118, 122, 140, 143, 168, 176, 185, 223, 239, 251, 255, 21, 9, 196, 221, 3, 95, 53, 76, 109, 193,
                        59, 12, 252, 143, 71, 194, 196, 151, 55, 203, 52, 67, 49, 22, 187, 29, 94, 45, 57, 96, 148, 200, 60, 191, 52, 188, 150, 197, 221, 158, 157,
                        228, 6, 101, 128, 80, 77, 13, 134, 130, 213, 111, 110, 124, 23, 126
                    },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.LowerSlash)] = new byte[]
                    {
                        161, 156, 99, 141, 219, 156, 186, 118, 31, 53, 224, 134, 28, 208, 31, 253, 248, 197, 94, 25, 142, 94, 219, 129, 193, 6, 104, 16, 5, 159, 33,
                        32, 54
                    },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.LowerBack)] = new byte[]
                    {
                        76, 22, 110, 193, 103, 202, 197, 227, 68, 76, 39, 29, 46, 98, 126, 98, 52, 203, 233, 171, 212, 108, 112, 66, 132, 73, 195, 91, 38, 56, 33, 35,
                        66, 98, 22, 53
                    },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.UpperSlash)] = new byte[]
                    {
                        128, 128, 128, 128, 128, 192, 128, 128, 192, 128, 128, 0, 0, 128, 128, 128, 128, 0, 0, 0, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 222,
                        111, 205, 10, 21, 22, 146, 91, 0, 0, 0, 0, 0, 0, 0, 213, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 213, 213, 213, 3, 6, 213, 109, 226, 28,
                        225, 52, 26, 39, 87, 0, 0, 213, 213, 213, 213, 42, 42, 42, 42, 42, 42, 42, 0, 0, 128, 254, 201, 130, 248, 128, 68, 128, 128, 128, 135, 220,
                        101, 128, 7, 77, 128, 61, 128, 127, 128, 128, 209, 128, 253, 50, 42, 6, 42, 42, 235, 42, 42, 42, 42, 42, 42, 42, 42, 42, 42, 0, 42, 42, 42,
                        42, 42, 42, 42, 42, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 122, 128, 164, 2, 173, 187, 128, 128, 128, 128, 250, 22, 128, 128, 128,
                        128, 23, 21, 136, 128, 21, 21, 0, 64, 0, 128, 128, 80, 80, 192, 80, 192, 192, 192, 192, 80, 80, 128, 128, 128, 170, 80, 170, 80, 170, 80, 80,
                        80, 80, 80, 0, 170, 170, 170, 170, 170, 170, 170, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 21, 154, 252, 205, 104, 204, 245, 248,
                        234, 89, 106, 234, 54, 40, 20, 140, 109, 121, 24, 0, 0, 13, 176, 0, 121, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 0, 0, 0, 0, 0,
                        128, 128, 128, 128, 128, 128, 128, 128, 64, 64, 0, 0, 0, 0, 128, 128, 0, 0, 0, 128, 0, 64, 64, 64, 128, 128, 128, 128, 0, 109, 128, 128, 128,
                        128, 128, 128, 232, 128, 128, 213, 213, 213, 213, 213, 213, 158, 59, 213, 213, 213
                    },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.UpperBack)] = new byte[]
                    {
                        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128, 0, 32, 32,
                        32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 7, 111, 6, 226, 191, 21, 138, 228, 173, 0, 213, 213, 0, 0,
                        213, 0, 0, 0, 0, 0, 0, 0, 0, 26, 213, 136, 213, 213, 213, 213, 213, 42, 128, 128, 128, 128, 128, 128, 223, 128, 128, 215, 82, 128, 27, 216,
                        15, 36, 168, 170, 60, 204, 250, 237, 79, 205, 180, 42, 42, 42, 42, 42, 0, 42, 42, 0, 0, 42, 0, 0, 0, 0, 42, 0, 42, 42, 42, 42, 42, 42, 128,
                        42, 42, 42, 42, 128, 65, 116, 7, 254, 222, 118, 38, 221, 62, 35, 9, 128, 128, 128, 100, 195, 128, 128, 128, 98, 110, 126, 213, 156, 56, 21, 0,
                        0, 21, 0, 0, 0, 0, 21, 0, 21, 128, 21, 21, 21, 21, 128, 128, 21, 21, 21, 21, 21, 64, 64, 64, 64, 64, 64, 0, 0, 0, 0, 0, 128, 128, 128, 128,
                        128, 128, 128, 128, 128, 128, 128, 128, 80, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 80, 192, 192, 192, 192, 128, 128, 192, 141,
                        213, 170, 103, 192, 192, 192, 104, 55, 242, 192, 171, 80, 169, 97, 17, 170, 170, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 72, 238,
                        173, 155, 82, 187, 89, 8, 16, 15, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 0, 0, 0, 0,
                        128, 128, 128, 128, 0, 0, 0, 0, 0, 64, 64, 64, 64, 64, 64, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 0, 0, 128, 128,
                        64, 0, 0, 0, 0, 0, 0, 109, 109, 109, 109, 109, 109, 109, 109, 186, 128, 177, 60, 129, 236, 241, 109, 109, 128, 109, 109, 213, 213, 213, 213,
                        213, 213, 213, 213, 213, 213, 213, 235, 62, 41, 213, 213, 213, 213, 213, 213, 213, 213
                    },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.LowerSlash)] = new byte[]
                    {
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        128, 128, 128, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 102, 233, 120, 57, 246, 27, 133, 192, 13, 129, 96, 50, 26, 197, 119, 88, 39, 200,
                        214, 203, 132, 206, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 0, 0, 64, 128, 128, 128, 128, 128, 128,
                        128, 128, 128, 128, 170, 170, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 42, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64, 64,
                        239, 221, 103, 221, 69, 50, 65, 252, 128, 0, 0, 0, 0, 0, 0, 0, 0, 229, 202, 237, 87, 154, 225, 15, 54, 223, 225, 50, 110, 20, 144, 80, 15,
                        230, 225, 174, 125, 186, 145, 95, 38, 253, 147, 150
                    },
                    [new WallSideKey(KnownObject.Barrel, WallSides.UpperBack)] = new byte[]{ 51, 204, 153, 0, 51, 102, 204, 204, 0, 153, 22, 59, 13, 0, 153 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.UpperSlash)] = new byte[]{ 0, 204, 0, 85, 0, 251, 192, 192, 0, 51, 204, 0, 102, 51, 51, 0, 153, 204, 21, 85, 0, 204 },
                    [new WallSideKey(KnownObject.Shelves, WallSides.UpperBack)] = new byte[]
                    {
                        51, 51, 51, 51, 51, 51, 42, 42, 51, 64, 64, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51
                    },
                    [new WallSideKey(KnownObject.Shelves, WallSides.UpperSlash)] = new byte[]
                    {
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 21, 21, 0, 21, 51, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Shelves, WallSides.LowerSlash)] = new byte[]
                    {
                        0, 0, 0, 0, 0, 51, 51, 0, 0, 0, 153, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 21, 21, 0, 0, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Shelves, WallSides.LowerBack)] = new byte[]{ 51, 51, 51, 51, 51, 51, 0, 51, 51, 51, 51, 51, 51, 51, 51, 170, 51, 51, 51, 204 },
                    [new WallSideKey(KnownObject.Table, WallSides.UpperBack)] = new byte[]
                    {
                        21, 106, 21, 213, 192, 106, 106, 21, 21, 106, 106, 21, 21, 21, 21, 21, 21, 21, 106, 21, 21, 106, 192, 21, 21, 106, 192, 192, 234, 51, 21, 21,
                        21, 21, 106, 106, 106, 106, 106, 21, 21, 21, 21, 21, 21
                    },
                    [new WallSideKey(KnownObject.Table, WallSides.UpperSlash)] = new byte[]
                    {
                        85, 149, 0, 85, 85, 85, 85, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 85, 85, 149, 85, 85, 170, 85, 170, 170, 192, 21, 85, 85, 85, 0, 85, 0, 0, 0, 85, 85,
                        85, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Table, WallSides.LowerSlash)] = new byte[]{ 192, 42, 42, 42, 51, 42, 42, 213, 213, 128, 170, 106, 128, 42, 42, 42, 128, 42, 42, 42 },
                    [new WallSideKey(KnownObject.Table, WallSides.LowerBack)] = new byte[]{ 192, 64, 64, 64, 64, 42, 64, 149, 149, 64, 64, 21, 64, 64, 64, 64, 64 },
                    [new WallSideKey(KnownObject.Monitor, WallSides.UpperBack)] = new byte[]{ 64, 42, 64, 64, 64, 192 },
                    [new WallSideKey(KnownObject.MonitorDead, WallSides.UpperBack)] = new byte[]{ 192, 42, 42, 192, 64, 64, 64, 64, 64, 64, 64, 64 },
                    [new WallSideKey(KnownObject.MonitorDead, WallSides.UpperSlash)] = new byte[]{ 0, 0, 128, 128, 0, 0, 0, 21, 0, 0 },
                    [new WallSideKey(KnownObject.Chair, WallSides.UpperSlash)] = new byte[]
                    {
                        85, 128, 192, 128, 128, 0, 64, 85, 213, 21, 42, 85, 42, 234, 170, 21, 213, 85, 0, 128, 128, 213, 42, 0, 42, 42
                    },
                    [new WallSideKey(KnownObject.Chair, WallSides.UpperBack)] = new byte[]
                    {
                        170, 192, 85, 170, 85, 170, 128, 85, 85, 0, 42, 85, 170, 213, 85, 85, 42, 42, 128, 21, 85, 42, 96, 170, 213, 42, 0
                    },
                    [new WallSideKey(KnownObject.Chair, WallSides.LowerBack)] = new byte[]{ 128, 170, 170, 128, 170, 192, 213, 42, 213, 128, 213, 85, 213, 128, 149, 42, 42, 85, 170, 213, 85 },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.UpperSlash)] = new byte[]
                    {
                        192, 192, 192, 91, 213, 64, 0, 192, 192, 192, 32, 192, 0, 64, 64, 192, 192, 192, 192, 192, 224, 192, 192
                    },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.UpperBack)] = new byte[]
                    {
                        192, 192, 192, 192, 210, 75, 200, 138, 192, 192, 192, 192, 0, 128, 192, 64, 192, 192, 128, 192, 192, 64, 175
                    },
                    [new WallSideKey(KnownObject.WaterCylinder, WallSides.UpperSlash)] = new byte[]{ 128, 128, 170, 96, 96 },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.UpperSlash)] = new byte[]
                    {
                        192, 192, 149, 64, 64, 21, 192, 192, 192, 21, 192, 192, 192, 192, 192, 106, 192, 192, 192, 21, 64, 192, 64, 21, 64, 64, 192, 192, 192, 192,
                        192, 192, 192, 170, 21, 106, 192, 106, 192, 192, 21, 192, 32, 21, 192, 192, 21, 64, 64, 64, 64, 106, 21, 21, 21, 21, 21, 21, 192, 192, 21, 21,
                        21, 21
                    },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.UpperBack)] = new byte[]
                    {
                        0, 170, 170, 0, 0, 170, 170, 170, 0, 42, 0, 0, 0, 0, 0, 85, 170, 170, 170, 170, 170, 170, 42, 42, 128, 42, 42, 42, 170, 170, 170, 170, 170,
                        170, 85, 170, 170, 170, 170, 170, 170, 170, 170, 85, 0, 0, 0, 0, 85, 0, 192, 0, 0, 0, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.LowerBack)] = new byte[]{ 0, 0, 42, 21, 64, 0 },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.LowerSlash)] = new byte[]{ 21, 64, 64, 64, 21, 21, 64, 170, 0 },
                    [new WallSideKey(KnownObject.Crate, WallSides.UpperSlash)] = new byte[]
                    {
                        85, 0, 128, 128, 0, 42, 85, 128, 128, 85, 85, 128, 85, 0, 170, 0, 85, 85, 128, 0, 128, 0, 42, 0, 213, 0, 0, 128, 42, 128, 85, 0, 170, 0, 0,
                        85, 0, 85, 0, 85, 128, 42, 0
                    },
                    [new WallSideKey(KnownObject.Crate, WallSides.UpperBack)] = new byte[]
                    {
                        213, 0, 0, 0, 85, 0, 128, 0, 42, 0, 42, 128, 85, 213, 0, 0, 0, 0, 42, 42, 128, 0, 0, 42, 0, 128, 42, 85, 128, 213, 0, 0, 0, 0, 197, 0, 128,
                        42, 0, 204, 0, 85
                    },
                    [new WallSideKey(KnownObject.Crate, WallSides.LowerSlash)] = new byte[]{ 0, 170, 42, 128, 170 },
                    [new WallSideKey(KnownObject.Crate, WallSides.LowerBack)] = new byte[]{ 128, 213, 128, 0, 128, 0 },
                    [new WallSideKey(KnownObject.Transformer, WallSides.UpperSlash)] = new byte[]{ 0, 0, 228, 128 },
                    [new WallSideKey(KnownObject.SoldierCorpse, WallSides.UpperSlash)] = new byte[]{ 0, 0, 16, 128 },
                    [new WallSideKey(KnownObject.ScientistCorpse, WallSides.UpperBack)] = new byte[]{ 128, 128, 128, 128, 42, 64, 128, 0 },
                    [new WallSideKey(KnownObject.LargeBloodPool, WallSides.UpperBack)] = new byte[]{ 96, 208 },
                    [new WallSideKey(KnownObject.BloodPool, WallSides.LowerSlash)] = new byte[]{ 91 },
                    [new WallSideKey(KnownObject.BloodPool, WallSides.UpperSlash)] = new byte[]{ 240, 185, 230, 81, 178 },
                    [new WallSideKey(KnownObject.BloodPool, WallSides.LowerBack)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.ElectricPanel, WallSides.UpperSlash)] = new byte[]{ 128, 128, 128, 128, 128, 128, 128 },
                    [new WallSideKey(KnownObject.ElectricPanel, WallSides.UpperBack)] = new byte[]{ 0, 0, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.LowerBack)] = new byte[]
                    {
                        14, 45, 117, 152, 41, 55, 46, 88, 200, 150, 88, 222, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 118, 154, 53, 166, 10, 192, 114, 194,
                        70, 226, 63, 16, 242, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 229, 4, 182, 161, 255, 68, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128,
                        128, 128, 128, 128, 128, 128, 128, 170, 128, 128, 128, 128, 128, 128, 128, 128, 128, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 64, 64,
                        64, 64, 64, 64, 64, 64, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
                        128, 128, 0, 0, 0, 0, 0, 0, 0, 0, 64, 64, 64, 64, 64, 64, 64
                    },
                    [new WallSideKey(KnownObject.Container, WallSides.UpperBack)] = new byte[]{ 0, 0, 0, 96, 0, 0, 85, 170, 85, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Container, WallSides.UpperSlash)] = new byte[]{ 85, 0, 85, 0, 0 },
                    [new WallSideKey(KnownObject.Container, WallSides.LowerSlash)] = new byte[]{ 0, 85, 85, 30, 85, 0, 85 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.LowerSlash)] = new byte[]{ 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.LowerBack)] = new byte[]{ 186, 233, 225, 252, 33, 102, 0 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.UpperSlash)] = new byte[]{ 42, 85, 42, 85, 42, 85, 51, 85, 170, 204, 170, 85, 85, 170, 0, 128, 170 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.LowerSlash)] = new byte[]{ 128, 128, 153 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.UpperBack)] = new byte[]{ 42, 0, 213, 170, 0, 213, 0, 128, 128, 0, 42, 128 },
                    [new WallSideKey(KnownObject.Monitor, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0, 21, 21, 0 },
                    [new WallSideKey(KnownObject.Chair, WallSides.LowerSlash)] = new byte[]{ 128, 170, 85, 42, 85, 0, 85, 213, 213, 42 },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.LowerSlash)] = new byte[]{ 192, 0 },
                    [new WallSideKey(KnownObject.WaterCylinder, WallSides.UpperBack)] = new byte[]{ 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Plant, WallSides.UpperSlash)] = new byte[]{ 192, 64 },
                    [new WallSideKey(KnownObject.Plant, WallSides.UpperBack)] = new byte[]{ 96, 128 },
                    [new WallSideKey(KnownObject.ExperimentFlasks, WallSides.UpperBack)] = new byte[]{ 0, 0 },
                    [new WallSideKey(KnownObject.BrokenKeypad, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0, 0, 0, 0, 0, 204, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.BrokenKeypad, WallSides.UpperBack)] = new byte[]{ 128, 106, 106, 128, 128, 128, 128, 64, 128, 128, 128, 128 },
                    [new WallSideKey(KnownObject.Transformer, WallSides.UpperBack)] = new byte[]{ 215, 128, 128 },
                    [new WallSideKey(KnownObject.SoldierCorpse, WallSides.UpperBack)] = new byte[]{ 64, 64, 64, 64, 64, 64 },
                    [new WallSideKey(KnownObject.RadioactiveFlask, WallSides.UpperSlash)] = new byte[]{ 213, 213, 213, 128, 128, 128, 128 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.LowerSlash)] = new byte[]{ 0, 0 },
                    [new WallSideKey(KnownObject.Boss1Death, WallSides.UpperBack)] = new byte[]{ 176 },
                    [new WallSideKey(KnownObject.LyingGibs, WallSides.UpperBack)] = new byte[]{ 100 },
                    [new WallSideKey(KnownObject.Container, WallSides.LowerBack)] = new byte[]{ 0, 170, 64, 0, 0, 0, 0, 85 },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.LowerBack)] = new byte[]{ 192, 192 },
                    [new WallSideKey(KnownObject.Transformer, WallSides.LowerSlash)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.ScientistCorpse, WallSides.LowerBack)] = new byte[]{ 85 },
                    [new WallSideKey(KnownObject.RadioactiveFlask, WallSides.UpperBack)] = new byte[]{ 128, 128, 54, 54, 54 },
                    [new WallSideKey(KnownObject.Truck, WallSides.UpperBack)] = new byte[]{ 42 },
                    [new WallSideKey(KnownObject.Container2, WallSides.UpperSlash)] = new byte[]{ 0, 0 },
                    [new WallSideKey(KnownObject.Container2, WallSides.LowerBack)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.Container2, WallSides.UpperBack)] = new byte[]{ 85, 0, 0, 85, 0, 85 },
                    [new WallSideKey(KnownObject.Container2, WallSides.LowerSlash)] = new byte[]{ 0 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.UpperSlash)] = new byte[]{ 0, 85, 0, 0, 0, 85, 85, 0, 85, 0, 170, 0, 80, 0, 170 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.UpperBack)] = new byte[]{ 85, 85, 0, 85, 0, 170, 0, 64, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.LowerSlash)] = new byte[]{ 85, 85, 85, 0, 0, 0, 0, 85, 0, 85, 0, 85, 85, 0 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.LowerBack)] = new byte[]{ 0, 85, 85, 0, 0, 85, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.UpperBack)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.LowerBack)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.UpperBack)] = new byte[]
                    {
                        73, 109, 109, 109, 109, 109, 109, 0, 109, 109, 109, 109, 109, 0, 36, 0, 73, 73, 109, 109, 109, 109, 73, 109, 73, 73, 73, 109, 109, 109, 73
                    },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.UpperSlash)] = new byte[]{ 128, 128, 128, 128, 128, 128, 0 },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.LowerSlash)] = new byte[]{ 91, 91, 73 },
                    [new WallSideKey(KnownObject.ScientistCorpse, WallSides.UpperSlash)] = new byte[]{ 0, 192 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.UpperBack)] = new byte[]{ 54 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.LowerSlash)] = new byte[]{ 54, 54, 54 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.LowerBack)] = new byte[]{ 54, 54 },
                    [new WallSideKey(KnownObject.LyingRockDebris, WallSides.LowerBack)] = new byte[]
                    {
                        190, 108, 174, 135, 113, 78, 31, 144, 131, 132, 161, 80, 231, 103, 133, 113, 163, 36, 13, 113, 190, 97, 61, 124, 12, 171, 69, 22, 142, 122,
                        143, 130, 7, 243, 197, 93, 76
                    },
                    [new WallSideKey(KnownObject.LyingRockDebris, WallSides.UpperSlash)] = new byte[]{ 66, 25, 107, 103, 125, 56, 182, 143 },
                    [new WallSideKey(KnownObject.LyingRockDebris, WallSides.LowerSlash)] = new byte[]
                    {
                        31, 213, 251, 77, 130, 171, 44, 120, 243, 199, 164, 43, 169, 148, 33, 64, 108, 98, 72, 127, 33, 176, 126, 88, 5, 233, 80, 15, 175, 43, 212, 1,
                        50, 164, 122, 30, 189, 186, 194, 133, 222, 39, 232, 202, 39, 170, 11, 133, 207, 198, 144, 59, 78, 229, 33, 54, 168, 141, 89, 198, 88, 159, 51,
                        31, 240, 73, 186, 120, 121, 150, 73, 158, 202, 217, 143, 122, 192, 129
                    }
                },
                new Dictionary<KnownObject, ReadOnlyMemory<byte>>
                {
                    [KnownObject.BloodPool] = new byte[]
                    {
                        128, 0, 0, 0, 0, 0, 109, 147, 3, 13, 62, 201, 158, 71, 128, 132, 102, 127, 92, 151, 192, 151, 111, 232, 51, 51, 0, 51, 0, 0, 64, 0, 64, 0,
                        229, 150, 193, 90, 70, 174, 35, 162, 0, 208, 156, 59, 111, 55, 80, 105, 227, 181, 214, 7, 90, 244, 41, 4, 194, 72, 117, 58, 12, 71, 74, 249,
                        22, 97, 55, 171, 64, 44, 42, 64, 64, 64, 122, 192, 3, 172, 217, 195, 12, 151, 73, 48
                    },
                    [KnownObject.SmallBloodPool] = new byte[]
                    {
                        154, 15, 70, 208, 117, 200, 183, 41, 152, 240, 32, 80, 234, 130, 83, 222, 161, 253, 221, 166, 213, 192, 105, 64, 138, 42, 193, 199, 69, 65,
                        243, 17, 157, 46, 214, 78, 65, 101, 95, 197, 201, 174, 186, 46, 187, 76, 9, 182, 221, 18, 198, 222, 126, 251, 49, 73, 186, 193, 209, 169, 187,
                        181, 28, 231, 123, 76, 126, 67, 153, 9, 163, 181, 2, 125, 69, 61, 19, 90, 212, 78, 11, 77, 212, 253, 155, 35, 112, 5, 170, 78, 94, 111, 148,
                        183, 143, 181, 155, 124, 32, 249, 40, 68, 87, 171, 12, 211, 215, 153, 49, 124, 14, 53, 33, 104, 49, 85, 35, 199, 160, 233, 186, 106, 97, 127,
                        176, 204, 253, 241, 51, 254, 251, 187, 192, 231, 237, 193, 183, 207, 40, 6, 40, 31, 16, 34, 178, 103, 161, 17, 86, 171, 81, 154, 174, 85, 209,
                        202, 25, 51, 2, 252, 1, 149, 241, 137, 189, 102, 1, 0, 93, 111, 128, 68, 55, 154, 24, 33, 43, 100, 24, 175, 239, 86, 104, 137, 29, 239, 158,
                        143, 74, 161, 102, 1, 4, 5, 39, 245, 216, 122, 173, 67, 233, 95, 233, 5, 39, 180, 107, 245, 76, 137, 119, 130, 75, 177, 172, 194, 227, 183,
                        186, 109, 40, 202, 191, 89, 72, 37, 224, 183, 198, 227, 86, 129, 113, 225, 206, 47, 220, 62, 172, 112, 170, 74, 164, 121, 168, 250, 42, 143,
                        253, 152, 165, 208, 219, 51, 229, 182, 150, 185, 79, 214, 245, 130, 180, 175, 59, 238, 242, 77, 205, 67, 83, 195, 114, 97, 248, 89, 83, 49,
                        65, 200, 175, 138, 12, 12, 211, 189, 242, 237, 11, 117, 235, 40, 178, 237, 5, 28, 90, 236, 137, 18, 65, 149, 12, 57, 222, 19, 186, 193, 154,
                        225, 206, 200, 34, 9, 29, 26, 52, 92, 226, 13, 186, 58, 98, 173, 10, 215, 92, 29, 24, 89, 231, 161, 112, 170, 133, 149, 52, 124, 150, 29, 83,
                        134, 84, 191, 180, 186, 181, 254, 39, 88, 220, 108, 63, 112, 38, 159, 236, 43, 32, 228, 183, 221, 232, 48, 145, 233, 130, 38, 113, 236, 132,
                        15, 141, 0, 241, 49, 126, 72, 190, 123, 31, 115, 233, 66, 110, 91, 53, 232, 231, 39, 173, 194, 108, 238, 24, 241, 0, 47, 100, 79, 3, 145, 55,
                        189, 139, 63, 204, 103, 68, 60, 170, 130, 185, 47, 200, 193, 168, 255, 104, 70, 22, 223, 97, 33, 152, 102, 180, 159, 170, 17, 60, 61, 140,
                        153, 9, 232, 64, 238, 91, 190, 220, 46, 93, 247, 247, 77, 20, 179, 10, 114, 162, 171, 58, 82, 246, 159, 44, 220, 46, 242, 110, 14, 116, 6,
                        201, 120, 117, 156, 246, 92, 175, 207, 31, 244, 199, 85, 10, 242, 6, 224, 220, 32, 248, 39, 42, 28, 215, 207, 31, 196, 192, 238, 118, 76, 62,
                        236, 120, 70, 51, 137, 78, 204, 232, 33, 88, 202, 144, 122, 161, 87, 102, 251, 144, 246, 72, 128, 171, 214, 237, 27, 20, 199, 183, 252, 229,
                        50, 153, 238, 125, 152, 214, 179, 16, 20, 55, 111, 118, 144, 197, 250, 233, 156, 117, 14, 192, 165, 129, 143, 252, 29, 54, 115, 31, 233, 15,
                        33, 78, 116, 56, 236, 196, 234, 226, 170, 184, 178, 247, 199, 47, 43, 188, 177, 134, 128, 175, 121, 239, 174, 0, 59, 239, 188, 144, 252, 27,
                        31, 68, 61, 3, 46, 50, 201, 228, 75, 58, 3, 21, 22, 28, 32, 35, 40, 53, 84, 97, 97, 111, 116, 141, 155, 163, 183, 186, 202, 222, 233, 253,
                        215, 97, 177, 241, 111, 130, 20, 139, 116, 31, 147, 49, 149, 203, 201, 193, 63, 242, 93, 67, 234, 255, 21, 218, 2, 112, 77, 64, 76, 44, 253,
                        154, 185, 196, 226, 171, 248, 230, 169, 178, 143, 161, 73, 37, 237, 63, 249, 98, 63, 19, 185, 82, 178, 104, 179, 210, 205, 250, 198, 28, 186,
                        241, 6, 104, 229, 192, 167, 11, 138, 109, 7, 156, 78, 230, 89, 235, 24, 31, 48, 240, 9, 178, 8, 182, 248, 3, 69, 252, 36, 68, 126, 215, 215,
                        59, 45, 145, 126, 47, 158, 247, 71, 158, 224, 7, 110, 54, 99, 195, 204, 242, 250, 54, 29, 47, 43, 37, 18, 41, 255, 220, 131, 49, 96, 11, 40,
                        26, 195, 43, 160, 225, 201, 240, 207, 139, 224, 13, 128, 148, 89, 158, 23, 171, 212, 225, 209, 192, 89, 18, 213, 70, 161, 236, 230, 163, 65,
                        175, 247, 195, 239, 93, 29, 41, 137, 74, 99, 217, 240, 66, 246, 92, 172, 187, 223, 204, 150, 252, 144, 104, 156, 126, 232, 94, 30, 247, 35,
                        252, 38, 41, 176, 244, 105, 66, 117, 82, 254, 114, 184, 163, 131, 30, 186, 0, 250, 6, 115, 131, 4, 195, 47, 203, 204, 27, 163, 48, 87, 242,
                        214, 9, 173, 33, 174, 83, 225, 5, 132, 104, 227, 182, 82, 154, 39, 218, 72, 79, 6, 27, 115, 34, 178, 45, 20, 144, 206, 17, 149, 214, 35, 222,
                        79, 185, 172, 99, 134, 126, 82, 67, 79, 65, 78, 43, 233, 67, 153, 80, 134, 236, 177, 177, 98, 114, 189, 128, 161, 60, 255, 150, 88, 19, 217,
                        189, 5, 183, 50, 232, 36, 50, 105, 205, 3, 71, 87, 198, 244, 99, 204, 11, 244, 162, 197, 8, 21, 139, 43, 157, 8, 80, 217, 162, 32, 252, 74,
                        199, 245, 212, 144, 197, 123, 60, 173, 201, 157, 27, 80, 121, 187, 123, 98, 23, 100, 171, 46, 98, 112, 64, 34, 238, 40, 8, 18, 211, 107, 20,
                        179, 200, 179, 245, 33, 166, 46, 12, 25, 206, 203, 3, 176, 113, 10, 234, 51, 203, 97, 73, 5, 234, 5, 212, 193, 176, 240, 141, 134, 51, 66,
                        253, 218, 58, 21, 182, 226, 145, 183, 46, 53, 209, 12, 8, 168, 221, 120, 42, 99, 25, 203, 219, 224, 227, 216, 102, 143, 52, 170, 199, 138,
                        157, 92, 235, 59, 247, 15, 122, 224, 69, 7, 178, 243, 100, 11, 69, 142, 63, 122, 80, 162, 55, 124, 158, 252, 103, 29, 17, 242, 227, 82, 88,
                        103, 216, 240, 97, 9, 182, 189, 173, 184, 138, 3, 123, 211, 20, 241, 75, 179, 243, 116, 218, 245, 214, 105, 238, 193, 231, 95, 225, 77, 111,
                        119, 247, 218, 59, 146, 31, 80, 34, 176, 254, 42, 200, 107, 35, 24, 69, 194, 168, 13
                    },
                    [KnownObject.EmbeddedShadow] = new byte[]
                    {
                        128, 128, 128, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 21, 66, 95, 97, 21, 239, 241, 0,
                        0, 0, 42, 42, 42, 42, 42, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
                        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 213, 213, 213, 213, 213, 213, 213, 213, 213,
                        213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213, 213
                    },
                    [KnownObject.Table] = new byte[]{ 149, 42, 42, 42, 42, 42, 42, 42 },
                    [KnownObject.Chair] = new byte[]
                    {
                        42, 85, 170, 128, 42, 213, 106, 128, 85, 170, 213, 0, 213, 128, 213, 128, 128, 128, 0, 0, 213, 42, 170, 128, 170, 128, 42, 42, 170, 170, 213,
                        170, 170, 213, 85, 0, 213, 213, 0, 0, 0, 0, 128, 128, 0, 0, 42, 0, 0, 0, 0, 224, 224, 224, 128, 213, 224, 170, 170, 170, 85, 213, 213, 213
                    },
                    [KnownObject.ScatteredPaper] = new byte[]
                    {
                        177, 73, 192, 160, 192, 192, 192, 128, 192, 192, 192, 128, 192, 192, 192, 192, 192, 192, 213, 192, 192, 192, 192, 192, 192
                    },
                    [KnownObject.Crate] = new byte[]
                    {
                        42, 0, 0, 128, 85, 42, 0, 0, 128, 128, 170, 128, 0, 128, 0, 0, 192, 42, 42, 128, 0, 213, 128, 213, 0, 42, 0, 85, 0, 170, 0, 0, 42, 0, 0, 128,
                        0, 128, 0, 128, 42, 42, 0, 128, 85, 213, 91, 122, 85, 128, 85, 42, 0, 85, 0, 0, 213, 128, 0, 0, 0, 0, 42, 128, 42, 0, 85, 0, 0, 128, 0, 128,
                        0, 0, 128, 170, 0
                    },
                    [KnownObject.SoldierCorpse] = new byte[]
                    {
                        128, 128, 0, 64, 128, 128, 192, 192, 192, 128, 128, 128, 192, 42, 128, 64, 215, 192, 128, 192, 139, 192, 192, 192
                    },
                    [KnownObject.ScientistCorpse] = new byte[]
                    {
                        64, 192, 64, 64, 64, 42, 128, 32, 128, 85, 64, 64, 64, 64, 128, 80, 128, 64, 64, 0, 64, 64, 136, 192, 128, 192, 0, 192, 64, 0, 213, 128, 64,
                        192, 128, 0, 0, 192, 128, 0, 0, 64, 64, 0, 128, 192, 64, 128, 0, 192, 162, 128, 192, 64, 64, 0, 64
                    },
                    [KnownObject.Container2Alt] = new byte[]{ 170, 213, 0, 0, 0, 85, 0, 0, 0, 0, 85, 42, 85 },
                    [KnownObject.LargeBloodPool] = new byte[]{ 32, 160, 32 },
                    [KnownObject.Container] = new byte[]{ 4, 0, 0, 85, 170, 85, 0, 85 },
                    [KnownObject.Barrel] = new byte[]{ 0, 42, 213, 102, 204, 153, 128, 204, 204, 170 },
                    [KnownObject.Cylinder] = new byte[]{ 213, 128, 204, 0, 85, 170, 213, 170, 204 },
                    [KnownObject.Shelves] = new byte[]{ 51 },
                    [KnownObject.Truck] = new byte[]{ 85, 85, 0, 192, 0 },
                    [KnownObject.ZDummy] = new byte[]
                    {
                        128, 128, 0, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
                        128, 128, 0
                    },
                    [KnownObject.RadioactiveBarrel] = new byte[]{ 85, 0, 85, 213, 85, 0, 0, 0 },
                    [KnownObject.RadioactiveFlask] = new byte[]{ 128, 128, 128, 128 },
                    [KnownObject.Container2] = new byte[]{ 0 },
                    [KnownObject.BigComputer] = new byte[]{ 36, 0, 36, 36, 0, 0, 36, 0, 0, 36, 0 },
                    [KnownObject.BioContainer] = new byte[]{ 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    [KnownObject.LyingRockDebris] = new byte[]
                    {
                        183, 164, 145, 58, 254, 234, 120, 6, 130, 124, 145, 11, 141, 175, 84, 165, 157, 68, 125, 115, 122, 47, 2, 217, 41, 151, 147, 226, 156, 97,
                        153, 122, 133, 217, 179, 60, 34, 79, 3, 117, 71, 160, 240, 231, 30, 12, 197, 21, 209, 109, 22, 26, 202, 234, 78, 81, 40, 55, 25, 146, 106,
                        211, 192, 140, 219, 20, 84, 222, 15, 241, 119, 228, 98, 13, 246, 176, 17, 72, 110, 110, 81, 227, 114, 233, 229, 139, 153, 90, 172, 153, 249,
                        132, 233, 58, 56, 81, 186, 246, 175, 58, 1, 132, 178, 64, 209, 150, 140, 251, 15, 201, 76, 83, 87, 57, 188, 98, 68, 113, 207, 44, 126, 105,
                        39, 243, 55, 203, 225, 69, 162, 236, 46, 10, 82, 25, 8, 249, 228, 85, 240, 125, 78, 22, 55, 75, 47, 20, 60, 215, 73, 130, 112, 38, 244, 219,
                        114, 199, 30, 19, 79, 129, 198, 104, 102, 205, 50, 239, 242, 222, 6, 76, 220, 253, 188, 151, 231, 163, 173, 208, 214, 157, 33, 77, 193, 251,
                        228, 217, 1, 250, 121, 191, 150, 207, 36, 237, 120, 103, 79, 29, 97, 193, 130, 153, 174, 116, 253, 46, 67, 75, 204, 178, 253, 137, 75, 14,
                        188, 54, 43, 92, 191, 186, 38, 154, 154, 193, 179, 124, 111, 123, 163, 201, 247, 251, 44, 205, 89, 134, 62, 26, 34, 199, 27, 69, 246, 163,
                        217, 115, 21, 206, 177, 51, 100, 224, 46, 223, 229, 81, 36, 135, 52, 48, 32, 140, 89, 166, 75, 156, 26, 34, 113, 48, 227, 157, 86, 62, 161,
                        232, 163, 131, 65, 52, 118, 82, 44, 6, 239, 230, 47, 200, 229, 131, 85, 252, 149, 223, 6, 211, 61, 224, 248, 152, 122, 197, 63, 185, 75, 11,
                        116, 142, 197, 248, 3, 214, 128, 214, 88, 194, 109, 101, 153, 129, 96, 115, 80, 95, 182, 66, 111
                    }
                },
                new HashSet<ObjectFrame>{ new ObjectFrame(KnownObject.SoldierCorpse, 1) }),
            [WallSet.Concrete] = new DirectionTable(
                objects,
                new Dictionary<WallSideKey, ReadOnlyMemory<byte>>
                {
                    [new WallSideKey(KnownObject.BloodPool, WallSides.UpperBack)] = new byte[]{ 149, 69, 241, 66, 192, 64, 214 },
                    [new WallSideKey(KnownObject.BloodPool, WallSides.UpperSlash)] = new byte[]{ 64, 0, 128, 192, 128, 0, 225 },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.UpperBack)] = new byte[]
                    {
                        197, 121, 230, 81, 201, 185, 42, 136, 6, 211, 204, 60, 198, 214, 33, 162, 33, 185, 16, 89, 134, 229, 173, 12, 107, 32, 181, 122, 121, 127,
                        196, 144, 214, 209, 78, 241, 194, 93, 28, 103, 183, 168, 165, 152, 230, 134, 161, 229, 101, 96, 206, 191, 242, 162, 235, 125, 245, 59, 105,
                        185, 64, 13, 88, 37, 225, 249, 223, 180, 26, 31, 54, 209, 137, 145, 254, 211, 149, 73, 46, 4, 175, 173, 224, 62, 17, 22, 245, 30, 112, 158,
                        29, 10, 127, 71, 90, 16, 127, 191, 99, 170, 26, 159, 212, 51, 144, 185, 11, 57, 176, 93, 200, 225, 10, 46, 7, 156, 52, 125, 189, 36, 220, 72,
                        121, 170, 231
                    },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.UpperSlash)] = new byte[]
                    {
                        205, 25, 42, 0, 39, 31, 127, 239, 250, 159, 145, 61, 175, 234, 99, 50, 147, 163, 230, 117, 177, 99, 224, 84, 14, 73, 99, 109, 244, 2, 228,
                        122, 160, 192, 91, 1, 102, 159, 71, 50, 126, 51, 57, 81, 46, 134, 252, 142, 151, 161, 199, 126, 235, 37, 38, 26, 94, 169, 173, 53, 51, 91, 28,
                        147, 193, 237, 31, 48, 61, 57, 17, 153, 61, 185, 124, 151, 42, 95, 125, 104, 65, 15, 223, 134, 250, 80, 226, 177, 51, 94, 203, 98, 168, 51,
                        120, 218, 102, 29, 137, 66, 102, 17, 240, 121, 76, 24, 48, 56, 155, 177, 137, 222, 116, 45, 79, 51, 43, 34, 68, 2, 239, 181, 30, 119, 231, 12,
                        34, 83, 125, 194, 119, 185, 81, 105, 66, 32, 79, 11, 82, 91, 84, 113, 214, 250, 126, 54, 80, 165, 131, 108, 109, 115, 85, 10, 30, 246, 103,
                        18, 199, 41, 41, 208, 255, 41, 158, 28, 136, 198, 177, 147, 88, 164, 196, 14, 126, 7, 75, 236, 22, 181, 176, 86, 239, 238, 207, 203, 44, 245,
                        37, 153, 179
                    },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.LowerSlash)] = new byte[]
                    {
                        253, 59, 137, 223, 154, 190, 69, 134, 163, 174, 145, 112, 119, 0, 153, 124, 48, 5, 224, 171, 126, 192, 152, 219, 59, 31, 193, 226
                    },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.UpperBack)] = new byte[]{ 36, 0, 36, 109, 109, 109, 109 },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.UpperSlash)] = new byte[]{ 18, 128, 128, 18 },
                    [new WallSideKey(KnownObject.BigComputer, WallSides.LowerSlash)] = new byte[]{ 73, 73 },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.UpperSlash)] = new byte[]
                    {
                        149, 149, 149, 149, 149, 149, 149, 149, 149, 149, 0, 0, 0, 0, 0, 0, 0, 192, 0, 192, 192, 192, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                        0, 0, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 32, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 0, 0, 0, 0, 0, 42,
                        0, 42, 42, 42, 42, 42, 42, 192, 192, 192, 192, 192, 224, 224, 224, 224, 224, 224, 224, 224, 224
                    },
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.UpperBack)] = new byte[]
                    {
                        149, 149, 149, 149, 149, 149, 149, 149, 149, 192, 192, 192, 192, 192, 192, 32, 32, 32, 32, 32, 32, 0, 32, 0, 32, 0, 32, 0, 32, 32, 32, 32, 0,
                        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 192, 192, 192, 192, 0, 0, 0, 0, 0, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Container, WallSides.UpperSlash)] = new byte[]{ 85, 0, 0, 0, 85, 234, 0, 170, 85, 85, 32, 85, 0, 170, 85, 0, 0 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.UpperBack)] = new byte[]{ 153, 0, 204, 153, 0, 102, 51, 42, 0, 204, 51, 102, 204, 153, 128, 153, 204, 153, 204 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.UpperSlash)] = new byte[]{ 0, 0, 153, 51, 153, 204, 204, 0, 153, 204, 204, 128, 0, 51 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.UpperBack)] = new byte[]{ 42, 213, 0, 42, 204, 170, 213, 42, 0, 128, 0, 42, 85, 128 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.LowerSlash)] = new byte[]{ 213 },
                    [new WallSideKey(KnownObject.Shelves, WallSides.UpperSlash)] = new byte[]
                    {
                        0, 0, 0, 0, 51, 0, 0, 51, 0, 51, 0, 0, 0, 0, 21, 21, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
                    },
                    [new WallSideKey(KnownObject.Shelves, WallSides.UpperBack)] = new byte[]
                    {
                        51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 51, 42, 42, 42, 42
                    },
                    [new WallSideKey(KnownObject.Shelves, WallSides.LowerSlash)] = new byte[]{ 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Shelves, WallSides.LowerBack)] = new byte[]{ 51, 51, 51, 51, 51, 51, 51, 51, 51, 51 },
                    [new WallSideKey(KnownObject.Table, WallSides.UpperBack)] = new byte[]{ 21, 21, 21, 21, 106, 106, 106, 21, 21 },
                    [new WallSideKey(KnownObject.Table, WallSides.UpperSlash)] = new byte[]{ 0, 0, 85, 0, 85, 85, 85, 85, 85, 85, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Monitor, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0 },
                    [new WallSideKey(KnownObject.MonitorDead, WallSides.UpperBack)] = new byte[]{ 64, 64, 64, 64, 42 },
                    [new WallSideKey(KnownObject.Chair, WallSides.UpperBack)] = new byte[]{ 149, 85, 213, 85, 42, 106, 128, 0, 42, 128, 0, 0 },
                    [new WallSideKey(KnownObject.Chair, WallSides.UpperSlash)] = new byte[]{ 128, 128, 85, 128, 106, 192, 128, 85, 213, 42, 85, 42, 42 },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.UpperSlash)] = new byte[]{ 192, 192, 192, 192, 170 },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.UpperBack)] = new byte[]
                    {
                        0, 0, 0, 170, 170, 170, 170, 170, 170, 0, 0, 0, 170, 170, 170, 170, 0, 0, 170, 170, 170, 170, 170, 170, 170, 170, 170, 170, 170, 170
                    },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.UpperSlash)] = new byte[]
                    {
                        21, 192, 192, 192, 192, 21, 192, 192, 170, 21, 192, 192, 21, 192, 32, 192, 32, 192, 192, 192, 192, 192, 192, 192, 106, 192, 192, 192, 192,
                        192, 192, 192, 21, 106
                    },
                    [new WallSideKey(KnownObject.Crate, WallSides.UpperBack)] = new byte[]
                    {
                        128, 85, 0, 42, 128, 170, 128, 128, 213, 128, 85, 0, 128, 85, 170, 42, 128, 128, 213, 213, 205, 0, 0, 0, 213, 85, 128, 0, 128, 0, 42, 128, 0,
                        213, 0, 0, 85, 42, 128, 128, 42, 0, 128, 0, 170, 42, 0, 42, 128, 85, 42, 192, 0, 42, 0, 42, 85, 128, 170
                    },
                    [new WallSideKey(KnownObject.Crate, WallSides.UpperSlash)] = new byte[]
                    {
                        0, 85, 128, 85, 85, 0, 170, 0, 85, 0, 0, 128, 51, 128, 128, 0, 128, 0, 42, 85, 0, 128, 0, 85, 128, 42, 32, 128, 0, 32, 0, 26, 4, 170, 128, 85,
                        85, 128, 128, 170, 128, 85, 128, 0, 0, 170, 0, 0, 0, 170, 128, 0, 0, 42, 0, 128, 85, 0, 128, 0, 128, 128, 128, 213, 170, 42, 0, 0, 85, 0, 42,
                        128, 128
                    },
                    [new WallSideKey(KnownObject.Crate, WallSides.LowerBack)] = new byte[]{ 42, 213, 128, 213, 0, 0, 0, 170, 0 },
                    [new WallSideKey(KnownObject.Transformer, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0 },
                    [new WallSideKey(KnownObject.SoldierCorpse, WallSides.UpperBack)] = new byte[]{ 149, 192, 64, 64, 192 },
                    [new WallSideKey(KnownObject.SoldierCorpse, WallSides.LowerSlash)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.ScientistCorpse, WallSides.UpperSlash)] = new byte[]{ 64, 64 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.UpperBack)] = new byte[]{ 42, 85, 170, 0, 128, 42, 85, 213, 0, 213, 0 },
                    [new WallSideKey(KnownObject.Missile, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Container2, WallSides.UpperBack)] = new byte[]{ 85, 0, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Container2, WallSides.UpperSlash)] = new byte[]{ 0, 0, 128, 170, 0, 0, 0, 85 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.UpperBack)] = new byte[]{ 170, 85, 0, 0, 0, 0, 0, 0, 85, 170, 0, 0, 85, 0, 85, 85, 0, 0, 170, 0, 85 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.UpperSlash)] = new byte[]
                    {
                        85, 170, 32, 85, 85, 0, 85, 0, 0, 85, 170, 85, 85, 0, 0, 0, 170, 85, 0, 0, 85, 85, 170, 0, 0, 85, 0, 0, 85, 85, 85, 170, 42, 0, 0, 85, 78,
                        170, 85, 0, 0, 0, 85, 0, 0, 170, 0, 0, 170
                    },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.LowerBack)] = new byte[]{ 85, 0, 85, 0, 0, 85, 0, 0, 0, 85, 85, 0, 0, 0, 0, 85, 85, 0, 85, 85, 0, 0, 85 },
                    [new WallSideKey(KnownObject.SmallBloodPool, WallSides.LowerBack)] = new byte[]{ 100, 192, 16, 150, 65, 235, 122, 26 },
                    [new WallSideKey(KnownObject.Container, WallSides.UpperBack)] = new byte[]{ 85, 0, 85, 96, 129, 0, 0, 85, 0, 42, 42, 85, 0, 85, 0 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.LowerBack)] = new byte[]{ 102 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.UpperSlash)] = new byte[]{ 170, 0, 42, 42, 85, 213, 170 },
                    [new WallSideKey(KnownObject.Table, WallSides.LowerSlash)] = new byte[]{ 42, 42, 42 },
                    [new WallSideKey(KnownObject.Table, WallSides.LowerBack)] = new byte[]{ 64 },
                    [new WallSideKey(KnownObject.Monitor, WallSides.UpperBack)] = new byte[]{ 42 },
                    [new WallSideKey(KnownObject.ScatteredPaper, WallSides.UpperBack)] = new byte[]{ 192, 192 },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.LowerBack)] = new byte[]{ 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Cabinet, WallSides.LowerSlash)] = new byte[]{ 21 },
                    [new WallSideKey(KnownObject.ExperimentFlasks, WallSides.UpperBack)] = new byte[]{ 36, 54, 0, 0, 0 },
                    [new WallSideKey(KnownObject.Crate, WallSides.LowerSlash)] = new byte[]{ 0, 128 },
                    [new WallSideKey(KnownObject.Transformer, WallSides.UpperBack)] = new byte[]{ 128, 128, 128, 128 },
                    [new WallSideKey(KnownObject.SoldierCorpse, WallSides.UpperSlash)] = new byte[]{ 128, 128, 192, 192, 192 },
                    [new WallSideKey(KnownObject.ScientistCorpse, WallSides.UpperBack)] = new byte[]{ 64 },
                    [new WallSideKey(KnownObject.Truck, WallSides.UpperBack)] = new byte[]{ 85, 192 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.LowerSlash)] = new byte[]{ 128, 85, 0, 85, 0, 85, 85, 42, 0, 0, 85, 0, 85, 0, 85, 85, 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.UpperBack)] = new byte[]{ 128, 128, 128, 128, 128, 128 },
                    [new WallSideKey(KnownObject.Container, WallSides.LowerBack)] = new byte[]{ 0, 85, 0 },
                    [new WallSideKey(KnownObject.Container, WallSides.LowerSlash)] = new byte[]{ 0, 85, 0, 85 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.LowerBack)] = new byte[]{ 85, 64, 128 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.LowerSlash)] = new byte[]{ 42, 128 },
                    [new WallSideKey(KnownObject.RadioactiveFlask, WallSides.LowerSlash)] = new byte[]{ 128 },
                    [new WallSideKey(KnownObject.Truck, WallSides.UpperSlash)] = new byte[]{ 128, 0, 128, 64, 51 },
                    [new WallSideKey(KnownObject.Container2, WallSides.LowerBack)] = new byte[]{ 0 },
                    [new WallSideKey(KnownObject.Container2, WallSides.LowerSlash)] = new byte[]{ 85, 0 },
                    [new WallSideKey(KnownObject.BioContainer, WallSides.UpperBack)] = new byte[]{ 0, 0, 0, 0 },
                    [new WallSideKey(KnownObject.BioContainer, WallSides.LowerBack)] = new byte[]{ 0, 0, 0 },
                    [new WallSideKey(KnownObject.BioContainer, WallSides.UpperSlash)] = new byte[]{ 0 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.UpperSlash)] = new byte[]{ 0, 0, 128, 0, 128, 128 },
                    [new WallSideKey(KnownObject.ZDummy, WallSides.LowerBack)] = new byte[]{ 128, 128, 128 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.LowerSlash)] = new byte[]{ 102, 51, 0, 51 },
                    [new WallSideKey(KnownObject.RadioactiveBarrel, WallSides.UpperSlash)] = new byte[]{ 0 },
                    [new WallSideKey(KnownObject.RadioactiveFlask, WallSides.UpperSlash)] = new byte[]{ 0, 170, 0, 0 },
                    [new WallSideKey(KnownObject.RadioactiveFlask, WallSides.UpperBack)] = new byte[]{ 0 },
                    [new WallSideKey(KnownObject.MonitorDead, WallSides.UpperSlash)] = new byte[]{ 0, 0, 0 },
                    [new WallSideKey(KnownObject.ExperimentFlasks, WallSides.UpperSlash)] = new byte[]{ 18, 18, 18, 18 }
                },
                new Dictionary<KnownObject, ReadOnlyMemory<byte>>
                {
                    [KnownObject.BloodPool] = new byte[]
                    {
                        64, 64, 64, 64, 64, 64, 123, 163, 134, 232, 63, 150, 176, 27, 161, 0, 192, 128, 128, 128, 128, 128, 24, 192, 192, 192, 128, 128, 0, 64, 192,
                        64, 160, 0, 113, 54, 144, 116, 103, 170, 43, 178, 55, 61, 178, 209, 98, 209, 255, 58, 203, 28, 248, 45, 62, 204, 4, 36, 214, 35, 103, 193, 21,
                        41, 223, 152, 110, 173, 108, 104, 245, 239, 247, 195, 80, 184, 75, 23, 243, 87, 180
                    },
                    [KnownObject.SmallBloodPool] = new byte[]
                    {
                        206, 213, 106, 208, 254, 33, 109, 4, 121, 30, 28, 124, 150, 53, 242, 50, 66, 230, 250, 169, 183, 191, 245, 174, 15, 187, 217, 102, 189, 56,
                        98, 2, 62, 64, 201, 227, 8, 210, 171, 44, 131, 180, 138, 81, 73, 48, 55, 33, 216, 212, 14, 11, 192, 71, 85, 8, 119, 74, 152, 218, 159, 161, 2,
                        13, 8, 152, 229, 228, 45, 21, 200, 228, 148, 113, 231, 81, 19, 33, 96, 117, 20, 62, 185, 226, 239, 178, 206, 88, 55, 127, 179, 178, 64, 47,
                        144, 51, 241, 220, 32, 143, 171, 124, 237, 30, 97, 66, 238, 164, 87, 7, 133, 168, 136, 155, 197, 235, 130, 121, 50, 61, 79, 9, 215, 177, 83,
                        60, 172, 21, 239, 138, 224, 248, 53, 164, 131, 34, 122, 135, 239, 32, 251, 3, 82, 76, 42, 145, 108, 124, 159, 243, 127, 7, 86, 91, 222, 94,
                        77, 127, 144, 171, 26, 186, 210, 73, 102, 162, 190, 112, 250, 214, 80, 19, 52, 212, 255, 1, 152, 242, 29, 255, 160, 200, 204, 4, 178, 115, 44,
                        11, 144, 196, 69, 163, 33, 123, 169, 101, 46, 212, 211, 86, 156, 125, 127, 212, 32, 57, 146, 15, 136, 97, 222, 74, 194, 42, 229, 170, 225, 18,
                        255, 118, 153, 141, 48, 60, 223, 227, 131, 203, 196, 117, 184, 138, 40, 160, 165, 34, 120, 164, 126, 224, 14, 115, 144, 215, 22, 78, 82, 177,
                        41, 57, 235, 151, 217, 201, 131, 170, 128, 125, 138, 29, 109, 99, 16, 37, 128, 239, 182, 224, 114, 7, 33, 235, 125, 101, 141, 230, 187, 159,
                        238, 177, 0, 109, 92, 27, 201, 200, 198, 118, 71, 75, 90, 135, 238, 188, 144, 216, 123, 131, 101, 24, 71, 250, 37, 101, 70, 74, 210, 238, 1,
                        223, 23, 135, 223, 12, 177, 79, 7, 105, 24, 196, 66, 221, 132, 6, 156, 160, 139, 113, 74, 232, 126, 237, 28, 170, 237, 231, 99, 92, 105, 40,
                        28, 7, 251, 31, 141, 30, 202, 72, 226, 16, 22, 127, 217, 135, 178, 111, 221, 169, 246, 44, 89, 149, 108, 58, 20, 211, 81, 69, 39, 219, 250,
                        53, 240, 125, 108, 235, 146, 250, 236, 147, 150, 234, 142, 251, 172, 62, 249, 163, 78, 170, 1, 72, 79, 102, 224, 119, 23, 8, 208, 161, 180,
                        79, 73, 223, 25, 147, 115, 111, 29, 48, 8, 209, 78, 218, 80, 107, 37, 82, 236, 131, 115, 228, 240, 140, 55, 248, 98, 50, 74, 107, 130, 150,
                        168, 202, 170, 217, 56, 3, 193, 46, 32, 134, 183, 33, 180, 175, 133, 168, 199, 102, 211, 207, 251, 141, 234, 255, 148, 85, 117, 203, 202, 47,
                        115, 185, 46, 213, 187, 243, 213, 222, 1, 44, 139, 10, 17, 192, 222, 72, 6, 107, 229, 58, 62, 43, 211, 172, 47, 67, 47, 58, 66, 60, 115, 210,
                        181, 204, 189, 16, 15, 134, 205, 17, 55, 88, 87, 246, 95, 123, 80, 72, 172, 45, 58, 189, 241, 182, 194, 6, 202, 243, 41, 101, 87, 139, 215,
                        143, 42, 184, 223, 20, 141, 244, 153, 160, 46, 7, 112, 1, 145, 245, 41, 16, 248, 79, 95, 6, 195, 254, 166, 233, 145, 89, 6, 223, 158, 99, 172,
                        237, 110, 158, 163, 236, 159, 158, 196, 6, 125, 47, 15, 174, 198, 254, 153, 208, 170, 215, 254, 187, 209, 93, 212, 168, 125, 163, 17, 75, 130,
                        160, 53, 104, 123, 246, 147, 189, 94, 129, 179, 124, 161, 45, 93, 7, 108, 30, 4, 149, 244, 198, 77, 43, 214, 69, 84, 233, 253, 19, 17, 90, 30,
                        59, 94, 215, 144, 11, 196, 49, 93, 149, 197, 82, 246, 93, 40, 159, 218, 77, 146, 158, 1, 15, 82, 177, 8, 142, 3, 217, 48, 10, 156, 87, 44,
                        204, 228, 231, 217, 162, 219, 142, 99, 141, 32, 197, 224, 183, 4, 252, 91, 54, 115, 156, 14, 110, 33, 154, 163, 122, 180, 193, 193, 203, 23,
                        56, 57, 193, 109, 224, 162, 190, 205, 43, 0, 222, 248, 102, 202, 125, 195, 35, 15, 252, 207, 160, 191, 171, 50, 11, 204, 31, 139, 38, 16, 13,
                        142, 10, 188, 186, 247, 38, 75, 240, 191, 179, 173, 108, 226, 25, 250, 74, 222, 59, 18, 221, 51, 165, 251, 247, 179, 74, 237, 0, 191, 102, 21,
                        52, 220, 192, 147, 125, 194, 243, 32, 165, 153, 116, 136, 114, 209, 214, 239, 182, 211, 25, 215, 150, 126, 81, 236, 153, 82, 67, 153, 45, 35,
                        110, 109, 98, 122, 67, 31, 246, 58, 76, 203, 219, 165, 185, 112, 47, 181, 24, 159, 23, 219, 173, 190, 184, 231, 35, 50, 158, 167, 92, 123,
                        189, 7, 223, 203, 57, 228, 246, 219, 83, 37, 131, 87, 61, 74, 28, 106, 229, 27, 10, 218, 58, 166, 230, 39, 204, 165, 241, 70, 176, 58, 192,
                        91, 191, 13, 189, 166, 158, 171, 88, 66, 31, 155, 128, 238, 47, 29, 177, 199, 182, 121, 37, 17, 230, 240, 2, 230, 59, 228, 81, 244, 220, 51,
                        215, 201, 109, 89, 166, 58, 194, 75, 216, 25, 131, 218, 191, 227, 200, 75, 77, 97, 79, 123, 223, 79, 207, 168, 131, 129, 189, 4, 49, 25, 30,
                        243, 118, 58, 238, 145, 128, 167, 153, 154, 171, 253, 29, 171, 41, 191, 23, 183, 211, 206, 81, 24, 144, 100, 94, 193, 152, 46, 28, 114, 109,
                        149, 98, 126, 231, 5, 83, 205, 171, 184, 88, 12, 121, 247, 245, 148, 215, 131, 3, 105, 33, 22, 112, 87, 51, 22, 130, 230, 229, 174, 70, 178,
                        244, 138, 73, 109, 244, 128, 177, 191, 187, 114, 173, 29, 135, 204, 111, 236, 235, 153, 129, 99, 19, 129, 250, 33, 74, 215, 200, 114, 173,
                        240, 213, 91, 222, 101, 220, 48, 249, 231, 198, 74, 161, 199, 186, 215, 57, 141, 41, 70, 4, 174, 135, 182, 34, 103, 38, 224, 128, 116, 80,
                        220, 202, 138, 69, 31, 50, 53, 208, 37, 161, 194, 55, 177, 110, 39, 146, 27, 218, 189, 102, 159, 181, 229, 88, 119, 32, 10, 205, 212, 14, 189,
                        186, 178, 34, 180, 207, 93, 170, 100, 197, 1, 167, 12, 43, 192, 140, 170, 250, 176, 161, 220, 127, 39, 137, 31, 33, 152, 25, 193, 72, 193, 34,
                        101, 143, 220, 93, 23, 241, 45, 122, 65, 192, 177, 133, 156, 121, 223, 171, 32, 221, 13, 131, 212, 253, 47, 141, 163, 197, 58, 190, 246, 244,
                        132, 116, 189, 106, 216, 29, 53, 225, 125, 238, 51, 208, 125, 141, 209, 6, 251, 17, 51, 6, 65, 78, 137, 214, 111, 249, 48, 10, 124, 5, 143,
                        86, 228, 53, 239, 81, 167, 22, 79, 235, 17, 172, 105, 60, 0, 51, 66, 38, 179, 126, 9, 144
                    },
                    [KnownObject.BigComputer] = new byte[]{ 73, 73, 73, 73, 73, 73 },
                    [KnownObject.EmbeddedShadow] = new byte[]
                    {
                        149, 149, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 192, 192, 0, 192, 192, 192, 0, 0,
                        0, 0, 0, 0, 0, 0, 32, 32, 32, 32, 32, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192,
                        192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 224, 224, 224, 224, 224, 224, 224, 224,
                        224
                    },
                    [KnownObject.Container] = new byte[]{ 0, 0, 0, 0, 85, 85, 42, 42, 0 },
                    [KnownObject.Cylinder] = new byte[]{ 128, 204, 128, 204, 170, 153, 85, 0, 42, 0, 128, 144, 213, 42, 213, 0, 128, 170, 213, 192, 213 },
                    [KnownObject.Table] = new byte[]{ 149, 0, 0, 0 },
                    [KnownObject.ScatteredPaper] = new byte[]{ 128 },
                    [KnownObject.Crate] = new byte[]
                    {
                        0, 85, 0, 0, 170, 0, 0, 128, 0, 0, 85, 42, 0, 85, 0, 128, 85, 0, 0, 128, 128, 213, 0, 42, 0, 128, 213, 0, 0, 170, 213, 0, 170, 85, 128, 213,
                        213, 170, 128, 128, 0, 213, 0, 0, 42, 0, 0, 170, 0, 0, 85, 128, 128, 85, 0, 128, 42, 85, 42, 85, 128, 0, 213, 213, 0, 128, 42, 160, 85, 0, 42,
                        0, 42, 0, 170, 213, 0, 213, 0, 42, 128, 85, 128, 0, 170, 85, 0, 128, 0, 0, 128, 0, 85, 0, 128, 42, 128, 0, 170, 0, 128, 85, 128, 42, 0, 85,
                        128, 42, 0, 0, 213, 0, 85, 213, 128, 51, 0, 85, 0, 0, 170, 128, 42, 0, 170, 213, 0, 42, 85, 0, 0, 42, 42, 0, 0, 85, 128, 0, 0, 170, 85, 128,
                        0, 0, 128, 170, 0, 0, 0, 128, 42, 0, 42, 32, 128, 85, 128, 0, 128, 213, 0, 85, 128, 170, 0, 0, 0, 213, 0, 0, 0, 0, 0, 0, 85, 0, 128, 128, 0,
                        42, 0, 213, 42, 170, 170, 42, 0, 0
                    },
                    [KnownObject.SoldierCorpse] = new byte[]
                    {
                        128, 192, 128, 192, 64, 192, 213, 64, 128, 170, 213, 128, 192, 128, 192, 192, 192, 128, 128, 128, 128, 192
                    },
                    [KnownObject.ScientistCorpse] = new byte[]
                    {
                        0, 192, 192, 192, 0, 128, 0, 192, 32, 128, 128, 128, 0, 192, 192, 128, 128, 128, 128, 0, 64, 64, 64, 128, 128
                    },
                    [KnownObject.Truck] = new byte[]{ 42, 192, 192, 0, 64, 0, 192, 0, 0 },
                    [KnownObject.Container2] = new byte[]{ 85, 0, 0, 0, 0, 42, 42, 42, 85, 0, 85, 64, 85 },
                    [KnownObject.Container2Alt] = new byte[]
                    {
                        85, 170, 85, 0, 85, 85, 0, 0, 0, 0, 170, 0, 0, 85, 85, 85, 0, 128, 170, 85, 170, 0, 0, 85, 0, 170, 85, 0, 85, 85, 0, 0, 0, 0, 0, 0, 85, 64, 0,
                        0, 0, 0, 0, 85, 85, 170, 0, 0, 0, 0, 0, 0, 85, 0, 0
                    },
                    [KnownObject.Barrel] = new byte[]
                    {
                        51, 102, 204, 0, 0, 204, 153, 51, 85, 153, 153, 85, 153, 153, 153, 204, 204, 0, 170, 128, 153, 204, 170, 204, 153, 128, 102, 128, 51, 153,
                        153, 0, 204
                    },
                    [KnownObject.Shelves] = new byte[]{ 51, 51, 51, 153, 0, 51, 0, 0, 0 },
                    [KnownObject.Chair] = new byte[]{ 213, 213, 0, 213, 42 },
                    [KnownObject.RadioactiveBarrel] = new byte[]{ 213, 128, 64, 85, 0, 170, 213 },
                    [KnownObject.ZDummy] = new byte[]{ 128, 128, 0, 128, 0, 128, 0, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 0 },
                    [KnownObject.Cabinet] = new byte[]{ 170, 170, 170 },
                    [KnownObject.BioContainer] = new byte[]{ 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    [KnownObject.LargeBloodPool] = new byte[]{ 160, 160, 160, 102, 224 },
                    [KnownObject.ExperimentFlasks] = new byte[]{ 18, 18, 36, 18, 36 }
                },
                new HashSet<ObjectFrame>{ new ObjectFrame(KnownObject.SoldierCorpse, 1) }),
            [WallSet.Outdoor] = new DirectionTable(
                objects,
                new Dictionary<WallSideKey, ReadOnlyMemory<byte>>
                {
                    [new WallSideKey(KnownObject.EmbeddedShadow, WallSides.UpperBack)] = new byte[]{ 170, 170, 170, 170 },
                    [new WallSideKey(KnownObject.Barrel, WallSides.UpperSlash)] = new byte[]{ 0, 204 },
                    [new WallSideKey(KnownObject.Cylinder, WallSides.UpperBack)] = new byte[]{ 128, 170 },
                    [new WallSideKey(KnownObject.Crate, WallSides.UpperSlash)] = new byte[]{ 85, 128, 170, 0 },
                    [new WallSideKey(KnownObject.BrokenKeypad, WallSides.UpperSlash)] = new byte[]{ 192 },
                    [new WallSideKey(KnownObject.BrokenKeypad, WallSides.UpperBack)] = new byte[]{ 64 },
                    [new WallSideKey(KnownObject.Container2Alt, WallSides.UpperSlash)] = new byte[]{ 0 }
                },
                new Dictionary<KnownObject, ReadOnlyMemory<byte>>
                {
                    [KnownObject.EmbeddedShadow] = new byte[]
                    {
                        192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 192, 128, 128, 128, 128, 128,
                        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128
                    },
                    [KnownObject.Container] = new byte[]{ 0, 85, 170, 85, 85, 0 },
                    [KnownObject.Barrel] = new byte[]{ 85, 153, 204, 51, 0, 170, 204 },
                    [KnownObject.Cylinder] = new byte[]{ 0, 0, 85, 0, 170 },
                    [KnownObject.Crate] = new byte[]{ 0, 85, 128, 170, 0, 0, 204, 0, 0, 42, 128, 0, 0, 85, 0 },
                    [KnownObject.Truck] = new byte[]{ 192, 128 },
                    [KnownObject.ZDummy] = new byte[]{ 128, 0 },
                    [KnownObject.StreetLamp] = new byte[]{ 64, 64, 192, 128, 192, 64, 128, 192 }
                },
                new HashSet<ObjectFrame>{ new ObjectFrame(KnownObject.SoldierCorpse, 1) })
        },
        new CampaignModel()
        {
            LevelCount = 10,
            CashValue = 50,
            HitPoints = new LinearFit(-9.905077f, 0.79531795f, 0.44423437f, -2.2172632f),
            HitPointDensities = new ValueRange<float>(-8.476371f, -2.2172632f),
            LastHitPointDensity = -2.7779665f,
            SpawnedShare = new LinearFit(-3.4335828f, 0.76109135f, 1.4476928f, 3.8918214f),
            FloorPixels = new WallSetLine(13.934754f, 0.35030836f, -1.0913992f, 0.2249939f),
            Rooms = new WallSetLine(3.1201434f, -0.47639093f, 0.6695378f, 0.42524284f),
            RoomRates = new Dictionary<WallSet, ValueRange<float>>
            {
                [WallSet.Basement] = new ValueRange<float>(0.7620258f, 1.7192528f),
                [WallSet.Concrete] = new ValueRange<float>(-0.8669324f, 1.0359062f)
            },
            MaxRooms = new Dictionary<WallSet, int>{ [WallSet.Basement] = 24, [WallSet.Concrete] = 13 },
            EndMoney = new LinearFit(4.1958275f, 2.7894413f, 0.2685671f, 10.373491f),
            Buildings = new BuildingShare[]
            {
                new BuildingShare(Building.UndergroundLab, 0.5f, 0.1875f, 4, true),
                new BuildingShare(Building.Warehouse, 0.5f, 0.6875f, 4, true)
            },
            Gates = new Dictionary<WallSet, IReadOnlyList<GateShare>>
            {
                [WallSet.Basement] = new GateShare[]
                {
                    new GateShare(LevelStyle.LockedDoors, 0.5f), new GateShare(LevelStyle.Blackout, 0.25f), new GateShare(LevelStyle.Ungated, 0.25f)
                },
                [WallSet.Concrete] = new GateShare[]{ new GateShare(LevelStyle.Fenced, 1f) }
            },
            Weapons = new KnownObject[]
            {
                KnownObject.Shotgun, KnownObject.GrenadeLauncher, KnownObject.Minigun, KnownObject.RocketLauncher, KnownObject.FreezeRifle,
                KnownObject.PlasmaRifle, KnownObject.FlameThrower, KnownObject.MagmaMinigun
            },
            WeaponPrices = new Dictionary<KnownObject, int>
            {
                [KnownObject.Shotgun] = 200, [KnownObject.GrenadeLauncher] = 350, [KnownObject.Minigun] = 1000, [KnownObject.RocketLauncher] = 2500,
                [KnownObject.FreezeRifle] = 4800, [KnownObject.PlasmaRifle] = 8000, [KnownObject.FlameThrower] = 15800, [KnownObject.MagmaMinigun] = 25400
            },
            WeaponLevels = new LinearFit(0.6428571f, 1.0238096f, 1.3830034f, 10f),
            Affordability = 0.525f,
            RepeatedWeapons = new LinearFit(1.1777778f, -0.06666667f, 1.151948f, 3f),
            PickupRates = new Dictionary<ItemCategory, LinearFit>
            {
                [ItemCategory.Health] = new LinearFit(5.605589f, -0.3713859f, 1.2842604f, 6.0650167f),
                [ItemCategory.Armor] = new LinearFit(0.54710597f, 0.033109445f, 0.16434744f, 1.0837148f),
                [ItemCategory.Ammo] = new LinearFit(8.131212f, -0.42509562f, 2.994816f, 10.397172f),
                [ItemCategory.Money] = new LinearFit(12.6048565f, -1.4101273f, 1.6406043f, 11.780754f),
                [ItemCategory.Implant] = new LinearFit(0.10188569f, 0.012574822f, 0.19541f, 0.4591312f),
                [ItemCategory.Bonus] = new LinearFit(0.3169092f, -0.04133598f, 0.18486014f, 0.6200397f)
            },
            PickupShares = new Dictionary<KnownObject, LinearFit>
            {
                [KnownObject.GreenArmor] = new LinearFit(1.1675f, -0.118194446f, 0.22752078f, 1f),
                [KnownObject.YellowArmor] = new LinearFit(0.13972223f, 0.024861109f, 0.23102565f, 0.6666667f),
                [KnownObject.RedArmor] = new LinearFit(-0.30972224f, 0.077083334f, 0.16862686f, 0.75f),
                [KnownObject.Invulnerability] = new LinearFit(0.0024999827f, 0.016250001f, 0.14535977f, 0.4f),
                [KnownObject.Health] = new LinearFit(1.1914285f, -0.12238096f, 0.13560502f, 0.85714287f),
                [KnownObject.BigHealth] = new LinearFit(-0.08189151f, 0.06715453f, 0.13306707f, 0.6875f),
                [KnownObject.MegaHealth] = new LinearFit(-0.10561508f, 0.035108544f, 0.18130754f, 0.6f),
                [KnownObject.Medkit] = new LinearFit(-0.0113624185f, 0.013342669f, 0.053699903f, 0.2f),
                [KnownObject.ExtraLife] = new LinearFit(0.007440474f, 0.00677521f, 0.04166176f, 0.11764706f),
                [KnownObject.LifeImplant] = new LinearFit(0.10666667f, 0f, 0.1534782f, 0.33333334f),
                [KnownObject.StrengthImplant] = new LinearFit(0.5733334f, 0f, 0.45849997f, 1f),
                [KnownObject.SpeedImplant] = new LinearFit(0.24000001f, 0f, 0.4335897f, 1f),
                [KnownObject.AccuracyImplant] = new LinearFit(0.08f, 0f, 0.17888543f, 0.4f), [KnownObject.Flashlight] = new LinearFit(1f, 0f, 0f, 1f)
            },
            AmmoAges = new float[]{ 0.09338521f, 0.30739298f, 0.07782101f, 0.14785992f, 0.19066148f, 0.035019454f, 0.14785992f },
            SecretClosets = new LinearFit(1.3952698f, 0f, 0.4256336f, 1.7910875f),
            DynamiteSites = new Dictionary<LevelStyle, LinearFit>
            {
                [LevelStyle.LockedDoors] = new LinearFit(0.11194297f, 0f, 0.15831126f, 0.22388594f),
                [LevelStyle.Blackout] = new LinearFit(0.64982325f, 0f, 0f, 0.64982325f), [LevelStyle.Ungated] = new LinearFit(0f, 0f, 0f, 0f),
                [LevelStyle.Fenced] = new LinearFit(0.4724714f, 0f, 0.5623736f, 1.2000768f)
            },
            MaxDynamiteSites = new Dictionary<LevelStyle, int>
            {
                [LevelStyle.LockedDoors] = 1, [LevelStyle.Blackout] = 3, [LevelStyle.Ungated] = 0, [LevelStyle.Fenced] = 9
            },
            Monsters = new MonsterKind[]
            {
                new MonsterKind(KnownObject.Monster1, 2, 6), new MonsterKind(KnownObject.YellowMonster1, 3, 12), new MonsterKind(KnownObject.Monster2, 3, 20),
                new MonsterKind(KnownObject.RedMonster1, 4, 18), new MonsterKind(KnownObject.YellowMonster2, 4, 40),
                new MonsterKind(KnownObject.RedMonster2, 4, 80), new MonsterKind(KnownObject.Slug, 5, 18), new MonsterKind(KnownObject.YellowSlug, 5, 33),
                new MonsterKind(KnownObject.RedSlug, 5, 50), new MonsterKind(KnownObject.WeaponMonster, 6, 150),
                new MonsterKind(KnownObject.YellowWeaponMonster, 6, 230), new MonsterKind(KnownObject.RedWeaponMonster, 6, 500),
                new MonsterKind(KnownObject.TankWeaponMonster, 8, 800), new MonsterKind(KnownObject.YellowTankWeaponMonster, 8, 2000),
                new MonsterKind(KnownObject.RedTankWeaponMonster, 8, 4500)
            },
            MonsterHitPoints = new LinearFit(0.035748243f, 0.6742898f, 1.0478388f, 6.470595f),
            Bosses = new MonsterKind[]
            {
                new MonsterKind(KnownObject.Boss1, 3, 150), new MonsterKind(KnownObject.Boss4, 5, 1000), new MonsterKind(KnownObject.PowerfulBoss3, 8, 15000)
            },
            FirstLevels = new FirstLevel[]{ new FirstLevel(OutdoorKind.Campaign, 0, 300) }
        })
    {
        Encounters = new EncounterModel()
        {
            Spacing = 42f,
            PlaceCrowds = new Dictionary<WallSet, IReadOnlyList<IReadOnlyList<float>>>
            {
                [WallSet.Basement] = new IReadOnlyList<float>[]
                {
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f,
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 4.185268E-05f, 4.9603175E-05f, 9.2364535E-05f, 0.00010504202f, 0.00011160714f, 0.00014880953f
                    },
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1.7507004E-05f, 5.151099E-05f, 5.952381E-05f, 7.329424E-05f,
                        7.7266486E-05f, 0.000100061574f, 0.00010281385f, 0.00011904762f, 0.00012090774f, 0.00013477089f, 0.00014005603f, 0.00014546548f,
                        0.00026900184f, 0.00029296876f
                    },
                    new float[]
                    {
                        0f, 0f, 0f, 1.9753477E-06f, 5.221387E-06f, 7.5346593E-06f, 2.1955504E-05f, 3.078818E-05f, 3.396739E-05f, 0.00030299122f
                    },
                    new float[]{ 0.0003f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 4.376751E-06f, 4.6296296E-05f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5.995204E-05f }
                },
                [WallSet.Concrete] = new IReadOnlyList<float>[]
                {
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1.4467592E-05f, 5.787037E-05f },
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 8.680556E-06f, 1.3020834E-05f
                    },
                    new float[]
                    {
                        0f, 0f, 8.437964E-07f, 3.0140818E-06f, 3.5673515E-06f, 1.05386935E-05f, 1.5500993E-05f, 3.963953E-05f, 0.00011167966f
                    },
                    new float[]{ 0.0003f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 4.376751E-06f, 4.6296296E-05f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5.995204E-05f }
                },
                [WallSet.Outdoor] = new IReadOnlyList<float>[]
                {
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f,
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1.4467592E-05f, 4.185268E-05f, 4.9603175E-05f,
                        5.787037E-05f, 9.2364535E-05f, 0.00010504202f, 0.00011160714f, 0.00014880953f
                    },
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f,
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 8.680556E-06f, 1.3020834E-05f, 1.7507004E-05f, 5.008013E-05f, 5.151099E-05f, 5.952381E-05f, 7.329424E-05f,
                        7.7266486E-05f, 0.000100061574f, 0.00010281385f, 0.00011904762f, 0.00012090774f, 0.00013376593f, 0.00013477089f, 0.00014005603f,
                        0.00014546548f, 0.00026900184f, 0.00029296876f
                    },
                    new float[]
                    {
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 8.437964E-07f, 1.9753477E-06f, 3.0140818E-06f, 3.5673515E-06f, 5.221387E-06f,
                        7.5346593E-06f, 1.05386935E-05f, 1.5500993E-05f, 2.1955504E-05f, 3.078818E-05f, 3.396739E-05f, 3.963953E-05f, 0.00011167966f, 0.00030299122f
                    },
                    new float[]{ 0.0003f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 4.376751E-06f, 4.6296296E-05f },
                    new float[]{ 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5.995204E-05f }
                }
            },
            AreaExponent = 0.37872118f,
            SpawnerSizes = new int[]
            {
                10, 10, 13, 15, 15, 16, 24, 25, 26, 26, 27, 27, 27, 28, 28, 30, 30, 30, 33, 36, 37, 37, 37, 39, 39, 40, 40, 41, 42, 46, 48, 50, 51, 52, 54,
                55, 55, 56, 58, 59, 59, 60, 61, 64
            },
            ClosetsPerRoom = 0.09859155f,
            GeneratorsPerSite = new Dictionary<WallSet, float>{ [WallSet.Basement] = 1.65f, [WallSet.Concrete] = 1.8125f, [WallSet.Outdoor] = 1.65f },
            GeneratorsPerRoom = 1f,
            FightsPerScreen = 0.8197284f,
            SpawnerSpacing = 135f,
            SpawnerReach = 2340.8442f,
            ClimaxShare = 0.51574475f,
            ClimaxPositions = new float[]{ 0f, 0f, 0.0019877204f, 0.06811244f, 0.088776074f, 0.28523102f, 0.3442998f, 0.5137438f, 0.66696316f },
            EncountersPerFight = new int[]
            {
                1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 4
            },
            LeadShare = 0.6333333f,
            SkirmishesPerScreen = 1.1560272f,
            SkirmishShare = 0.034418102f
        },
        Economy = new EconomyModel()
        {
            CrateShares = new Dictionary<ItemCategory, float>
            {
                [ItemCategory.Health] = 0.23484848f, [ItemCategory.Armor] = 0.5483871f, [ItemCategory.Ammo] = 0.34418604f,
                [ItemCategory.Weapon] = 0.35714287f, [ItemCategory.Dynamite] = 0f, [ItemCategory.Money] = 0.19607843f, [ItemCategory.Implant] = 0f,
                [ItemCategory.Bonus] = 0f
            },
            PileSpots = new Dictionary<ItemCategory, IReadOnlyList<PartSpot>>
            {
                [ItemCategory.Health] = new PartSpot[]
                {
                    PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Wall,
                    PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center,
                    PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Corner, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Center,
                    PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center,
                    PartSpot.Wall, PartSpot.Wall, PartSpot.Corner, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Corner,
                    PartSpot.Wall, PartSpot.Corner, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall,
                    PartSpot.Wall, PartSpot.Corner, PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Center,
                    PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Wall
                },
                [ItemCategory.Armor] = new PartSpot[]
                {
                    PartSpot.Wall, PartSpot.Corner, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Center,
                    PartSpot.Center, PartSpot.Wall
                },
                [ItemCategory.Ammo] = new PartSpot[]
                {
                    PartSpot.Wall, PartSpot.Center, PartSpot.Corner, PartSpot.Wall, PartSpot.Corner, PartSpot.Center, PartSpot.Center, PartSpot.Center,
                    PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Center,
                    PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Center,
                    PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall,
                    PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Wall, PartSpot.Corner, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Wall,
                    PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Center, PartSpot.Corner, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall,
                    PartSpot.Wall, PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Wall, PartSpot.Center, PartSpot.Center,
                    PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Center, PartSpot.Wall, PartSpot.Wall
                },
                [ItemCategory.Weapon] = new PartSpot[]{ PartSpot.Center },
                [ItemCategory.Dynamite] = new PartSpot[]{ PartSpot.Center },
                [ItemCategory.Money] = new PartSpot[]
                {
                    PartSpot.Wall, PartSpot.Corner, PartSpot.Corner, PartSpot.Center, PartSpot.Center, PartSpot.Wall, PartSpot.Wall, PartSpot.Center,
                    PartSpot.Wall, PartSpot.Center, PartSpot.Corner, PartSpot.Corner, PartSpot.Center, PartSpot.Wall, PartSpot.Center
                },
                [ItemCategory.Implant] = new PartSpot[]{ PartSpot.Center },
                [ItemCategory.Bonus] = new PartSpot[]{ PartSpot.Center }
            },
            OffTourWeight = 2.529271f,
            ClosetItems = new ItemCategory[]
            {
                ItemCategory.Health, ItemCategory.Health, ItemCategory.Health, ItemCategory.Health, ItemCategory.Health, ItemCategory.Health,
                ItemCategory.Health, ItemCategory.Health, ItemCategory.Armor, ItemCategory.Armor, ItemCategory.Armor, ItemCategory.Armor, ItemCategory.Ammo,
                ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo,
                ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Ammo, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Money,
                ItemCategory.Money, ItemCategory.Money, ItemCategory.Money, ItemCategory.Implant, ItemCategory.Implant, ItemCategory.Implant
            },
            ClosetSizes = new int[]{ 1, 1, 1, 1, 1, 1, 1, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 5, 5, 5, 6, 6, 7, 8, 9, 12 },
            StockedSpawnClosets = 0.1f,
            SitePositions = new float[]
            {
                0.15003335f, 0.17634162f, 0.19778502f, 0.2878176f, 0.36049947f, 0.3842341f, 0.40286645f, 0.41054237f, 0.43951958f, 0.55968213f, 0.7462937f,
                0.82087725f, 0.88846904f, 0.8933188f, 0.92374414f, 0.9352443f, 0.9368983f, 0.97140384f, 0.98201954f, 0.98427224f
            },
            ChargeLead = 0.100519925f,
            StartBatchShare = 0.36363637f,
            CheckpointShare = 0.33333334f
        },
        FirstLevels = new FirstLevel[]{ new FirstLevel(OutdoorKind.Campaign, 0, 300) }
    };
}
