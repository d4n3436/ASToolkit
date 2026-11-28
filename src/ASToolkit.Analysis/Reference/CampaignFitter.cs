using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Analysis.Survey;
using ASToolkit.Core;

namespace ASToolkit.Analysis.Reference;

/// <summary>
/// Provides the fitting of a campaign model to a style's original campaigns.
/// </summary>
public sealed class CampaignFitter
{
    private const float MinSpawnedShare = 0.02f;
    private const float PixelsPerRate = 1_000_000;
    private const int FirstWeaponSlot = 2;

    private static readonly KnownObject[] ExcludedMonsters = [KnownObject.Diver];

    private static readonly ItemCategory[] RatedCategories = [ItemCategory.Health, ItemCategory.Armor, ItemCategory.Ammo, ItemCategory.Money, ItemCategory.Implant, ItemCategory.Bonus];
    private static readonly ItemCategory[] SharedCategories = [ItemCategory.Health, ItemCategory.Armor, ItemCategory.Implant, ItemCategory.Bonus];
    private static readonly string[] Campaign = [""];
    private static readonly string[] AddOns = ["ADDON/", "ADDON2/"];

    private readonly GameTable _table;
    private readonly ObjectTable _objects;

    /// <summary>
    /// Initializes a new instance of the <see cref="CampaignFitter"/> class.
    /// </summary>
    /// <param name="table">The game's shop and money tables.</param>
    /// <param name="objects">The game's object table.</param>
    public CampaignFitter(GameTable table, ObjectTable objects)
    {
        _table = table;
        _objects = objects;
    }

    /// <summary>
    /// Returns the log-odds of a share, the value the spawned share's line is fitted to.
    /// </summary>
    /// <param name="share">The share, kept off 0 and 1 by a small margin.</param>
    /// <returns>The log-odds of the share.</returns>
    public static float GetLogOdds(float share)
    {
        float clamped = Math.Clamp(share, MinSpawnedShare, 1 - MinSpawnedShare);
        return MathF.Log(clamped / (1 - clamped));
    }

