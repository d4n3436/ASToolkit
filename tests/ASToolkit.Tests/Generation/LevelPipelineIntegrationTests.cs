using System.Collections.Concurrent;
using System.Drawing;
using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Stages;
using ASToolkit.Generation.Style;
using Xunit;

namespace ASToolkit.Tests.Generation;

[Trait("Category", "Integration")]
public class LevelPipelineIntegrationTests
{
    private const float HitPointSlack = 0.1f;
    private const float AmmoProgressTolerance = 0.02f;
    private const float LateAmmoShare = 0.06f;
    private const int ImpossibleSites = 60;
    private const int FewAttempts = 2;
    private const float MonsterGap = 12;
    private const float HalfScreenWidth = 640;
    private const float BlastReach = 100;
    private const float GeneratorWallReach = 1.39f;
    private const float SiteFrontClearance = 57;
    private const float HalfScreenHeight = 360;
    private const int MixedFamily = 4;
    private const float MixedVariantMax = 0.82f;
    private const int LightestIntroduction = 2;
    private const float DecorFloorHeight = 5;
    private const float RoofHeight = 90;
    private const float BasementRoofShift = 17;
    private const float SpacingSlack = 1;
    private const float UnderShare = 0.33f;
    private const float DoorPanelReach = 50;
    private const int BreakerWallTraps = 16;

    [Fact]
    public void Generate_BothStyles_LayOutEveryLevel()
    {
        Assert.Equal(GeneratedLevels.Seeds * GenerationStyle.Campaign.LevelCount, GeneratedLevels.Campaign.Cases.Count);
        Assert.Equal(GeneratedLevels.Seeds * GenerationStyle.AddOn.LevelCount, GeneratedLevels.AddOn.Cases.Count);
    }

    [Fact]
    public void Generate_CampaignSeeds_ReachEveryObjective()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.Campaign.Cases.Values, generated => FindFaults(generated, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }

    [Fact]
    public void GenerateAddOn_Seeds_ReachEveryObjective()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.AddOn.Cases.Values, generated => FindFaults(generated, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }

    [Fact]
    public void Generate_CampaignSeeds_LeaveNoMoreRaisedPiecesUnsupportedThanTheCampaign()
    {
        var objects = GeneratedLevels.Campaign.Objects;
        var references = TestGameFolder.Originals;
        var campaign = OriginalLevels.CampaignLevels.Select(number => CountSupport(references.GetMap(new GameLevel(GameType.Campaign, number)), objects)).ToArray();
        var generated = new ConcurrentBag<(int Raised, int Unsupported)>();
        Parallel.ForEach(GeneratedLevels.Campaign.Cases.Values.Where(level => level.Number >= 2), level => generated.Add(CountSupport(level.Level.Map, objects)));

        float campaignShare = campaign.Sum(count => count.Unsupported) / (float)campaign.Sum(count => count.Raised);
        float generatedShare = generated.Sum(count => count.Unsupported) / (float)generated.Sum(count => count.Raised);
        Assert.InRange(generatedShare, 0, campaignShare);
    }

