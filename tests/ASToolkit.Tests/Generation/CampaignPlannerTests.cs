using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Style;
using Xunit;

namespace ASToolkit.Tests.Generation;

public class CampaignPlannerTests
{
    private const int Seeds = 200;

    private static readonly KnownObject[] Weapons =
    [
        KnownObject.Shotgun, KnownObject.GrenadeLauncher, KnownObject.Minigun, KnownObject.RocketLauncher,
        KnownObject.FreezeRifle, KnownObject.PlasmaRifle, KnownObject.FlameThrower, KnownObject.MagmaMinigun
    ];

    private static readonly int[] Prices = [200, 350, 1000, 2500, 4800, 8000, 15800, 25400];

    [Fact]
    public void Plan_SameSeed_DrawsTheSameBriefs()
    {
        var planner = new CampaignPlanner(CreateModel());

        var first = planner.PlanCampaign(new Random(7)).Levels;
        var second = planner.PlanCampaign(new Random(7)).Levels;

        Assert.Equal(first.Select(Describe), second.Select(Describe));
    }

    [Fact]
    public void Plan_Seeds_NeverLowerHitPointsOrEndMoney()
    {
        var planner = new CampaignPlanner(CreateModel());
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            var indoor = levels.Skip(1).ToArray();
            Assert.All(indoor.Zip(indoor.Skip(1)), pair => Assert.True(pair.Second.HitPoints >= pair.First.HitPoints));
            var paid = levels.SkipLast(1).ToArray();
            Assert.All(paid.Zip(paid.Skip(1)), pair => Assert.True(pair.Second.EndMoney >= pair.First.EndMoney));
            Assert.Equal(0, levels[^1].EndMoney);
        }
    }

    [Fact]
    public void Plan_Seeds_KeepRoomsWithinTheFittedRatesAndMaximum()
    {
        var model = CreateModel();
        var planner = new CampaignPlanner(model);
        foreach (var brief in Enumerable.Range(1, Seeds).SelectMany(seed => planner.PlanCampaign(new Random(seed)).Levels.Skip(1)))
        {
            var range = model.RoomRates[brief.WallSet];
            double rooms = brief.FloorPixels / 1_000_000.0;

            int most = brief.WallSet == WallSet.Basement ? 28 : model.MaxRooms[brief.WallSet];
            Assert.InRange(brief.Rooms, 4, Math.Max(4, most));
            if (brief.WallSet == WallSet.Basement)
            {
                Assert.InRange(brief.Rooms, brief.IsIntro ? 9 : 19, brief.IsIntro ? 14 : brief.GateStyle switch { LevelStyle.LockedDoors => 24, LevelStyle.Ungated => 22, _ => 28 });
                continue;
            }

            Assert.InRange(brief.Rooms, Math.Min(Math.Floor(rooms * Math.Exp(range.Min)), most), Math.Max(4, Math.Ceiling(rooms * Math.Exp(range.Max))));
        }
    }

    [Fact]
    public void Plan_Seeds_OpenWithTheLabGatesThenPutBuildingsAndGatesInTheirOrder()
    {
        var model = CreateModel();
        var planner = new CampaignPlanner(model);
        var buildingOrder = model.Buildings
            .Select(share => share.Building)
            .ToArray();

        var basementOrder = new[] { LevelStyle.LockedDoors, LevelStyle.Blackout, LevelStyle.Ungated };
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            Assert.Equal(Building.Grounds, levels[0].Building);

            int[] buildings = levels
                .Skip(1)
                .Select(brief => buildingOrder.IndexOf(brief.Building))
                .ToArray();

            Assert.Equal(buildings.Order(), buildings);
            Assert.Contains(Building.UndergroundLab, levels.Select(brief => brief.Building));
            Assert.Contains(Building.Warehouse, levels.Select(brief => brief.Building));
            Assert.All(levels, brief => Assert.Equal(GetExpectedWallSet(brief.Building), brief.WallSet));

            Assert.Equal([LevelStyle.LockedDoors, LevelStyle.LockedDoors, LevelStyle.Blackout], levels.Skip(1).Take(3).Select(brief => brief.GateStyle));
            Assert.All(levels.Skip(1).Take(3), brief => Assert.Equal(Building.UndergroundLab, brief.Building));
            Assert.Equal([true, false, false], levels.Skip(1).Take(3).Select(brief => brief.IsIntro));

            int[] basementGates = levels
                .Skip(4)
                .Where(brief => brief.WallSet == WallSet.Basement)
                .Select(brief => basementOrder.IndexOf(brief.GateStyle))
                .ToArray();

            Assert.Equal(basementGates.Order(), basementGates);
        }
    }

    [Fact]
    public void Plan_Seeds_BringWeaponsInPriceOrderOnceTheyAreAffordable()
    {
        var model = CreateModel();
        var planner = new CampaignPlanner(model);
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            var brought = levels
                .SelectMany(brief => brief.NewWeapons)
                .ToArray();

            Assert.Equal(Weapons.Take(brought.Length), brought);
            int earned = 0;
            int owned = 0;
            foreach (var brief in levels)
            {
                owned += brief.NewWeapons.Count;
                Assert.All(brief.NewWeapons, weapon => Assert.True(earned >= model.Affordability * model.WeaponPrices[weapon]));
                Assert.All(brief.Weapons, weapon => Assert.Contains(weapon, Weapons.Take(owned)));
                Assert.All(brief.Pickups.Keys.Where(id => id.IsAmmo), ammo => Assert.Contains(ammo, Weapons.Take(owned + 1).Select(weapon => weapon.WeaponAmmo!.Value)));
                int cash = brief.Level == 1 ? model.FirstLevels.Single(level => level.Kind == brief.OutdoorKind).Money : brief.Pickups.GetValueOrDefault(KnownObject.Money) * model.CashValue;
                earned += brief.EndMoney + cash;
            }
        }
    }

    [Fact]
    public void Plan_Seeds_BuildLevelOneOutdoorsOnly()
    {
        var planner = new CampaignPlanner(CreateModel());
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            Assert.Equal(OutdoorKind.Campaign, levels[0].OutdoorKind);
            Assert.All(levels.Skip(1), brief => Assert.Null(brief.OutdoorKind));
        }
    }

    [Fact]
    public void Plan_Seeds_BringMonsterKindsAndBossesOnlyFromTheirFirstLevel()
    {
        var model = CreateModel();
        var first = model.Monsters.Concat(model.Bosses).ToDictionary(kind => kind.Id, kind => kind.FirstLevel);
        var planner = new CampaignPlanner(model);
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            Assert.All(levels.Skip(1), brief =>
            {
                Assert.NotEmpty(brief.Monsters);
                Assert.All(brief.Monsters.Keys.Concat(brief.Bosses), kind => Assert.True(first[kind] <= brief.Level, $"{kind} on level {brief.Level}"));
                Assert.All(brief.NewMonsters, kind => Assert.Equal(brief.Level, first[kind]));
                Assert.True(brief.Level > model.Monsters.Min(kind => kind.FirstLevel) || brief.NewMonsters.Count == 0);
            });
        }
    }

    [Fact]
    public void Plan_Seeds_StandMountedCannonsOnWarehouseLevelsSevenAndEightOnly()
    {
        var planner = new CampaignPlanner(CreateModel());
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            Assert.All(levels, brief => Assert.Equal(brief is { Building: Building.Warehouse, Level: 7 or 8 } ? 1 : 0, brief.MountedCannons));
        }
    }

    [Fact]
    public void Plan_Seeds_BuildLabsOnLevelsTwoToFiveWarehousesAfterAndNeverRepeatASecondWing()
    {
        var planner = new CampaignPlanner(CreateModel());
        foreach (var levels in Enumerable.Range(1, Seeds).Select(seed => planner.PlanCampaign(new Random(seed)).Levels))
        {
            Assert.All(levels.Where(brief => brief.Level >= 2), brief => Assert.Equal(brief.Level < 6 ? Building.UndergroundLab : Building.Warehouse, brief.Building));
            var wings = levels
                .Where(brief => brief.Building == Building.UndergroundLab)
                .Select(brief => brief.SecondWing)
                .ToArray();

            Assert.All(wings, wing => Assert.NotNull(wing));
            Assert.Equal(wings.Length, wings.Distinct().Count());
        }
    }

    private static string Describe(LevelBrief brief) =>
        $"{brief.Level} {brief.Building} {brief.WallSet} {brief.GateStyle} {brief.HitPoints} {brief.SpawnedShare} {brief.FloorPixels} {brief.SecretClosets} {string.Join(",", brief.Weapons)} "
        + $"{string.Join(",", brief.Pickups.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:{pair.Value}"))} {brief.EndMoney} {brief.OutdoorKind}";

    private static LinearFit Line(float intercept, float slope, float spread) => new(intercept, slope, spread);

    private static CampaignModel CreateModel() => new()
    {
        LevelCount = GenerationStyle.Campaign.LevelCount,
        CashValue = 50,
        HitPoints = Line(-9.91f, 0.8f, 0.39f),
        HitPointDensities = new ValueRange<float>(-8.48f, -2.22f),
        LastHitPointDensity = -2.78f,
        SpawnedShare = Line(-3.4f, 0.76f, 1.4f),
        FloorPixels = new WallSetLine(13.9f, 0.35f, -1.1f, 0.23f),
        Rooms = new WallSetLine(2.0f, -0.1f, -0.5f, 0.2f),
        RoomRates = new Dictionary<WallSet, ValueRange<float>> { [WallSet.Basement] = new(1.2f, 2.2f), [WallSet.Concrete] = new(0.3f, 1.6f) },
        MaxRooms = new Dictionary<WallSet, int> { [WallSet.Basement] = 38, [WallSet.Concrete] = 29 },
        EndMoney = Line(4.2f, 0.75f, 0.45f),
        Buildings = [
            new BuildingShare(Building.UndergroundLab, 0.5f, 0.19f, 4, IsRequired: true),
            new BuildingShare(Building.Warehouse, 0.5f, 0.69f, 4, IsRequired: true)
        ],
        Gates = new Dictionary<WallSet, IReadOnlyList<GateShare>>
        {
            [WallSet.Basement] = [new GateShare(LevelStyle.LockedDoors, 0.5f), new GateShare(LevelStyle.Blackout, 0.25f), new GateShare(LevelStyle.Ungated, 0.25f)],
            [WallSet.Concrete] = [new GateShare(LevelStyle.Fenced, 1)]
        },
        Weapons = Weapons,
        WeaponPrices = Weapons.Zip(Prices).ToDictionary(pair => pair.First, pair => pair.Second),
        WeaponLevels = Line(0.64f, 1.02f, 1.38f),
        Affordability = 0.5f,
        RepeatedWeapons = Line(0.3f, 0.1f, 1),
        PickupRates = new Dictionary<ItemCategory, LinearFit>
        {
            [ItemCategory.Health] = Line(5.5f, -0.36f, 1.3f),
            [ItemCategory.Armor] = Line(0.5f, 0.03f, 0.2f),
            [ItemCategory.Ammo] = Line(8, -0.41f, 3),
            [ItemCategory.Money] = Line(12.5f, -1.4f, 1.6f)
        },
        PickupShares = new Dictionary<KnownObject, LinearFit>
        {
            [KnownObject.Health] = Line(1.1f, -0.12f, 0.1f),
            [KnownObject.BigHealth] = Line(0, 0.08f, 0.1f),
            [KnownObject.GreenArmor] = Line(1, -0.1f, 0.1f),
            [KnownObject.RedArmor] = Line(-0.5f, 0.1f, 0.1f)
        },
        Monsters =
        [
            new MonsterKind(KnownObject.Monster1, 2, 3), new MonsterKind(KnownObject.YellowMonster1, 3, 8), new MonsterKind(KnownObject.Monster2, 3, 10),
            new MonsterKind(KnownObject.Slug, 5, 20), new MonsterKind(KnownObject.WeaponMonster, 6, 60), new MonsterKind(KnownObject.TankWeaponMonster, 8, 400)
        ],
        MonsterHitPoints = Line(0.33f, 0.54f, 1.05f),
        Bosses = [new MonsterKind(KnownObject.Boss1, 3, 1000), new MonsterKind(KnownObject.Boss4, 5, 3000)],
        AmmoAges = [0.1f, 0.3f, 0.1f, 0.15f, 0.2f, 0.05f, 0.1f],
        SecretClosets = new LinearFit(1.4f, 0, 0.4f),
        DynamiteSites = Enum.GetValues<LevelStyle>().ToDictionary(gate => gate, _ => new LinearFit(0.5f, 0.1f, 0.3f)),
        MaxDynamiteSites = Enum.GetValues<LevelStyle>().ToDictionary(gate => gate, _ => 6),
        FirstLevels = [new FirstLevel(OutdoorKind.Campaign, 0, 300)]
    };

    private static WallSet GetExpectedWallSet(Building building) => building switch
    {
        Building.Grounds => WallSet.Outdoor,
        Building.Warehouse or Building.Prison => WallSet.Concrete,
        _ => WallSet.Basement
    };
}