    /// <summary>
    /// Fits the campaign model of a style to its original campaigns and leaves the excluded levels out.
    /// </summary>
    /// <param name="references">The analyzed original levels.</param>
    /// <param name="style">The generation style.</param>
    /// <param name="excluded">The map names of the levels to leave out of the fit.</param>
    /// <returns>The fitted campaign model.</returns>
    public CampaignModel Fit(ReferenceLevelSet references, GenerationStyle style, IReadOnlyCollection<string> excluded)
    {
        int levelCount = style.LevelCount;
        var campaigns = (style == GenerationStyle.AddOn ? AddOns : Campaign)
            .Select(campaign => new CampaignMeasurer(_table.GetArray(GameTable.GetLevelMoneyName(campaign))).Measure(Enumerable.Range(1, levelCount)
                .Select(number => references.GetSurvey(campaign + ReferenceLevelSet.GetCampaignName(number)))
                .ToArray()))
            .ToArray();

        var weaponPrices = _table.GetArray("WeaponPrice");
        var weapons = Enumerable.Range((int)KnownObject.Shotgun, KnownObject.MagmaMinigun - KnownObject.Shotgun + 1)
            .Cast<KnownObject>()
            .OrderBy(weapon => weaponPrices[GetSlot(weapon)])
            .ToArray();

        var kept = campaigns
            .SelectMany(levels => levels)
            .Where(level => !excluded.Contains(level.Map))
            .ToArray();

        var indoor = kept
            .Where(level => level.Level > 1)
            .ToArray();

        var basements = indoor
            .Where(level => references.GetSurvey(level.Map).WallSet == WallSet.Basement)
            .ToArray();

        // Fit room counts on buildings only, without the arena level
        string arena = ReferenceLevelSet.GetCampaignName(10);
        var buildings = indoor
            .Where(level => level.Map != arena)
            .ToArray();

        var fights = buildings
            .Select(level => (level.Level, references.GetSurvey(level.Map).Encounters))
            .ToArray();

        var bosses = FitFirstLevels(fights.Select(level => (level.Level, Ids: level.Encounters
            .Where(encounter => encounter.Kind == EncounterKind.Boss)
            .Select(encounter => encounter.Monsters[0].Id))));

        var monsters = FitFirstLevels(fights.Select(level => (level.Level, Ids: GetMonsters(level.Encounters, bosses).Select(count => count.Id))));
        return new CampaignModel
        {
            Style = style,
            LevelCount = levelCount,
            CashValue = CampaignMeasurer.CashValue,
            HitPoints = LinearFit.Fit(indoor.Select(level => new Vector2(level.Level, GetHitPointDensity(level))).ToArray()),
            HitPointDensities = new ValueRange<float>(indoor.Min(GetHitPointDensity), indoor.Max(GetHitPointDensity)),
            LastHitPointDensity = new FittedValue<float>(indoor.Where(level => level.Level == levelCount).Average(GetHitPointDensity), indoor.Count(level => level.Level == levelCount), IsBackedOff: false),
            SpawnedShare = LinearFit.Fit(indoor.Select(level => new Vector2(level.Level, GetLogOdds(level.SpawnedShare))).ToArray()),
            FloorPixels = FitWallSetLine(indoor, indoor.Select(level => MathF.Log(level.FloorPixels)).ToArray()),
            Rooms = FitRooms(references, buildings),
            RoomRates = buildings
                .GroupBy(level => level.FloorSet)
                .ToDictionary(group => group.Key, group => new ValueRange<float>(group.Min(level => GetRoomRate(references, level)), group.Max(level => GetRoomRate(references, level)))),
            MaxRooms = buildings
                .GroupBy(level => level.FloorSet)
                .ToDictionary(group => group.Key, group => group.Max(level => CountRooms(references, level))),
            EndMoney = LinearFit.Fit(campaigns.SelectMany(levels => levels).Where(level => level.Level < levelCount).Select(level => new Vector2(MathF.Log(level.Level), MathF.Log(level.EndMoney))).ToArray()),
            Buildings = FitBuildings(style, excluded),
            Gates = FitGates(indoor),
            Weapons = weapons,
            WeaponPrices = weapons.ToDictionary(weapon => weapon, weapon => weaponPrices[GetSlot(weapon)]),
            WeaponLevels = LinearFit.Fit(FitWeaponLevels(campaigns, weapons, excluded)),
            Affordability = FitAffordability(campaigns, weaponPrices, excluded),
            RepeatedWeapons = LinearFit.Fit(indoor.Select(level => new Vector2(level.Level, (float)(level.Items.Where(item => item.Key.IsWeapon).Sum(item => item.Value) - level.NewWeapons.Count))).ToArray()),
            PickupRates = RatedCategories.ToDictionary(category => category, category => LinearFit.Fit(indoor
                .Select(level => new Vector2(level.Level, level.Pickups.GetValueOrDefault(category) * PixelsPerRate / level.FloorPixels))
                .ToArray())),
            PickupShares = FitPickupShares(indoor),
            AmmoAges = FitAmmoAges(campaigns, weapons, excluded),
            Monsters = monsters,
            MonsterHitPoints = FitMonsterHitPoints(fights, bosses),
            Bosses = bosses,
            DynamiteSites = indoor
                .GroupBy(level => references.GetSurvey(level.Map).Style)
                .ToDictionary(group => group.Key, group => LinearFit.Fit(group
                    .Select(level => new Vector2(level.Level, references.GetLevel(level.Map).Analysis.Elements.Count(element => element.Kind == ElementKind.DynamiteSite) * PixelsPerRate / level.FloorPixels))
                    .ToArray())),
            MaxDynamiteSites = indoor
                .GroupBy(level => references.GetSurvey(level.Map).Style)
                .ToDictionary(group => group.Key, group => group.Max(level => references.GetLevel(level.Map).Analysis.Elements.Count(element => element.Kind == ElementKind.DynamiteSite))),
            SecretClosets = LinearFit.Fit(basements.Select(level => new Vector2(level.Level, references.GetLevel(level.Map).Measures.SecretClosets.Count * PixelsPerRate / level.FloorPixels)).ToArray()),
            Donors = Enumerable.Range(2, 9)
                .Select(ReferenceLevelSet.GetCampaignName)
                .Where(name => !excluded.Contains(name))
                .Select(name => CreateDonor(references.GetLevel(name)))
                .ToArray(),
            FirstLevels = (style == GenerationStyle.AddOn ? AddOns : Campaign)
                .Select(campaign => CreateDonor(references.GetLevel(campaign + ReferenceLevelSet.GetCampaignName(1))))
                .ToArray()
        };
    }