    [Fact]
    public void Generate_CampaignLabs_StandMonstersTriggersAndSitesInTheSecondWingSomeSitesInItsLockedRooms()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.Campaign.Cases.Values.Where(level => level.Level.Building == Building.UndergroundLab).OrderBy(level => level.Seed).ThenBy(level => level.Number))
        {
            var rooms = generated.Rooms;
            var sites = generated.Level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.DynamiteSite)
                .Select(sprite => generated.GetRoom(sprite.Position))
                .ToArray();

            if (sites.Any(room => room < 0 || !rooms[room].Role.HasFlag(RoomRole.SecondWing)))
            {
                broken.Add($"{generated.Name}: a site outside the second wing");
            }

            var fighters = generated.Level.Map.Sprites
                .Where(sprite => KnownObject.Monsters.Contains(sprite.Id) || KnownObject.Bosses.Contains(sprite.Id))
                .Select(sprite => generated.GetRoom(sprite.Position))
                .Concat(GetAmbushTriggers(generated).Select(trigger => generated.GetRoom(trigger.Center)));

            if (fighters.Any(room => room >= 0 && !generated.HoldsFights(rooms[room]) && !rooms[room].Role.HasFlag(RoomRole.Closet)))
            {
                broken.Add($"{generated.Name}: a monster or spawn trigger in the first wing");
            }

            if (sites.Length > 0 && rooms.Rooms.Any(room => room.Role.HasFlag(RoomRole.LockedSite)) && !sites.Any(room => room >= 0 && rooms[room].Role.HasFlag(RoomRole.LockedSite)))
            {
                broken.Add($"{generated.Name}: no site in a locked room");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_CampaignSeeds_StandSpawnTriggersWhereFightsStand()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.Campaign.Cases.Values.Where(level => level.IsInterior).OrderBy(level => level.Seed).ThenBy(level => level.Number))
        {
            var rooms = generated.Rooms;
            if (GetAmbushTriggers(generated).Any(trigger =>
            {
                int room = generated.GetRoom(trigger.Center);
                return room >= 0 && !generated.HoldsFights(rooms[room]);
            }))
            {
                broken.Add($"{generated.Name}: a spawn trigger where no fight may stand");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_NeverReleaseAnAmbushFromAnEarlierPhaseThanItsTrigger()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var rooms = generated.Rooms;
            int behind = generated.Level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.Spawner)
                .Select(sprite => (Spawner: generated.GetRoom(sprite.Position), SpawnerProgram.Parse(sprite.Payload.Span)?.Trigger))
                .Where(pair => pair.Trigger is not null)
                .Select(pair => (pair.Spawner, Trigger: generated.GetRoom(pair.Trigger!.Value.Center)))
                .Count(pair => pair is { Spawner: >= 0, Trigger: >= 0 } && (rooms[pair.Spawner].Role & RoomRole.Closet) == 0 && rooms[pair.Spawner].Phase < rooms[pair.Trigger].Phase);

            if (behind > 0)
            {
                broken.Add($"{generated.Name}: {behind} spawners in an earlier phase than their triggers");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_StandWhatABlastKillsWithinItsReachOfASite()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var map = generated.Level.Map;
            var sites = map.Sprites
                .Where(sprite => sprite.Id == KnownObject.DynamiteSite)
                .Select(sprite => new PointF(sprite.Position.AsVector2()))
                .ToArray();

            int far = map.Sprites
                .Where(sprite => sprite.Id.IsEndlessGenerator || sprite.Id == KnownObject.Spawner && !IsAmbushSpawner(sprite.Id, sprite.Payload))
                .Count(sprite => !sites.Any(site => MathF.Sqrt(MathF.Pow(site.X - sprite.Position.X, 2) + MathF.Pow(site.Y - sprite.Position.Y, 2)) < BlastReach));

            if (far > 0)
            {
                broken.Add($"{generated.Name}: {far} endless generators or their spawners beyond a blast's reach");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_StandGeneratorsByAFarWall()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(level => level.Analysis is not null))
        {
            var walls = generated.Walls;
            var rooms = generated.Rooms;
            int loose = generated.Level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.Generator)
                .Select(sprite => rooms.Grid.ToGrid(sprite.Position.AsVector2()))
                .Count(point => walls.FindNearestWall(point) is not { Side: WallSides.UpperBack or WallSides.UpperSlash, Distance: <= GeneratorWallReach });

            if (loose > 0)
            {
                broken.Add($"{generated.Name}: {loose} generators away from a far wall");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_KeepFloorPiecesAndPickupsAboveTheWallBelow()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(level => level.Analysis is not null))
        {
            var walls = generated.Walls;
            var clearance = generated.Model.GetWallClearance(generated.Level.WallSet);
            string[] low = generated.Level.Map.Sprites
                .Where(sprite => sprite.Id.Family is not null && sprite.Position.Z < 5 || sprite.Id.PickupCategory is not null)
                .Where(sprite => clearance.TryGetDrop(sprite.Id, out float drop, out float side) && walls.MeasureDrop(sprite.Position.AsVector2(), side, drop) < drop)
                .Select(sprite => $"{sprite.Id} at ({sprite.Position.X:F0}, {sprite.Position.Y:F0})")
                .ToArray();

            if (low.Length > 0)
            {
                broken.Add($"{generated.Name}: {string.Join(", ", low)}");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_KeepFurnitureOutOfFrontOfSites()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var map = generated.Level.Map;
            var sites = map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite).ToArray();
            string[] hidden = map.Sprites
                .Where(sprite => sprite.Id.Family is not (null or PieceFamily.Site or PieceFamily.Generator) && sprite.Id != KnownObject.TeleportPad && sprite.Position.Z < 5)
                .Where(sprite => sites.Any(site => sprite.Position.Y > site.Position.Y && MathF.Sqrt(MathF.Pow(sprite.Position.X - site.Position.X, 2) + MathF.Pow(sprite.Position.Y - site.Position.Y, 2)) < SiteFrontClearance))
                .Select(sprite => $"{sprite.Id} at ({sprite.Position.X:F0}, {sprite.Position.Y:F0})")
                .ToArray();

            if (hidden.Length > 0)
            {
                broken.Add($"{generated.Name}: {string.Join(", ", hidden)} in front of a site at {string.Join(", ", sites.Select(site => $"({site.Position.X:F0}, {site.Position.Y:F0})"))}");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_StandSpawnersOffTheScreenAroundTheirTriggers()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var rooms = generated.Rooms;
            int seen = generated.Level.Map.Sprites
                .Where(sprite => IsAmbushSpawner(sprite.Id, sprite.Payload))
                .Select(sprite => (sprite.Position, SpawnerProgram.Parse(sprite.Payload.Span)?.Trigger))
                .Where(pair =>
                {
                    int room = generated.GetRoom(pair.Position);
                    return pair.Trigger is not null && (room < 0 || (rooms[room].Role & RoomRole.Closet) == 0);
                })
                .Count(pair => Math.Abs(pair.Position.X - pair.Trigger!.Value.Center.X) < HalfScreenWidth + pair.Trigger.Value.Radius
                               && Math.Abs(pair.Position.Y - pair.Trigger.Value.Center.Y) < HalfScreenHeight + pair.Trigger.Value.Radius);

            if (seen > 0)
            {
                broken.Add($"{generated.Name}: {seen} spawners on the 1280x720 screen of a player inside their trigger");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_CapTheCommonestVariantOfAMixedFamily()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            int over = generated.Level.Fights.Count(fight => fight.Groups.SelectMany(group => group)
                .GroupBy(id => id.MonsterFamily)
                .Any(family => family.Count() >= MixedFamily && family.Distinct().Count() > 1 && family.GroupBy(id => id).Max(variant => variant.Count()) > MixedVariantMax * family.Count() + 1));

            if (over > 0)
            {
                broken.Add($"{generated.Name}: {over} fights mixing a family with one variant over {MixedVariantMax} of its monsters");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_PlaceEachPhasesPlannedHitPointsInStandingMonstersAndSpawners()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var rooms = generated.Rooms;
            var objects = generated.Objects;
            var planned = generated.Level.Fights
                .GroupBy(fight => rooms[fight.Room].Phase)
                .ToDictionary(phase => phase.Key, phase => phase.Sum(fight => fight.HitPoints));

            var kinds = generated.Level.Fights
                .SelectMany(fight => fight.Groups.SelectMany(group => group))
                .ToHashSet();

            var map = generated.Level.Map;
            var placed = map.Sprites
                .Where(sprite => kinds.Contains(sprite.Id))
                .Select(sprite => (Phase: GetPhase(sprite.Position.X, sprite.Position.Y), HitPoints: GetHitPoints(sprite.Id)))
                .Concat(map.Sprites
                    .Where(sprite => sprite.Id == KnownObject.Spawner)
                    .Select(sprite => (sprite.Position, Session: SpawnerProgram.Parse(sprite.Payload.Span)))
                    .Where(pair => pair.Session?.Trigger is not null)
                    .Select(pair => (Phase: GetPhase(pair.Position.X, pair.Position.Y), HitPoints: pair.Session!.Monsters.Sum(GetHitPoints))))
                .GroupBy(pair => pair.Phase)
                .ToDictionary(phase => phase.Key, phase => phase.Sum(pair => pair.HitPoints));

            int target = generated.Level.Budget!.TargetHitPoints;
            int total = planned.Values.Sum();
            if (Math.Abs(total - target) > HitPointSlack * target)
            {
                broken.Add($"{generated.Name}: target {target}, planned {total}");
            }

            foreach ((int phase, int hitPoints) in planned.Where(pair => Math.Abs(placed.GetValueOrDefault(pair.Key) - pair.Value) > HitPointSlack * pair.Value))
            {
                broken.Add($"{generated.Name} phase {phase}: planned {hitPoints}, placed {placed.GetValueOrDefault(phase)}");
            }

            continue;

            int GetPhase(float x, float y)
            {
                int room = generated.GetRoom(x, y);
                return room >= 0 ? rooms[room].Phase : -1;
            }

            int GetHitPoints(KnownObject id) => id.IsEndlessGenerator || !objects.Contains(id) ? 0 : objects[id].MaxHp;
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_StandMonstersTwelvePixelsApart()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var kinds = generated.Level.Fights.SelectMany(fight => fight.Groups.SelectMany(group => group)).ToHashSet();
            var monsters = generated.Level.Map.Sprites
                .Where(sprite => kinds.Contains(sprite.Id))
                .Select(sprite => new PointF(sprite.Position.AsVector2()))
                .ToArray();

            int close = monsters.Select((monster, index) => monsters.Skip(index + 1).Count(other => Distance(monster, other) < MonsterGap)).Sum();
            if (close > 0)
            {
                broken.Add($"{generated.Name}: {close} monster pairs under {MonsterGap} px apart");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_Campaign_IntroducesTheFirstMonsterLevelsKindsInPlacedFightsNoHarderThanItsMedian()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(entry => entry.Style == "campaign"))
        {
            var firstLevels = generated.Model.Campaign.Monsters.ToDictionary(kind => kind.Id, kind => kind.FirstLevel);
            if (generated.Number != firstLevels.Values.Min())
                continue;

            var fights = generated.Level.Fights
                .Where(fight => !fight.IsSkirmish)
                .OrderBy(fight => fight.Order)
                .ToArray();

            float median = fights
                .Select(fight => (float)fight.HitPoints)
                .Order()
                .ElementAtOrDefault(fights.Length / 2);

            foreach (var kind in fights.SelectMany(fight => fight.Groups.SelectMany(group => group)).Distinct().Where(kind => firstLevels.GetValueOrDefault(kind) == generated.Number))
            {
                var first = fights.First(fight => fight.Groups.Any(group => group.Contains(kind)));
                int single = generated.Objects.Contains(kind) ? generated.Objects[kind].MaxHp : 0;
                bool isAmbush = first.Trigger is not null;
                if (isAmbush || first.HitPoints > median + LightestIntroduction * single)
                {
                    broken.Add($"{generated.Name}: {kind} first in {(isAmbush ? "an ambush" : "a group")} of {first.HitPoints} hit points, the median {median}");
                }
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_CampaignBlackouts_StandTheTriggerInsideTheEntranceAwayFromItsDoor()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.Campaign.Cases.Values.Where(level => level.Level.Script.Blackout is not null).OrderBy(level => level.Seed).ThenBy(level => level.Number))
        {
            var rooms = generated.Rooms;
            if (!rooms.TryFindRoom(RoomRole.Trigger, out int trigger))
            {
                broken.Add($"{generated.Name}: no trigger room");
                continue;
            }

            var hops = Level.MeasureHops(rooms.TryFindRoom(RoomRole.Start, out int start) ? [start] : [0], rooms.Doors.Select(door => new ASToolkit.Generation.Model.RoomPair(door.A, door.B)));
            var entrance = rooms.Doors
                .Where(door => door.A == trigger || door.B == trigger)
                .MinBy(door => hops.GetValueOrDefault(door.GetOther(trigger), int.MaxValue));

            var edges = entrance.GetEdges();
            var doorway = (rooms.Grid.ToWorld(edges[0].At) + rooms.Grid.ToWorld(edges[^1].End)) / 2;
            (var point, int radius) = generated.Level.Script.Blackout!.Value;
            bool inside = generated.GetRoom(point) == trigger;
            float distance = Distance(point, new PointF(doorway));
            if (!inside || distance <= radius)
            {
                broken.Add($"{generated.Name}: trigger {(inside ? "reaching its door" : "outside the trigger room")}");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_AttachEveryClosetToARoom()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var rooms = generated.Rooms;
            foreach (var closet in rooms.Rooms.Where(room => room.Role.HasFlag(RoomRole.Closet)))
            {
                if (!rooms.Doors.Any(door => (door.A == closet.Id || door.B == closet.Id) && !rooms[door.GetOther(closet.Id)].Role.HasFlag(RoomRole.Closet)))
                {
                    broken.Add($"{generated.Name}: closet {closet.Id} opens only into other closets");
                }
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_KeepBreakableWallsWithinTheBreakerScriptsArray()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(level => level.Level.Map.Sprites.Any(sprite => sprite.Id == KnownObject.BreakerOff)))
        {
            int walls = generated.Level.Map.Sprites.Count(sprite => sprite.Id == KnownObject.BreakableWall);
            if (walls > BreakerWallTraps)
            {
                broken.Add($"{generated.Name}: {walls} breakable walls");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Build_MoreSitesThanFit_TriesEveryAttemptThenThrows()
    {
        var objects = TestGameFolder.Objects;
        var pipeline = new LevelPipeline(StyleModel.Create(GenerationStyle.Campaign, objects), objects) { MaxAttempts = FewAttempts };
        var brief = pipeline.PlanCampaign(1).Levels[5] with { DynamiteSites = ImpossibleSites };

        var error = Assert.Throws<InvalidOperationException>(() => _ = pipeline.Build(brief, 1));

        Assert.Contains($"in {FewAttempts} attempts", error.Message);
    }

    [Fact]
    public void Generate_BothStyles_KeepEveryDoorwayFrontEmpty()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var grid = generated.Rooms.Grid;
            var doorways = generated.Rooms.Doors
                .Where(door => door.Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.Lock or DoorStyle.Fence)
                .Select(door => door.GetEdges())
                .Select(edges => new DoorwayLine(grid.ToWorld(edges[0].At), grid.ToWorld(edges[^1].End)))
                .ToArray();

            var objects = generated.Objects;
            var blocked = generated.Level.Map.Sprites.Where(sprite => (sprite.Id.Family is not null || sprite.Id.IsPickup) && !sprite.Id.IsDoor && !sprite.Id.IsAttached && sprite.Id != KnownObject.ElectricPanel
                && doorways.Any(doorway => Occupancy.IsInDoorFront(doorway, sprite.Position.AsVector2(), objects.Contains(sprite.Id) ? 0.5f * MathF.Max(objects[sprite.Id].Size.X, objects[sprite.Id].Size.Y) : 0))).ToArray();
            if (blocked.Length > 0)
            {
                broken.Add($"{generated.Name}: {string.Join(", ", blocked.Select(sprite => $"{sprite.Id} at {sprite.Position.X:0},{sprite.Position.Y:0} z {sprite.Position.Z:0}"))} in front of a doorway");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_KeepPickupsApart()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var pickups = generated.Level.Map.Sprites
                .Where(sprite => sprite.Id.IsPickup)
                .Select(sprite => sprite.Position.AsVector2())
                .ToArray();

            int close = pickups.Select((point, index) => pickups.Skip(index + 1).Count(other => Vector2.Distance(other, point) < Occupancy.PickupGap)).Sum();
            if (close > 0)
            {
                broken.Add($"{generated.Name}: {close} pickup pairs under {Occupancy.PickupGap} px apart");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_CrowdNoRoomPastTheDensestOriginalOfItsKind()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var rooms = generated.Rooms;
            var grid = rooms.Grid;
            var flow = new Flow(rooms, grid, []);
            float unitPixels = 2 * grid.Step.X * grid.Step.Y * grid.UnitCells * grid.UnitCells;
            var standing = generated.Level.Map.Sprites
                .Where(sprite => KnownObject.Monsters.Contains(sprite.Id))
                .Select(sprite => generated.GetRoom(sprite.Position))
                .Where(room => room >= 0)
                .CountBy(room => room);

            foreach (var (id, count) in standing)
            {
                var room = rooms[id];
                float area = room.Cells.Count * unitPixels;
                int most = (int)(area * generated.Model.Encounters.GetStandingDensities(generated.Level.WallSet, flow.IsLong(room), area)[^1]) + 1;
                if (count > most)
                {
                    broken.Add($"{generated.Name} room {id}: {count} standing monsters, at most {most}");
                }
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_PlaceEveryPickupAndWeaponOfTheBudget()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases())
        {
            var budget = generated.Level.Budget!;
            var wanted = budget.Items
                .Where(pair => pair.Key != KnownObject.Dynamite)
                .SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value))
                .Concat(generated.Brief.Weapons)
                .CountBy(item => item.PickupCategory!.Value)
                .ToDictionary();

            var placed = generated.Level.Map.Sprites
                .Select(sprite => sprite.Id == KnownObject.Crate ? CratePayload.GetItem(sprite.Payload.Span) : sprite.Id)
                .Where(id => id.IsPickup && id != KnownObject.Dynamite)
                .CountBy(id => id.PickupCategory!.Value)
                .ToDictionary();

            foreach (var category in wanted.Keys.Union(placed.Keys).Where(category => wanted.GetValueOrDefault(category) != placed.GetValueOrDefault(category)))
            {
                broken.Add($"{generated.Name}: {category} {placed.GetValueOrDefault(category)} of {wanted.GetValueOrDefault(category)}");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_LayEachNewWeaponAfterSomeOfItsAmmunition()
    {
        var broken = new List<string>();
        int checkedWeapons = 0;
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(level => level.Analysis is not null))
        {
            var elements = generated.Analysis!.Elements;
            foreach (var weapon in elements.Where(element => generated.Brief.NewWeapons.Contains(element.Id)))
            {
                float[] ammo = elements
                    .Where(element => element.Item == weapon.Id.WeaponAmmo)
                    .Select(element => element.Progress)
                    .ToArray();

                if (ammo.Length == 0)
                {
                    continue;
                }

                checkedWeapons++;
                if (ammo.Min() >= weapon.Progress + AmmoProgressTolerance)
                {
                    broken.Add($"{generated.Name}: {weapon.Id} before its ammunition");
                }
            }
        }

        Assert.True(broken.Count <= checkedWeapons * LateAmmoShare, $"{broken.Count} of {checkedWeapons} new weapons come before all their ammunition:{Environment.NewLine}{string.Join(Environment.NewLine, broken)}");
    }

    [Fact]
    public void Generate_BothStyles_LayEnoughChargesBeforeEverySiteInPlayOrder()
    {
        var broken = new List<string>();
        foreach (var generated in GeneratedLevels.GetInteriorCases().Where(level => level.Analysis is not null))
        {
            var objectives = generated.Analysis!.Objectives;
            var charges = objectives.Where(objective => objective.Kind == ObjectiveKind.Dynamite).ToArray();
            var sites = objectives
                .Where(objective => objective.Kind == ObjectiveKind.DynamiteSite)
                .OrderBy(site => site.Progress)
                .ToArray();

            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                int before = charges.Count(charge => charge.Progress <= site.Progress);
                if (before <= i)
                {
                    broken.Add($"{generated.Name}: site {i + 1} with {before} charges before it");
                    break;
                }
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_SameSeedTwice_WritesTheSameFiles()
    {
        var pipeline = GeneratedLevels.Campaign.Pipeline;
        string folder = Directory.CreateTempSubdirectory().FullName;
        string first = Path.Combine(folder, "a.map");
        string second = Path.Combine(folder, "b.map");
        pipeline.Generate(3, 6).Write(first);
        pipeline.Generate(3, 6).Write(second);
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        Assert.Equal(File.ReadAllBytes(Path.ChangeExtension(first, ".lgc")), File.ReadAllBytes(Path.ChangeExtension(second, ".lgc")));
    }

    internal static TriggerArea[] GetAmbushTriggers(GeneratedCase generated) => generated.Level.Map.Sprites
        .Where(sprite => IsAmbushSpawner(sprite.Id, sprite.Payload))
        .Select(sprite => SpawnerProgram.Parse(sprite.Payload.Span)?.Trigger)
        .Where(trigger => trigger is not null)
        .Select(trigger => trigger!.Value)
        .ToArray();

    internal static void FindDecorFaults(GeneratedCase generated, ConcurrentBag<string> faults)
    {
        string name = generated.Name;
        var objects = generated.Objects;
        var relations = generated.Model.Relations;
        var wallSet = generated.Level.WallSet;
        var rooms = generated.Rooms;
        var grid = rooms.Grid;
        var map = generated.Level.Map;
        var decor = map.Sprites.Where(sprite => sprite.Id.IsDecor).ToArray();
        var blocking = decor.Where(sprite => objects.GetBlocking(sprite.Id) != BlockingClass.WalkThrough).ToArray();
        var floor = blocking.Where(sprite => sprite.Position.Z < DecorFloorHeight).ToArray();
        var doorways = rooms.Doors
            .Where(door => door.Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.Fence)
            .Select(door => door.GetEdges())
            .Select(edges => new DoorwayLine(grid.ToWorld(edges[0].At), grid.ToWorld(edges[^1].End)))
            .ToArray();

        var doors = map.Sprites.Where(sprite => sprite.Id == KnownObject.SmallDoorWall).ToArray();
        foreach (var sprite in floor.Concat(decor.Where(sprite => sprite.Id.IsWallMounted))
                     .Where(sprite => sprite.Id != KnownObject.ElectricPanel || !doors.Any(door => Distance(new PointF(door.Position.AsVector2()), new PointF(sprite.Position.AsVector2())) < DoorPanelReach)))
        {
            var blockingClass = sprite.Id.IsWallMounted ? BlockingClass.Hittable : objects.GetBlocking(sprite.Id);
            float? clearance = relations.GetDoorClearance(wallSet, blockingClass) - SpacingSlack;
            if (clearance is not null && doorways.Any(doorway => sprite.Position.AsVector2().MeasureDistanceToSegment(doorway.From, doorway.To) < clearance))
            {
                faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands within {clearance:0} px of a doorway");
            }
        }

        foreach (var sprite in blocking)
        {
            ref readonly var obj = ref objects[sprite.Id];
            bool raised = sprite.Position.Z >= DecorFloorHeight;
            foreach (var other in blocking.Where(other => !ReferenceEquals(other, sprite) && other.Position.Z >= DecorFloorHeight == raised))
            {
                ref readonly var otherObj = ref objects[other.Id];
                float spacing = relations.GetSpacing(wallSet, sprite.Id, other.Id, raised);
                if (Math.Abs(other.Position.X - sprite.Position.X) < spacing * (obj.Size.X + otherObj.Size.X) - SpacingSlack
                    && Math.Abs(other.Position.Y - sprite.Position.Y) < spacing * (obj.Size.Y + otherObj.Size.Y) - SpacingSlack)
                {
                    faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands inside {other.Id}");
                    break;
                }
            }
        }

        foreach (var pickup in map.Sprites.Where(sprite => sprite.Id.IsPickup))
        {
            var under = floor.FirstOrDefault(sprite => objects.Contains(sprite.Id)
                && Math.Abs(pickup.Position.X - sprite.Position.X) <= objects[sprite.Id].Size.X * UnderShare && Math.Abs(pickup.Position.Y - sprite.Position.Y) <= objects[sprite.Id].Size.Y * UnderShare);
            if (under is not null)
            {
                faults.Add($"{name}: {pickup.Id} at ({pickup.Position.X:0}, {pickup.Position.Y:0}) lies under {under.Id}");
            }
        }

        float shift = wallSet == WallSet.Basement ? BasementRoofShift : 0;
        foreach (var roof in map.Sprites.Where(sprite => sprite is { Id: KnownObject.Earth, Position.Z: >= RoofHeight }))
        {
            int room = generated.GetRoom(roof.Position.X, roof.Position.Y - shift);
            if (room >= 0 && (rooms[room].Role & RoomRole.Closet) == 0)
            {
                faults.Add($"{name}: roof at ({roof.Position.X:0}, {roof.Position.Y:0}) covers floor");
            }
        }
    }

    private static bool IsAmbushSpawner(KnownObject id, ReadOnlyMemory<byte> payload)
    {
        var session = id == KnownObject.Spawner ? SpawnerProgram.Parse(payload.Span) : null;
        return id == KnownObject.Spawner && (session is null || !session.Monsters.Any() || session.Monsters.Any(monster => !monster.IsEndlessGenerator));
    }

    private static void FindFaults(GeneratedCase generated, ConcurrentBag<string> faults)
    {
        string name = generated.Name;
        var analysis = generated.Analysis;
        if (generated.IsWalked && analysis is null)
        {
            faults.Add($"{name}: no route");
            return;
        }

        if (analysis is not null && analysis.Unreached.Count > 0)
        {
            faults.Add($"{name}: objectives left unreached: {string.Join(", ", analysis.Unreached.Select(objective => objective.Kind))}");
        }

        if (analysis is not null && generated.Level.WallSet != WallSet.Outdoor && analysis.Legs.Any(leg => (leg.Relaxed & (ClosedGates.BreakableWalls | ClosedGates.Doors | ClosedGates.Fences)) != 0))
        {
            faults.Add($"{name}: legs that open walls, doors or fences the plan does not open: {string.Join(", ", analysis.Legs.Select(leg => leg.Relaxed).Distinct())}");
        }

        foreach (var sprite in generated.Level.Map.Sprites.Where(sprite => sprite.Payload.Length < 8))
        {
            faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) has {sprite.Payload.Length} payload bytes");
        }

        if (generated.IsInterior)
        {
            foreach (var sprite in generated.Level.Map.Sprites.Where(sprite => sprite.Id.IsDecor && sprite.Position.Z < DecorFloorHeight && generated.GetRoom(sprite.Position) < 0))
            {
                faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands off the floor");
            }

            var rooms = generated.Rooms;
            if (rooms.Doors.Any(door => door.Style == DoorStyle.Fence) && rooms.TryFindRoom(RoomRole.Key, out int key))
            {
                var held = generated.Level.Map.Sprites
                    .Where(sprite => sprite.Id == KnownObject.Generator)
                    .Select(sprite => generated.GetRoom(sprite.Position))
                    .ToHashSet();

                int[] generatorRooms = rooms.Rooms
                    .Where(room => room.Role.HasFlag(RoomRole.GateRoom))
                    .Select(room => room.Id)
                    .DefaultIfEmpty(key)
                    .ToArray();

                foreach (int room in generatorRooms.Where(room => !held.Contains(room)))
                {
                    faults.Add($"{name}: generator room {room} holds no generator");
                }
            }
        }

        if (analysis is null)
        {
            return;
        }

        int sites = analysis.Elements.Count(element => element.Kind == ElementKind.DynamiteSite);
        int charges = analysis.Elements.Count(element => element.Item == KnownObject.Dynamite);
        if (generated.Number > 1 && charges != sites)
        {
            faults.Add($"{name}: {charges} charges for {sites} sites");
        }
    }

    private static PointF ToPoint(Vector2 point) => new(point.X, point.Y);

    private static bool HasSupport(ObjectTable objects, MergedMapSprite[] sprites, MergedMapSprite sprite) =>
        sprites.Any(other => other.Position.Z < sprite.Position.Z - 2 && objects.Contains(other.Id) && objects[other.Id].Size.Z >= 5
            && Math.Abs(other.Position.X - sprite.Position.X) <= objects[other.Id].Size.X + 6 && Math.Abs(other.Position.Y - sprite.Position.Y) <= objects[other.Id].Size.Y + 6);

    private static (int Raised, int Unsupported) CountSupport(MapResourceBuilder map, ObjectTable objects)
    {
        var decor = map.Sprites.Where(sprite => sprite.Id.IsDecor).ToArray();
        int raised = 0;
        int unsupported = 0;
        for (int i = 0; i < decor.Length; i++)
        {
            var sprite = decor[i];
            if (sprite.Id.Family is null || sprite.Id.IsWallMounted || sprite.Position.Z < DecorFloorHeight)
            {
                continue;
            }

            raised++;
            if (!HasSupport(objects, decor, sprite))
            {
                unsupported++;
            }
        }

        return (raised, unsupported);
    }

    private static float Distance(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
