using System.Collections.Concurrent;
using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Reference;
using ASToolkit.Core;
using Xunit;

namespace ASToolkit.Tests.Generation;

[Trait("Category", "Integration")]
public class LevelGeneratorIntegrationTests
{
    private const float HitPointSlack = 0.1f;
    private const float MonsterGap = 12;
    private const float HalfScreenWidth = 640;
    private const float BlastReach = 100;
    private const float GeneratorWallReach = 1;
    private const float SiteFrontClearance = 57;
    private const float HalfScreenHeight = 360;
    private const int MixedFamily = 4;
    private const float MixedVariantMax = 0.82f;
    private const int LightestIntroduction = 2;
    private const float DecorFloorHeight = 5;
    private const float RoofHeight = 90;
    private const float BasementRoofShift = 17;
    private const float SpacingSlack = 1;
    private const float DoorPanelReach = 50;

    [Fact]
    public void Generate_CampaignSeeds_ReachEveryObjective()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.CampaignLevels, pair => FindFaults(pair.Value, $"seed {pair.Key.Seed} level {pair.Key.Level}", broken));

        Assert.Empty(broken);
    }

    [Fact]
    public void GenerateAddOn_Seeds_ReachEveryObjective()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.AddOnLevels, pair => FindFaults(pair.Value, $"seed {pair.Key.Seed} add-on level {pair.Key.Level}", broken));

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_CampaignSeeds_PlaceDecorAsTheOriginals()
    {
        var (_, objects, _, model) = GeneratedLevels.CampaignSources;
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.CampaignLevels.Where(pair => pair.Key.Level >= 2), pair => FindDecorFaults(pair.Value, $"seed {pair.Key.Seed} level {pair.Key.Level}", objects, model.Relations, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }

    [Fact]
    public void GenerateAddOn_Seeds_PlaceDecorAsTheOriginals()
    {
        var (_, objects, _, model) = GeneratedLevels.AddOnSources;
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.AddOnLevels.Where(pair => pair.Value.WallSet != WallSet.Outdoor), pair => FindDecorFaults(pair.Value, $"seed {pair.Key.Seed} add-on level {pair.Key.Level}", objects, model.Relations, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }

    [Fact]
    public void Generate_CampaignSeeds_LeaveNoMoreRaisedPiecesUnsupportedThanTheCampaign()
    {
        var (_, objects, references, _) = GeneratedLevels.CampaignSources;
        var campaign = references.LevelNames.Where(name => !name.Contains('/') && name != "Level_01.map").Select(name => CountSupport(references.GetLevel(name).Map, objects)).ToArray();
        var generated = new ConcurrentBag<(int Raised, int Unsupported)>();
        Parallel.ForEach(GeneratedLevels.CampaignLevels.Where(pair => pair.Key.Level >= 2), pair => generated.Add(CountSupport(pair.Value.Map, objects)));

        float campaignShare = campaign.Sum(count => count.Unsupported) / (float)campaign.Sum(count => count.Raised);
        float generatedShare = generated.Sum(count => count.Unsupported) / (float)generated.Sum(count => count.Raised);
        Assert.InRange(generatedShare, 0, campaignShare);
    }

    [Fact]
    public void Generate_CampaignLabs_StandMonstersTriggersAndSitesInTheSecondWingSomeSitesInItsLockedRooms()
    {
        var broken = new List<string>();
        foreach (((int seed, int number), var level) in GeneratedLevels.CampaignLevels.Where(pair => pair.Value.Building == Building.UndergroundLab).OrderBy(pair => pair.Key))
        {
            var plan = level.Plan!;
            var regions = level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.DynamiteSite)
                .Select(sprite => level.Layout!.Cells.TryGetValue(level.Layout.Lattice.GetCell(sprite.Position), out int region) ? plan.Regions[region] : null)
                .ToArray();

            if (regions.Any(region => region is null || !plan.SecondWing.Contains(region)))
            {
                broken.Add($"seed {seed} level {number}: a site outside the second wing");
            }

            var fighters = level.Map.Sprites
                .Where(sprite => KnownObject.Monsters.Contains(sprite.Id) || KnownObject.Bosses.Contains(sprite.Id) || IsAmbushSpawner(sprite.Id, sprite.Payload))
                .ToArray();

            var spots = fighters
                .Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y))
                .Concat(fighters.Select(sprite => sprite.Id == KnownObject.Spawner ? SpawnerProgram.Parse(sprite.Payload)?.Trigger : null)
                    .Where(trigger => trigger is not null)
                    .Select(trigger => (PointF)trigger!.Value.Center));

            if (spots.Any(spot => level.Layout!.Cells.TryGetValue(level.Layout.Lattice.GetCell(spot), out int region) && !plan.HoldsFights(plan.Regions[region])))
            {
                broken.Add($"seed {seed} level {number}: a monster or spawn trigger in the first wing");
            }

            if (regions.Length > 0 && plan.LockedSiteRooms.Count > 0 && !regions.Any(region => region is not null && plan.LockedSiteRooms.Contains(region)))
            {
                broken.Add($"seed {seed} level {number}: no site in a locked room");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_CampaignSeeds_StandSpawnTriggersWhereFightsStand()
    {
        var broken = new List<string>();
        foreach (((int seed, int number), var level) in GeneratedLevels.CampaignLevels.Where(pair => pair.Value.Plan is not null).OrderBy(pair => pair.Key))
        {
            var triggers = level.Map.Sprites
                .Where(sprite => IsAmbushSpawner(sprite.Id, sprite.Payload))
                .Select(sprite => SpawnerProgram.Parse(sprite.Payload)?.Trigger)
                .Where(trigger => trigger is not null)
                .Select(trigger => level.Layout!.Lattice.GetCell(trigger!.Value.Center.X, trigger.Value.Center.Y));

            if (triggers.Any(cell => level.Layout!.Cells.TryGetValue(cell, out int region) && !level.Plan!.HoldsFights(level.Plan.Regions[region])))
            {
                broken.Add($"seed {seed} level {number}: a spawn trigger where no fight may stand");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_NeverReleaseAnAmbushFromAnEarlierPhaseThanItsTrigger()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var plan = level.Plan!;
            var layout = level.Layout!;
            int behind = level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.Spawner)
                .Select(sprite => (Spawner: layout.Lattice.GetCell(sprite.Position), SpawnerProgram.Parse(sprite.Payload)?.Trigger))
                .Where(pair => pair.Trigger is not null)
                .Select(pair => (Spawner: layout.Cells.GetValueOrDefault(pair.Spawner, -1), Trigger: layout.Cells.GetValueOrDefault(layout.Lattice.GetCell(pair.Trigger!.Value.Center.X, pair.Trigger.Value.Center.Y), -1)))
                .Count(pair => pair is { Spawner: >= 0, Trigger: >= 0 } && plan.Regions[pair.Spawner].Kind != RegionKind.SpawnCloset
                                                                        && plan.Regions[pair.Spawner].Phase < plan.Regions[pair.Trigger].Phase);

            if (behind > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {behind} spawners in an earlier phase than their triggers");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_StandWhatABlastKillsWithinItsReachOfASite()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var sites = level.Map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite).Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y)).ToArray();
            int far = level.Map.Sprites
                .Where(sprite => sprite.Id.IsEndlessGenerator || sprite.Id == KnownObject.Spawner && !IsAmbushSpawner(sprite.Id, sprite.Payload))
                .Count(sprite => !sites.Any(site => MathF.Sqrt(MathF.Pow(site.X - sprite.Position.X, 2) + MathF.Pow(site.Y - sprite.Position.Y, 2)) < BlastReach));

            if (far > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {far} endless generators or their spawners beyond a blast's reach");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_StandGeneratorsByAFarWall()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var layout = level.Layout!;
            int loose = level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.Generator)
                .Select(sprite => layout.Lattice.ToLattice(sprite.Position))
                .Count(point => layout.Edges.FindNearestWall(point.U, point.V) is not { Side: WallSides.UpperBack or WallSides.UpperSlash, Distance: <= GeneratorWallReach });

            if (loose > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {loose} generators away from a far wall");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_KeepFloorPiecesAndPickupsAboveTheWallBelow()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, var model, _) in GetIndoorLevels())
        {
            var layout = level.Layout!;
            var clearance = model.GetWallClearance(level.WallSet);
            string[] low = level.Map.Sprites
                .Where(sprite => sprite.Id.Family is not null && sprite.Position.Z < 5 || sprite.Id.PickupCategory is not null)
                .Where(sprite => !clearance.KeepsDrop(sprite.Id, layout.Lattice, layout.Edges, sprite.Position.X, sprite.Position.Y))
                .Select(sprite => $"{sprite.Id} at ({sprite.Position.X:F0}, {sprite.Position.Y:F0})")
                .ToArray();

            if (low.Length > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {string.Join(", ", low)}");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_KeepFurnitureOutOfFrontOfSites()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var sites = level.Map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite).ToArray();
            string[] hidden = level.Map.Sprites
                .Where(sprite => sprite.Id.Family is not (null or PieceFamily.Site or PieceFamily.Generator) && sprite.Id != KnownObject.TeleportPad && sprite.Position.Z < 5)
                .Where(sprite => sites.Any(site => sprite.Position.Y > site.Position.Y && MathF.Sqrt(MathF.Pow(sprite.Position.X - site.Position.X, 2) + MathF.Pow(sprite.Position.Y - site.Position.Y, 2)) < SiteFrontClearance))
                .Select(sprite => $"{sprite.Id} at ({sprite.Position.X:F0}, {sprite.Position.Y:F0})")
                .ToArray();

            if (hidden.Length > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {string.Join(", ", hidden)} in front of a site at {string.Join(", ", sites.Select(site => $"({site.Position.X:F0}, {site.Position.Y:F0})"))}");
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_CopyNoScenesIntoIndoorLevels()
    {
        string[] copied = GetIndoorLevels()
            .Where(entry => entry.Level.Provenance.GetValueOrDefault(SpriteSource.CopiedScene) > 0)
            .Select(entry => $"{entry.Style} seed {entry.Seed} level {entry.Number}")
            .ToArray();

        Assert.Empty(copied);
    }

    [Fact]
    public void Generate_BothStyles_StandSpawnersOffTheScreenAroundTheirTriggers()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            int seen = level.Map.Sprites
                .Where(sprite => IsAmbushSpawner(sprite.Id, sprite.Payload))
                .Select(sprite => (sprite.Position, SpawnerProgram.Parse(sprite.Payload)?.Trigger))
                .Where(pair => pair.Trigger is not null && level.Plan!.Regions[level.Layout!.Cells.GetValueOrDefault(level.Layout.Lattice.GetCell(pair.Position), 0)].Kind != RegionKind.SpawnCloset)
                .Count(pair => Math.Abs(pair.Position.X - pair.Trigger!.Value.Center.X) < HalfScreenWidth + pair.Trigger.Value.Radius
                               && Math.Abs(pair.Position.Y - pair.Trigger.Value.Center.Y) < HalfScreenHeight + pair.Trigger.Value.Radius);

            if (seen > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {seen} spawners on the 1280x720 screen of a player inside their trigger");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_StandEverySpawnTriggerWhereEveryWalkThroughTheKeyToTheEndCrossesIt()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var plan = level.Plan!;
            var layout = level.Layout!;
            var triggers = level.Map.Sprites
                .Select(sprite => IsAmbushSpawner(sprite.Id, sprite.Payload) ? SpawnerProgram.Parse(sprite.Payload)?.Trigger : null)
                .Where(trigger => trigger is not null)
                .Select(trigger => trigger!.Value)
                .Distinct()
                .ToArray();

            var start = layout.Cells.Where(pair => pair.Value == plan.Stations[0].Id).Select(pair => pair.Key);
            var end = layout.Cells.Where(pair => pair.Value == plan.Stations[^1].Id).Select(pair => pair.Key).ToHashSet();
            var key = plan.KeyRoom is null ? null : layout.Cells.Where(pair => pair.Value == plan.KeyRoom.Id).Select(pair => pair.Key).ToHashSet();
            int dodged = triggers.Count(trigger =>
            {
                bool IsInside(Cell cell) => Distance(layout.Lattice.GetCenter(cell), trigger.Center) < trigger.Radius;
                return WalksAround(layout, start, end, IsInside) && (key is null || WalksAround(layout, start, key, IsInside));
            });

            if (dodged > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {dodged} spawn triggers a walk through the key to the end can go around");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_CapTheCommonestVariantOfAMixedFamily()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            int over = level.Fights.Count(fight => fight.Monsters
                .GroupBy(id => id.MonsterFamily)
                .Any(family => family.Count() >= MixedFamily && family.Distinct().Count() > 1 && family.GroupBy(id => id).Max(variant => variant.Count()) > MixedVariantMax * family.Count() + 1));

            if (over > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {over} fights mixing a family with one variant over {MixedVariantMax} of its monsters");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_PlaceEachPhasesPlannedHitPointsInStandingMonstersAndSpawners()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, var objects) in GetIndoorLevels())
        {
            var plan = level.Plan!;
            var layout = level.Layout!;
            var planned = level.Fights
                .GroupBy(fight => plan.Regions[fight.Region].Phase)
                .ToDictionary(phase => phase.Key, phase => phase.Sum(fight => fight.HitPoints));

            var kinds = level.Fights
                .SelectMany(fight => fight.Monsters)
                .ToHashSet();
            
            var placed = level.Map.Sprites
                .Where(sprite => kinds.Contains(sprite.Id))
                .Select(sprite => (Phase: GetPhase(sprite.Position.X, sprite.Position.Y), HitPoints: GetHitPoints(sprite.Id)))
                .Concat(level.Map.Sprites
                    .Where(sprite => sprite.Id == KnownObject.Spawner)
                    .Select(sprite => SpawnerProgram.Parse(sprite.Payload))
                    .Where(session => session?.Trigger is not null)
                    .Select(session => (Phase: GetPhase(session!.Trigger!.Value.Center.X, session.Trigger.Value.Center.Y), HitPoints: session.Monsters.Sum(GetHitPoints))))
                .GroupBy(pair => pair.Phase)
                .ToDictionary(phase => phase.Key, phase => phase.Sum(pair => pair.HitPoints));

            int target = level.Budget!.TargetHitPoints;
            int total = planned.Values.Sum();
            if (Math.Abs(total - target) > HitPointSlack * target)
            {
                broken.Add($"{style} seed {seed} level {number}: target {target}, planned {total}");
            }

            foreach ((int phase, int hitPoints) in planned.Where(pair => Math.Abs(placed.GetValueOrDefault(pair.Key) - pair.Value) > HitPointSlack * pair.Value))
            {
                broken.Add($"{style} seed {seed} level {number} phase {phase}: planned {hitPoints}, placed {placed.GetValueOrDefault(phase)}");
            }

            continue;

            int GetPhase(float x, float y) => layout.Cells.TryGetValue(layout.Lattice.GetCell(x, y), out int region) ? plan.Regions[region].Phase : -1;
            
            int GetHitPoints(KnownObject id) => id.IsEndlessGenerator || !objects.TryFind(id, out var found) ? 0 : found.MaxHp;
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_StandMonstersTwelvePixelsApart()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var kinds = level.Fights.SelectMany(fight => fight.Monsters).ToHashSet();
            var monsters = level.Map.Sprites
                .Where(sprite => kinds.Contains(sprite.Id))
                .Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y))
                .ToArray();

            int close = monsters.Select((monster, index) => monsters.Skip(index + 1).Count(other => Distance(monster, other) < MonsterGap)).Sum();
            if (close > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {close} monster pairs under {MonsterGap} px apart");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_Campaign_IntroducesTheFirstMonsterLevelsKindsInPlacedFightsNoHarderThanItsMedian()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, var model, var objects) in GetIndoorLevels().Where(entry => entry.Style == "campaign"))
        {
            var firstLevels = model.Campaign.Monsters.ToDictionary(kind => kind.Id, kind => kind.FirstLevel);
            if (number != firstLevels.Values.Min())
                continue;

            var fights = level.Fights.Where(fight => !fight.IsSkirmish).OrderBy(fight => fight.Order).ToArray();
            float median = fights.Select(fight => (float)fight.HitPoints).Order().ElementAtOrDefault(fights.Length / 2);
            foreach (var kind in fights.SelectMany(fight => fight.Monsters).Distinct().Where(kind => firstLevels.GetValueOrDefault(kind) == number))
            {
                var first = fights.First(fight => fight.Monsters.Contains(kind));
                int single = objects.TryFind(kind, out var found) ? found.MaxHp : 0;
                if (first.IsAmbush || first.HitPoints > median + LightestIntroduction * single)
                {
                    broken.Add($"{style} seed {seed} level {number}: {kind} first in {(first.IsAmbush ? "an ambush" : "a group")} of {first.HitPoints} hit points, the median {median}");
                }
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_CampaignBlackouts_StandTheTriggerInsideTheEntranceAwayFromItsDoor()
    {
        var broken = new List<string>();
        foreach (((int seed, int number), var level) in GeneratedLevels.CampaignLevels.Where(pair => pair.Value.Script.Blackout is not null).OrderBy(pair => pair.Key))
        {
            var plan = level.Plan!;
            var layout = level.Layout!;
            var room = plan.TriggerRoom;
            var link = plan.BlackoutLink;
            if (room is null || link is null)
            {
                broken.Add($"seed {seed} level {number}: no trigger room");
                continue;
            }

            var door = layout.Lattice.GetCenter(layout.GetDoorwayCell(link.Id, link.To));
            (var point, int radius) = level.Script.Blackout!.Value;
            bool inside = layout.Cells.TryGetValue(layout.Lattice.GetCell(point), out int region) && region == room.Id;
            float distance = MathF.Sqrt((point.X - door.X) * (point.X - door.X) + (point.Y - door.Y) * (point.Y - door.Y));
            if (!inside || distance <= radius)
            {
                broken.Add($"seed {seed} level {number}: trigger {(inside ? "reaching its door" : "outside the trigger room")}");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_KeepEveryDoorwayFrontEmpty()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, var objects) in GetIndoorLevels())
        {
            var doorways = level.Layout!.GetDoorwaySpans(level.Plan!);

            var blocked = level.Map.Sprites.Where(sprite => (sprite.Id.Family is not null || sprite.Id.IsPickup) && !sprite.Id.IsDoor && !sprite.Id.IsAttached && sprite.Id != KnownObject.ElectricPanel
                && doorways.Any(doorway => LevelOccupancy.IsInDoorFront(doorway, new PointF(sprite.Position.X, sprite.Position.Y), objects.TryFind(sprite.Id, out var found) ? 0.5f * MathF.Max(found.Size.X, found.Size.Y) : 0))).ToArray();
            if (blocked.Length > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {string.Join(", ", blocked.Select(sprite => $"{sprite.Id} at {sprite.Position.X:0},{sprite.Position.Y:0} z {sprite.Position.Z:0}"))} in front of a doorway");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_KeepPickupsApart()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var pickups = level.Map.Sprites.Where(sprite => sprite.Id.IsPickup).Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y)).ToArray();
            int close = pickups.Select((point, index) => pickups.Skip(index + 1).Count(other => other.DistanceTo(point) < LevelOccupancy.PickupGap)).Sum();
            if (close > 0)
            {
                broken.Add($"{style} seed {seed} level {number}: {close} pickup pairs under {LevelOccupancy.PickupGap} px apart");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_CrowdNoRoomPastTheDensestOriginalOfItsKind()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, var model, _) in GetIndoorLevels())
        {
            var plan = level.Plan!;
            var standing = level.Map.Sprites
                .Where(sprite => KnownObject.Monsters.Contains(sprite.Id))
                .Select(sprite => level.Layout!.Cells.GetValueOrDefault(level.Layout.Lattice.GetCell(sprite.Position.X, sprite.Position.Y), -1))
                .Where(region => region >= 0)
                .CountBy(region => region);

            foreach (var (region, count) in standing)
            {
                var room = plan.Regions[region];
                float area = room.Units.Count * plan.Settings.UnitPixels;
                int most = (int)(area * model.Encounters.GetStandingDensities(plan.Settings.WallSet, room.IsLong, area)[^1]) + 1;
                if (count > most)
                {
                    broken.Add($"{style} seed {seed} level {number} region {region}: {count} standing monsters, at most {most}");
                }
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_PlaceEveryPickupAndWeaponOfTheBudget()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var budget = level.Budget!;
            var wanted = budget.Items
                .Where(pair => pair.Key != KnownObject.Dynamite)
                .SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value))
                .Concat(budget.Weapons)
                .CountBy(item => item.PickupCategory!.Value)
                .ToDictionary();

            var placed = level.Map.Sprites
                .Select(sprite => sprite.Id == KnownObject.Crate ? KnownObject.GetCrateItem(sprite.Payload) : sprite.Id)
                .Where(id => id.IsPickup && id != KnownObject.Dynamite)
                .CountBy(id => id.PickupCategory!.Value)
                .ToDictionary();

            foreach (var category in wanted.Keys.Union(placed.Keys).Where(category => wanted.GetValueOrDefault(category) != placed.GetValueOrDefault(category)))
            {
                broken.Add($"{style} seed {seed} level {number}: {category} {placed.GetValueOrDefault(category)} of {wanted.GetValueOrDefault(category)}");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_LayEachNewWeaponAfterSomeOfItsAmmunition()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var elements = level.Analysis!.Elements;
            var brief = (style == "campaign" ? GeneratedLevels.CampaignSources : GeneratedLevels.AddOnSources).Generator.Plan(seed).Levels[number - 1];
            foreach (var weapon in elements.Where(element => brief.NewWeapons.Contains(element.Id)))
            {
                int[] ammo = elements
                    .Where(element => element.Id == weapon.Id.WeaponAmmo || element.CrateItem == weapon.Id.WeaponAmmo)
                    .Select(element => element.Distance)
                    .ToArray();

                if (ammo.Length > 0 && ammo.Min() >= weapon.Distance)
                {
                    broken.Add($"{style} seed {seed} level {number}: {weapon.Id} before its ammunition");
                }
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_LayEnoughChargesBeforeEverySiteInPlayOrder()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels())
        {
            var walk = MeasureWalk(level);
            var layout = level.Layout!;
            var plan = level.Plan!;

            var charges = level.Map.Sprites.Where(sprite => sprite.Id == KnownObject.Dynamite).Select(Locate).ToArray();
            var sites = level.Map.Sprites.Where(sprite => sprite.Id == KnownObject.DynamiteSite).Select(Locate).OrderBy(site => site.Phase).ThenBy(site => site.Walk).ToArray();
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                int before = charges.Count(charge => charge.Phase < site.Phase || charge.Phase == site.Phase && (charge.Walk <= site.Walk || charge.Region == site.Region));
                if (before <= i)
                {
                    broken.Add($"{style} seed {seed} level {number}: site {i + 1} with {before} charges before it");
                    break;
                }
            }

            continue;

            (int Phase, int Walk, int Region) Locate(MergedMapSprite sprite)
            {
                int region = layout.Cells.GetValueOrDefault(layout.Lattice.GetCell(sprite.Position), -1);
                return (region < 0 ? 0 : plan.Regions[region].Phase, GetWalk(level, walk, sprite.Position.X, sprite.Position.Y), region);
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_BothStyles_StandTheCheckpointBeforeTheBiggestFight()
    {
        var broken = new List<string>();
        foreach ((string style, int seed, int number, var level, _, _) in GetIndoorLevels().Where(entry => entry.Level.Script.Checkpoint is not null && entry.Level.Fights.Count > 0))
        {
            var walk = MeasureWalk(level);
            var climax = level.Fights.MaxBy(fight => fight.HitPoints)!;
            int entry = level.Layout!.GetRegionCells(climax.Region).Select(cell => walk.GetValueOrDefault(cell, int.MaxValue)).Min();
            var checkpoint = level.Script.Checkpoint!.Value;
            if (GetWalk(level, walk, checkpoint.X, checkpoint.Y) > entry)
            {
                broken.Add($"{style} seed {seed} level {number}: checkpoint past the biggest fight's room");
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Generate_SameSeedTwice_WritesTheSameFiles()
    {
        var generator = GeneratedLevels.CampaignSources.Generator;
        string folder = Directory.CreateTempSubdirectory().FullName;
        string first = Path.Combine(folder, "a.map");
        string second = Path.Combine(folder, "b.map");
        var level = generator.Generate(3, 6);
        level.Write(first, generator.GetTemplatePath(level));
        generator.Generate(3, 6).Write(second, generator.GetTemplatePath(level));
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        Assert.Equal(File.ReadAllBytes(Path.ChangeExtension(first, ".lgc")), File.ReadAllBytes(Path.ChangeExtension(second, ".lgc")));
    }

    private static bool IsAmbushSpawner(KnownObject id, ReadOnlyMemory<byte> payload)
    {
        var session = id == KnownObject.Spawner ? SpawnerProgram.Parse(payload.Span) : null;
        return id == KnownObject.Spawner && (session is null || !session.Monsters.Any() || session.Monsters.Any(monster => !monster.IsEndlessGenerator));
    }

    private static void FindFaults(GeneratedLevel level, string name, ConcurrentBag<string> faults)
    {
        if (level.Provenance.Values.Sum() != level.Map.Sprites.Count)
        {
            faults.Add($"{name}: provenance of {level.Provenance.Values.Sum()} sprites for {level.Map.Sprites.Count}");
        }

        var analysis = level.Analysis;
        if (analysis is null)
        {
            faults.Add($"{name}: no route");
            return;
        }

        if (analysis.FallbackUsage is { ForcedGates: true } or { Unreached: > 0 } || level.WallSet != WallSet.Outdoor && analysis.FallbackUsage.UsedSecretWalls)
        {
            faults.Add($"{name}: {analysis.FallbackUsage}");
        }

        foreach (var sprite in level.Map.Sprites.Where(sprite => sprite.Payload.Length < 8))
        {
            faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) has {sprite.Payload.Length} payload bytes");
        }

        var layout = level.Layout;
        if (layout is not null)
        {
            foreach (var sprite in level.Map.Sprites.Where(sprite => sprite.Id.IsDecor && sprite.Position.Z < DecorFloorHeight
                         && !layout.Cells.ContainsKey(layout.Lattice.GetCell(sprite.Position))))
            {
                faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands off the floor");
            }
        }

        var plan = level.Plan;
        if (plan is { Gate: GateKind.Fences } && layout is not null)
        {
            var held = level.Map.Sprites
                .Where(sprite => sprite.Id == KnownObject.Generator)
                .Select(sprite => layout.Cells.GetValueOrDefault(layout.Lattice.GetCell(sprite.Position), -1))
                .ToHashSet();

            foreach (var room in plan.GeneratorRooms.Where(room => !held.Contains(room.Id)))
            {
                faults.Add($"{name}: generator room {room.Id} holds no generator");
            }
        }

        int sites = analysis.Elements.Count(element => element.Kind == ElementKind.DynamiteSite);
        int charges = analysis.Elements.Count(element => element.Id == KnownObject.Dynamite);
        if (level.AddOnNumber is null && level.Level > 1 && charges != sites)
        {
            faults.Add($"{name}: {charges} charges for {sites} sites");
        }
    }

    private static void FindDecorFaults(GeneratedLevel level, string name, ObjectTable objects, ObjectRelationTable relations, ConcurrentBag<string> faults)
    {
        var plan = level.Plan!;
        var layout = level.Layout!;
        var lattice = layout.Lattice;
        var decor = level.Map.Sprites.Where(sprite => sprite.Id.IsDecor).ToArray();
        var blocking = decor.Where(sprite => objects.GetBlocking(sprite.Id) != BlockingClass.WalkThrough).ToArray();
        var floor = blocking.Where(sprite => sprite.Position.Z < DecorFloorHeight).ToArray();
        var doorways = plan.Links
            .Select((link, index) => (link.Kind, Edges: layout.LinkEdges[index]))
            .Where(link => link.Kind is LinkKind.Door or LinkKind.Arch or LinkKind.Fence)
            .SelectMany(link => link.Edges)
            .Select(edge => edge.Axis == 'v'
                ? new MapSegment(lattice.ToWorld(edge.A, edge.B), lattice.ToWorld(edge.A + 1, edge.B))
                : new MapSegment(lattice.ToWorld(edge.A, edge.B), lattice.ToWorld(edge.A, edge.B + 1)))
            .ToArray();

        // Leave out the panels the structure hangs beside small doors
        var doors = level.Map.Sprites.Where(sprite => sprite.Id == KnownObject.SmallDoorWall).ToArray();
        foreach (var sprite in floor.Concat(decor.Where(sprite => sprite.Id.IsWallMounted))
                     .Where(sprite => sprite.Id != KnownObject.ElectricPanel || !doors.Any(door => Distance(new PointF(door.Position.X, door.Position.Y), new PointF(sprite.Position.X, sprite.Position.Y)) < DoorPanelReach)))
        {
            var blockingClass = sprite.Id.IsWallMounted ? BlockingClass.Hittable : objects.GetBlocking(sprite.Id);
            float? clearance = relations.GetDoorClearance(level.WallSet, blockingClass) - SpacingSlack;
            if (clearance is not null && doorways.Any(doorway => doorway.MeasureDistance(new PointF(sprite.Position.X, sprite.Position.Y)) < clearance))
            {
                faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands within {clearance:0} px of a doorway");
            }
        }

        foreach (var sprite in blocking)
        {
            objects.TryFind(sprite.Id, out var obj);
            bool raised = sprite.Position.Z >= DecorFloorHeight;
            foreach (var other in blocking.Where(other => !ReferenceEquals(other, sprite) && other.Position.Z >= DecorFloorHeight == raised))
            {
                objects.TryFind(other.Id, out var otherObj);
                float spacing = relations.GetSpacing(level.WallSet, sprite.Id, other.Id, raised);
                if (Math.Abs(other.Position.X - sprite.Position.X) < spacing * (obj.Size.X + otherObj.Size.X) - SpacingSlack
                    && Math.Abs(other.Position.Y - sprite.Position.Y) < spacing * (obj.Size.Y + otherObj.Size.Y) - SpacingSlack)
                {
                    faults.Add($"{name}: {sprite.Id} at ({sprite.Position.X:0}, {sprite.Position.Y:0}) stands inside {other.Id}");
                    break;
                }
            }
        }

        foreach (var pickup in level.Map.Sprites.Where(sprite => sprite.Id.IsPickup))
        {
            var under = floor.FirstOrDefault(sprite => objects.TryFind(sprite.Id, out var obj)
                && CollisionBox.Create(obj, sprite.Position.X, sprite.Position.Y, CollisionBox.ExtentShare, 0).Contains(pickup.Position.X, pickup.Position.Y));
            if (under is not null)
            {
                faults.Add($"{name}: {pickup.Id} at ({pickup.Position.X:0}, {pickup.Position.Y:0}) lies under {under.Id}");
            }
        }

        float shift = level.WallSet == WallSet.Basement ? BasementRoofShift : 0;
        foreach (var roof in level.Map.Sprites.Where(sprite => sprite is { Id: KnownObject.Earth, Position.Z: >= RoofHeight }))
        {
            if (layout.Cells.TryGetValue(lattice.GetCell(roof.Position.X, roof.Position.Y - shift), out int region)
                && plan.Regions[region].Kind is not (RegionKind.SecretCloset or RegionKind.SpawnCloset))
            {
                faults.Add($"{name}: roof at ({roof.Position.X:0}, {roof.Position.Y:0}) covers floor");
            }
        }
    }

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
            if (objects.FindSupport(decor, i) == -1)
            {
                unsupported++;
            }
        }

        return (raised, unsupported);
    }

    private static IEnumerable<(string Style, int Seed, int Number, GeneratedLevel Level, StyleModel Model, ObjectTable Objects)> GetIndoorLevels() =>
        new[] { ("campaign", GeneratedLevels.CampaignSources, GeneratedLevels.CampaignLevels), ("add-on", GeneratedLevels.AddOnSources, GeneratedLevels.AddOnLevels) }
            .SelectMany(style => style.Item3
                .Where(pair => pair.Value.Plan is not null)
                .OrderBy(pair => pair.Key)
                .Select(pair => (style.Item1, pair.Key.Seed, pair.Key.Level, pair.Value, style.Item2.Model, style.Item2.Objects)));

    private static bool WalksAround(ASToolkit.Generation.Geometry.FineLayout layout, IEnumerable<Cell> start, HashSet<Cell> end, Func<Cell, bool> avoided)
    {
        var queue = new Queue<Cell>(start.Where(cell => !avoided(cell)));
        var seen = queue.ToHashSet();
        while (queue.TryDequeue(out var cell))
        {
            if (end.Contains(cell))
            {
                return true;
            }

            foreach (var (next, edge) in EdgeKey.GetNeighbors(cell))
            {
                bool closed = layout.Edges.TryGetValue(edge, out var kind) && (kind.IsBlocking || kind is EdgeKind.SecretWall or EdgeKind.SpawnWall);
                if (layout.Cells.ContainsKey(next) && !closed && !avoided(next) && seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    private static Dictionary<Cell, int> MeasureWalk(GeneratedLevel level)
    {
        var layout = level.Layout!;
        var player = level.Map.Sprites.First(sprite => sprite.Id == KnownObject.PlayerLegs).Position;
        var start = layout.Lattice.GetCell(player);
        var walk = new Dictionary<Cell, int> { [start] = 0 };
        var queue = new Queue<Cell>([start]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (next, edge) in EdgeKey.GetNeighbors(cell))
            {
                if (layout.Cells.ContainsKey(next) && !(layout.Edges.TryGetValue(edge, out var kind) && kind.IsBlocking) && walk.TryAdd(next, walk[cell] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return walk;
    }

    private static int GetWalk(GeneratedLevel level, Dictionary<Cell, int> walk, float x, float y) => walk.GetValueOrDefault(level.Layout!.Lattice.GetCell(x, y), int.MaxValue);

    private static float Distance(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