    private MonsterKind[] FitFirstLevels(IEnumerable<(int Level, IEnumerable<KnownObject> Ids)> levels) => levels
        .SelectMany(level => level.Ids.Select(id => (Id: id, level.Level)))
        .GroupBy(pair => pair.Id)
        .Select(group => new MonsterKind(group.Key, group.Min(pair => pair.Level), GetHitPoints(group.Key)))
        .OrderBy(kind => kind.FirstLevel)
        .ThenBy(kind => kind.Id)
        .ToArray();

    private static MonsterCount[] GetMonsters(IReadOnlyList<LevelEncounter> encounters, MonsterKind[] bosses) => encounters
        .Where(encounter => encounter.Kind is EncounterKind.PlacedGroup or EncounterKind.Ambush)
        .SelectMany(encounter => encounter.Monsters)
        .Where(count => !count.Id.IsEndlessGenerator && !ExcludedMonsters.Contains(count.Id) && bosses.All(boss => boss.Id != count.Id))
        .GroupBy(count => count.Id)
        .Select(group => new MonsterCount(group.Key, group.Sum(count => count.Count)))
        .ToArray();

    private FittedValue<LinearFit> FitMonsterHitPoints(IReadOnlyList<(int Level, IReadOnlyList<LevelEncounter> Encounters)> levels, MonsterKind[] bosses)
    {
        var counted = levels
            .Select(level => (level.Level, Monsters: GetMonsters(level.Encounters, bosses).Select(count => (HitPoints: Math.Max(1, GetHitPoints(count.Id)), count.Count)).ToArray()))
            .Where(level => level.Monsters.Sum(monster => monster.Count) > 0)
            .ToArray();

        var line = LinearFit.Fit(counted
            .Select(level => new Vector2(level.Level, MathF.Log(level.Monsters.Sum(monster => (float)monster.HitPoints * monster.Count) / level.Monsters.Sum(monster => monster.Count))))
            .ToArray());

        double squares = 0;
        foreach (var level in counted)
        {
            double mean = level.Monsters.Sum(monster => Math.Log(monster.HitPoints) * monster.Count) / level.Monsters.Sum(monster => monster.Count);
            squares += level.Monsters.Sum(monster => monster.Count * Math.Pow(Math.Log(monster.HitPoints) - mean, 2));
        }

        float spread = (float)Math.Sqrt(squares / Math.Max(1, counted.Sum(level => level.Monsters.Sum(monster => monster.Count))));
        return line with { Value = line.Value with { Spread = spread } };
    }

    private int GetHitPoints(KnownObject id) => _objects.TryFind(id, out var found) ? found.MaxHp : 0;

    private static FittedValue<WallSetLine> FitRooms(ReferenceLevelSet references, IReadOnlyList<CampaignMeasurement> levels) =>
        FitWallSetLine(levels, levels.Select(level => GetRoomRate(references, level)).ToArray());

    private static float GetRoomRate(ReferenceLevelSet references, CampaignMeasurement level) =>
        MathF.Log(CountRooms(references, level) / (float)level.FloorPixels * PixelsPerRate);

    private static int CountRooms(ReferenceLevelSet references, CampaignMeasurement level) => references.GetLevel(level.Map).Atlas.CountRegularRooms();

    private static float GetHitPointDensity(CampaignMeasurement level) => MathF.Log(Math.Max(1, level.HitPoints) / (float)level.FloorPixels);

    private static FittedValue<WallSetLine> FitWallSetLine(IReadOnlyList<CampaignMeasurement> levels, ReadOnlySpan<float> ys)
    {
        Span<Vector2> samples = stackalloc Vector2[levels.Count];
        for (int i = 0; i < levels.Count; i++)
        {
            samples[i] = new Vector2(levels[i].Level, ys[i]);
        }

        if (levels.Count < LinearFit.MinSamples)
        {
            var flat = LinearFit.FitFlat(samples);
            return new FittedValue<WallSetLine>(new WallSetLine(flat.Intercept, 0, 0, flat.Spread), levels.Count, IsBackedOff: true);
        }

        Span<Vector2> means = stackalloc Vector2[2];
        Span<int> counts = stackalloc int[2];
        for (int i = 0; i < levels.Count; i++)
        {
            means[GetSet(levels[i])] += samples[i];
            counts[GetSet(levels[i])]++;
        }

        for (int set = 0; set < 2; set++)
        {
            means[set] /= Math.Max(1, counts[set]);
        }

        var products = Vector2.Zero;
        for (int i = 0; i < levels.Count; i++)
        {
            var offset = samples[i] - means[GetSet(levels[i])];
            products += offset.X * offset;
        }

        float slope = products.Y / products.X;
        var first = means[counts[0] > 0 ? 0 : 1];
        float intercept = first.Y - slope * first.X;
        float concreteTerm = counts[0] > 0 && counts[1] > 0 ? means[1].Y - slope * means[1].X - intercept : 0;
        var line = new WallSetLine(intercept, slope, concreteTerm, 0);
        float squares = 0;
        for (int i = 0; i < levels.Count; i++)
        {
            float residual = ys[i] - line.Evaluate(levels[i].Level, GetSet(levels[i]) == 1);
            squares += residual * residual;
        }

        return new FittedValue<WallSetLine>(line with { Spread = MathF.Sqrt(squares / Math.Max(1, levels.Count - 3)) }, levels.Count, IsBackedOff: false);
    }

    private static int GetSet(CampaignMeasurement level) => level.FloorSet == WallSet.Concrete ? 1 : 0;

    private static FittedValue<IReadOnlyList<BuildingShare>> FitBuildings(GenerationStyle style, IReadOnlyCollection<string> excluded)
    {
        var campaigns = style == GenerationStyle.AddOn ? Campaign.Concat(AddOns) : Campaign;

        var levels = campaigns
            .SelectMany(campaign =>
            {
                int count = campaign.Length == 0 ? GenerationStyle.Campaign.LevelCount : GenerationStyle.AddOn.LevelCount;
                return Enumerable.Range(2, count - 1).Select(number => (Name: campaign + ReferenceLevelSet.GetCampaignName(number), Position: (number - 2) / (float)(count - 2)));
            })
            .Where(level => !excluded.Contains(level.Name) && ReferenceLevelSet.GetBuilding(level.Name) != Building.Prison)
            .ToArray();

        var buildings = levels
            .GroupBy(level => ReferenceLevelSet.GetBuilding(level.Name))
            .Select(group => new BuildingShare(group.Key, group.Count() / (float)levels.Length, group.Average(level => level.Position), group.Count(), style == GenerationStyle.Campaign))
            .OrderBy(building => building.Position)
            .ThenBy(building => building.Building)
            .ToArray();

        return new FittedValue<IReadOnlyList<BuildingShare>>(buildings, levels.Length, IsBackedOff: false);
    }

    private static int GetSlot(KnownObject weapon) => weapon - KnownObject.Shotgun + FirstWeaponSlot;

    private static DonorCandidate CreateDonor(ReferenceLevel level) =>
        new(level.Name, level.Survey.WallSet, level.Survey.Style, level.Measures.HitPoints, CampaignMeasurer.CashValue * level.Survey.Items.Count(item => item.Id == KnownObject.Money));

    // Orders each wall set's gate styles by the first level that shows them, with the commoner one first when a level shows several
    private static Dictionary<WallSet, FittedValue<IReadOnlyList<GateShare>>> FitGates(IReadOnlyList<CampaignMeasurement> levels) => levels
        .GroupBy(level => level.FloorSet)
        .ToDictionary(wallSet => wallSet.Key, wallSet => new FittedValue<IReadOnlyList<GateShare>>(wallSet
            .GroupBy(level => level.GateStyle)
            .OrderBy(gate => gate.Min(level => level.Level))
            .ThenByDescending(gate => gate.Count())
            .Select(gate => new GateShare(gate.Key, gate.Count() / (float)wallSet.Count()))
            .ToArray(), wallSet.Count(), IsBackedOff: false));

    private static Vector2[] FitWeaponLevels(IReadOnlyList<CampaignMeasurement[]> campaigns, KnownObject[] weapons, IReadOnlyCollection<string> excluded) => campaigns
        .SelectMany(levels => levels)
        .Where(level => !excluded.Contains(level.Map))
        .SelectMany(level => level.NewWeapons.Select(weapon => new Vector2(Array.IndexOf(weapons, weapon) + 1, level.Level)))
        .ToArray();

    // Measure the share of each new weapon's price that the money paid and picked up on the levels before its own covers
    private static FittedValue<float> FitAffordability(IReadOnlyList<CampaignMeasurement[]> campaigns, IReadOnlyList<int> weaponPrices, IReadOnlyCollection<string> excluded)
    {
        var shares = new List<float>();
        foreach (var levels in campaigns)
        {
            int earned = 0;
            foreach (var level in levels)
            {
                if (level.Level > 1 && !excluded.Contains(level.Map))
                {
                    shares.AddRange(level.NewWeapons.Select(weapon => earned / (float)weaponPrices[GetSlot(weapon)]));
                }

                earned += level.EndMoney + level.Money;
            }
        }

        return new FittedValue<float>(shares.DefaultIfEmpty(0).Min(), shares.Count, IsBackedOff: false);
    }

    private static Dictionary<KnownObject, FittedValue<LinearFit>> FitPickupShares(IReadOnlyList<CampaignMeasurement> levels) => levels
        .SelectMany(level => level.Items.Keys)
        .Where(id => SharedCategories.Contains(id.PickupCategory.GetValueOrDefault(ItemCategory.Weapon)))
        .Distinct()
        .Order()
        .ToDictionary(id => id, id => LinearFit.Fit(levels
            .Where(level => level.Pickups.GetValueOrDefault(id.PickupCategory!.Value) > 0)
            .Select(level => new Vector2(level.Level, level.Items.GetValueOrDefault(id) / (float)level.Pickups[id.PickupCategory!.Value]))
            .ToArray()));

    // Count each level's ammunition by the age of its weapon in the price order, alongside the newest weapon the campaign has brought so far
    private static FittedValue<IReadOnlyList<float>> FitAmmoAges(IReadOnlyList<CampaignMeasurement[]> campaigns, KnownObject[] weapons, IReadOnlyCollection<string> excluded)
    {
        var counts = new List<int>();
        int total = 0;
        foreach (var levels in campaigns)
        {
            int newest = -1;
            foreach (var level in levels)
            {
                newest = level.Weapons.Select(weapon => Array.IndexOf(weapons, weapon)).Append(newest).Max();
                if (level.Level == 1 || excluded.Contains(level.Map))
                {
                    continue;
                }

                foreach ((var id, int count) in level.Items.Where(item => item.Key.IsAmmo))
                {
                    int age = Math.Max(-1, newest - Array.IndexOf(weapons, id - KnownObject.ShotgunAmmo + KnownObject.Shotgun)) + 1;
                    while (counts.Count <= age)
                    {
                        counts.Add(0);
                    }

                    counts[age] += count;
                    total += count;
                }
            }
        }

        return new FittedValue<IReadOnlyList<float>>(counts.Select(count => count / (float)Math.Max(1, total)).ToArray(), total, IsBackedOff: false);
    }
}
