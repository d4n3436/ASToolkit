using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Campaign;

/// <summary>
/// Provides methods to plan a generated campaign from a campaign model.
/// </summary>
public sealed class CampaignPlanner
{
    private const float MaxDeviations = 1.5f;
    private const float MinMonsterWeight = 0.01f;
    private const int CenterSteps = 30;
    private const float PixelsPerRate = 1_000_000;
    private const int FirstIndoorLevel = 2;
    private const int CannonLevelMin = 7;
    private const int CannonLevelMax = 8;
    private const int MinRooms = 4;
    private const int MaxBreakableWalls = 16;
    private const int MaxSecretClosets = MaxBreakableWalls - 1;
    private const int FirstLevelMaxRooms = 12;
    private const int LabMaxRooms = 28;
    private const int LockedLabMaxRooms = 24;
    private const int UngatedLabMaxRooms = 22;
    private const int LabMinRooms = 19;
    private const int IntroLabMinRooms = 9;
    private const int IntroLabMaxRooms = 14;
    private const int FirstWarehouseLevel = 6;
    private const int CompactWarehouseLevels = 2;

    private static readonly float[] LabOpenCash = [5.58f, 1.34f, 1.08f, 2.14f];
    private static readonly float[] CashPerCloset = [2, 3, 2.75f, 3.27f];

    private static readonly Dictionary<LabWing, int> LabFloorPerRoom = new()
    {
        [LabWing.Suite] = 167_000,
        [LabWing.Research] = 180_000,
        [LabWing.BigRoomHalls] = 416_000,
        [LabWing.Gallery] = 178_000,
        [LabWing.Echelon] = 123_000,
        [LabWing.Airlock] = 141_000,
        [LabWing.DepotSections] = 313_000,
        [LabWing.Dock] = 226_000
    };

    private static readonly LabWing[] GatedWings = [LabWing.Gallery, LabWing.Echelon, LabWing.Airlock, LabWing.Research];
    private static readonly LabWing[] DepotWings = [LabWing.DepotSections, LabWing.Dock];
    private static readonly LevelStyle[] OpeningGates = [LevelStyle.LockedDoors, LevelStyle.LockedDoors, LevelStyle.Blackout];

    private static readonly ItemCategory[] SharedCategories = [ItemCategory.Health, ItemCategory.Armor, ItemCategory.Implant, ItemCategory.Bonus];

    private readonly CampaignModel _model;

    /// <summary>
    /// Initializes a new instance of the <see cref="CampaignPlanner"/> class.
    /// </summary>
    /// <param name="model">The campaign model.</param>
    public CampaignPlanner(CampaignModel model) => _model = model;

    private static ReadOnlySpan<int> WarehouseCash => [10, 0, 0, 0, 0];

    /// <summary>
    /// Picks the brief of a level 1 from its candidates.
    /// </summary>
    /// <param name="rng">The random source.</param>
    /// <param name="candidates">The level 1s to draw from.</param>
    /// <returns>The brief of level 1.</returns>
    public static LevelBrief PlanFirstLevel(Random rng, IReadOnlyList<FirstLevel> candidates) => CreateFirstBrief(candidates[rng.Next(candidates.Count)], 0);

    /// <summary>
    /// Plans an add-on that opens with a given level 1 and plays every second level of this campaign from level 3 on.
    /// </summary>
    /// <param name="rng">The random source of the campaign.</param>
    /// <param name="first">The brief of the add-on's level 1.</param>
    /// <param name="count">The number of levels of the add-on.</param>
    /// <returns>The plan of the add-on.</returns>
    public CampaignPlan PlanAddOn(Random rng, LevelBrief first, int count)
    {
        var campaign = PlanCampaign(rng).Levels;
        var briefs = new List<LevelBrief> { first with { EndMoney = campaign[0].EndMoney + GetPay(campaign[1]) } };
        for (int number = FirstIndoorLevel; number <= count; number++)
        {
            var skipped = campaign[2 * number - 3];
            var brief = campaign[2 * number - 2];
            briefs.Add(brief with
            {
                Number = number,
                NewWeapons = skipped.NewWeapons.Concat(brief.NewWeapons).ToArray(),
                EndMoney = number == count ? 0 : brief.EndMoney + GetPay(campaign[2 * number - 1])
            });
        }

        return new CampaignPlan { Levels = briefs };
    }

    /// <summary>
    /// Plans a campaign where the threat and the end money never go down from one level to the next and the weapons come in price order.
    /// </summary>
    /// <param name="rng">The random source.</param>
    /// <returns>The plan of the campaign.</returns>
    public CampaignPlan PlanCampaign(Random rng)
    {
        int count = _model.LevelCount;
        var first = _model.FirstLevels[rng.Next(_model.FirstLevels.Count)];
        var buildings = GetBuildings();
        var wallSets = buildings.Select(GetWallSet).ToArray();
        var gates = DrawGates(rng, wallSets);
        var wings = DrawLabWings(rng, buildings, gates);
        float[] logHitPoints = DrawRisingValues(rng, _model.HitPoints, FirstIndoorLevel, Enumerable.Range(FirstIndoorLevel, count - 1).Select(level => (float)level).ToArray());
        float[] logEndMoney = DrawRisingValues(rng, _model.EndMoney, 1, Enumerable.Range(1, count - 1).Select(level => MathF.Log(level)).ToArray());
        var drafts = new LevelDraft[count + 1];
        drafts[1] = new LevelDraft();
        for (int level = FirstIndoorLevel; level <= count; level++)
        {
            drafts[level] = DrawDraft(rng, level, wallSets[level], gates[level], wings[level]);
        }

        int[] endMoney = new int[count + 1];
        int[] cash = new int[count + 1];
        cash[1] = first.Money;
        for (int level = 1; level < count; level++)
        {
            endMoney[level] = (int)MathF.Round(MathF.Exp(logEndMoney[level]));
        }

        for (int level = FirstIndoorLevel; level <= count; level++)
        {
            cash[level] = drafts[level].PickupCounts.GetValueOrDefault(ItemCategory.Money) * _model.CashValue;
        }

        var weaponLevels = DrawWeaponLevels(rng, endMoney, cash);
        int firstMonsters = _model.Monsters
            .Select(kind => kind.FirstLevel)
            .DefaultIfEmpty(0)
            .Min();

        var briefs = new List<LevelBrief> { CreateFirstBrief(first, endMoney[1]) };
        for (int level = FirstIndoorLevel; level <= count; level++)
        {
            var draft = drafts[level];
            var arsenal = _model.Weapons.Where(weapon => weaponLevels[weapon] <= level).ToArray();
            var newWeapons = arsenal.Where(weapon => weaponLevels[weapon] == level).ToArray();
            var older = arsenal.Except(newWeapons).ToArray();
            int repeats = older.Length == 0 ? 0 : (int)MathF.Round(Math.Max(0, DrawValue(rng, _model.RepeatedWeapons, level)));
            var weapons = newWeapons.Concat(Enumerable.Range(0, repeats).Select(_ => older[rng.Next(older.Length)])).ToArray();
            var next = _model.Weapons.FirstOrDefault(weapon => weaponLevels[weapon] > level);
            float density = level == count ? _model.LastHitPointDensity : Math.Clamp(logHitPoints[level], _model.HitPointDensities.Min, _model.HitPointDensities.Max);
            var monsters = GetMonsters(level);
            briefs.Add(new LevelBrief
            {
                Level = level,
                Number = level,
                Building = buildings[level],
                WallSet = wallSets[level],
                GateStyle = gates[level],
                IsIntro = IsIntro(level, gates[level]),
                HitPoints = Math.Max(briefs[^1].HitPoints, (int)MathF.Round(MathF.Exp(density) * draft.FloorPixels)),
                SpawnedShare = level == firstMonsters ? 0 : draft.SpawnedShare,
                FloorPixels = draft.FloorPixels,
                Rooms = draft.Rooms,
                SecretClosets = draft.SecretClosets,
                DynamiteSites = draft.DynamiteSites,
                NewWeapons = newWeapons,
                Weapons = weapons,
                Pickups = DrawPickups(rng, level, draft.PickupCounts, arsenal, next == default ? null : next),
                Monsters = monsters,
                NewMonsters = _model.Monsters.Where(kind => kind.FirstLevel == level && level > firstMonsters && monsters.ContainsKey(kind.Id)).Select(kind => kind.Id).ToArray(),
                Bosses = _model.Bosses.Where(kind => kind.FirstLevel == level).Select(kind => kind.Id).ToArray(),
                EndMoney = endMoney[level],
                SecondWing = wings[level],
                WarehouseKind = level < FirstWarehouseLevel + CompactWarehouseLevels ? WarehouseKind.Compact : WarehouseKind.Large,
                MountedCannons = buildings[level] == Building.Warehouse && level is CannonLevelMin or CannonLevelMax ? 1 : 0
            });
        }

        return new CampaignPlan { Levels = briefs };
    }

    private static LevelBrief CreateFirstBrief(FirstLevel first, int endMoney) => new()
    {
        Level = 1,
        Number = 1,
        Building = Building.Grounds,
        WallSet = WallSet.Outdoor,
        GateStyle = LevelStyle.Ungated,
        IsIntro = false,
        HitPoints = first.HitPoints,
        SpawnedShare = 0,
        FloorPixels = 0,
        Rooms = 0,
        SecretClosets = 0,
        DynamiteSites = 0,
        NewWeapons = [],
        Weapons = [],
        Pickups = new Dictionary<KnownObject, int>(),
        Monsters = new Dictionary<KnownObject, float>(),
        NewMonsters = [],
        Bosses = [],
        EndMoney = endMoney,
        MountedCannons = 0,
        OutdoorKind = first.Kind
    };

    private static int SizeLab(int rooms, WallSet wallSet, bool isIntro, LevelStyle gate) => wallSet != WallSet.Basement ? rooms
        : isIntro ? Math.Clamp(rooms, IntroLabMinRooms, IntroLabMaxRooms)
        : Math.Clamp(rooms, LabMinRooms, gate switch
        {
            LevelStyle.LockedDoors => LockedLabMaxRooms,
            LevelStyle.Ungated => UngatedLabMaxRooms,
            _ => LabMaxRooms
        });

    private static float DrawOnLine(Random rng, WallSetLine line, int level, WallSet wallSet) =>
        line.GetValueAt(level, wallSet == WallSet.Concrete) + Math.Clamp(rng.NextNormal(), -MaxDeviations, MaxDeviations) * line.Spread;

    private static float DrawValue(Random rng, LinearFit line, float x) => line.Spread > 0 ? line.GetValueAt(x) + rng.NextNormal() * line.Spread : line.GetValueAt(x);

    private static float DrawRate(Random rng, LinearFit line, float x) => Math.Clamp(DrawValue(rng, line, x), 0, Math.Max(0, line.Max));

    private static float[] DrawRisingValues(Random rng, LinearFit line, int firstPoint, ReadOnlySpan<float> points)
    {
        float[] values = new float[firstPoint + points.Length];
        float[] drawn = new float[points.Length];
        for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
        {
            drawn[pointIndex] = DrawValue(rng, line, points[pointIndex]);
        }

        Array.Sort(drawn);
        drawn.CopyTo(values, firstPoint);
        return values;
    }

    private static WallSet GetWallSet(Building building) => building switch
    {
        Building.Grounds => WallSet.Outdoor,
        Building.UndergroundLab or Building.OfficeBlock or Building.ConferenceBuilding or Building.School or Building.TrainingComplex => WallSet.Basement,
        Building.Warehouse or Building.Prison => WallSet.Concrete,
        _ => throw new ArgumentOutOfRangeException(nameof(building), building, "The building does not have a wall set.")
    };

    private static bool IsIntro(int level, LevelStyle gate) => level == FirstIndoorLevel && gate != LevelStyle.Ungated;

    private static LabWing?[] DrawLabWings(Random rng, Building[] buildings, LevelStyle[] gates)
    {
        var wings = new LabWing?[buildings.Length];
        var used = new HashSet<LabWing>();
        int lastLab = buildings.LastIndexOf(Building.UndergroundLab);
        var levels = Enumerable.Range(0, buildings.Length)
            .Where(level => GetChoices(level).Count > 0)
            .OrderBy(level => GetChoices(level).Count)
            .ThenBy(level => level);

        foreach (int level in levels)
        {
            var free = GetChoices(level).Where(wing => !used.Contains(wing)).ToArray();
            if (free.Length > 0)
            {
                var wing = free[rng.Next(free.Length)];
                wings[level] = wing;
                used.Add(wing);
            }
        }

        return wings;

        IReadOnlyList<LabWing> GetChoices(int level) => buildings[level] == Building.UndergroundLab
            ? GetSecondWings(gates[level], IsIntro(level, gates[level]), level == lastLab)
            : [];
    }

    private static LabWing[] GetSecondWings(LevelStyle gate, bool isIntro, bool isLastLab) => gate switch
    {
        LevelStyle.LockedDoors => isIntro ? [LabWing.Suite] : isLastLab ? [LabWing.BigRoomHalls] : GatedWings,
        LevelStyle.Blackout => DepotWings,
        LevelStyle.Ungated => [LabWing.BigRoomHalls],
        _ => []
    };

    private int GetPay(LevelBrief skipped) => skipped.EndMoney + skipped.Pickups.GetValueOrDefault(KnownObject.Money) * _model.CashValue;

    private Building[] GetBuildings()
    {
        var buildings = new Building[_model.LevelCount + 1];
        buildings[1] = Building.Grounds;
        for (int level = FirstIndoorLevel; level <= _model.LevelCount; level++)
        {
            buildings[level] = level < FirstWarehouseLevel ? Building.UndergroundLab : Building.Warehouse;
        }

        return buildings;
    }

    private LevelDraft DrawDraft(Random rng, int level, WallSet wallSet, LevelStyle gate, LabWing? wing)
    {
        int floor = (int)MathF.Exp(DrawOnLine(rng, _model.FloorPixels, level, wallSet));
        int rooms = DrawRooms(rng, level, wallSet, floor);
        if (level == FirstIndoorLevel)
        {
            rooms = Math.Min(rooms, FirstLevelMaxRooms);
        }

        rooms = SizeLab(rooms, wallSet, IsIntro(level, gate), gate);
        if (wing is not null)
        {
            floor = rooms * LabFloorPerRoom[wing.Value];
        }

        var draft = new LevelDraft
        {
            FloorPixels = floor,
            Rooms = rooms,
            SpawnedShare = 1 / (1 + MathF.Exp(-DrawValue(rng, _model.SpawnedShare, level)))
        };

        float rates = floor / PixelsPerRate;
        foreach (var (category, line) in _model.PickupRates)
        {
            draft.PickupCounts[category] = (int)MathF.Round(DrawRate(rng, line, level) * rates);
        }

        bool isBasement = wallSet == WallSet.Basement;
        draft.SecretClosets = isBasement ? Math.Min(MaxSecretClosets, (int)MathF.Round(DrawRate(rng, _model.SecretClosets, level) * rates)) : 0;
        draft.PickupCounts[ItemCategory.Money] = isBasement
            ? (int)MathF.Round(draft.SecretClosets * CashPerCloset[rng.Next(CashPerCloset.Length)] + LabOpenCash[rng.Next(LabOpenCash.Length)] * rates)
            : WarehouseCash[rng.Next(WarehouseCash.Length)];

        draft.DynamiteSites = _model.DynamiteSites.TryGetValue(gate, out var siteRate)
            ? Math.Min((int)MathF.Round(DrawRate(rng, siteRate, level) * rates), _model.MaxDynamiteSites[gate])
            : 0;

        return draft;
    }

    private Dictionary<KnownObject, float> GetMonsters(int level)
    {
        var line = _model.MonsterHitPoints;
        var kinds = _model.Monsters.Where(kind => kind.FirstLevel <= level).ToArray();
        float target = MathF.Exp(line.GetValueAt(level));
        float low = kinds.Select(kind => MathF.Log(Math.Max(1, kind.HitPoints))).DefaultIfEmpty(0).Min() - 3 * line.Spread;
        float high = kinds.Select(kind => MathF.Log(Math.Max(1, kind.HitPoints))).DefaultIfEmpty(0).Max() + 3 * line.Spread;
        for (int step = 0; step < CenterSteps; step++)
        {
            float center = (low + high) / 2;
            var weighed = WeighMonsters(center);
            if (weighed.Sum(pair => pair.Value * pair.Key.HitPoints) / Math.Max(1e-9f, weighed.Sum(pair => pair.Value)) < target)
            {
                low = center;
            }
            else
            {
                high = center;
            }
        }

        var weights = WeighMonsters((low + high) / 2).ToDictionary(pair => pair.Key.Id, pair => pair.Value);
        float heaviest = weights.Values.DefaultIfEmpty(0).Max();
        return weights
            .Where(pair => pair.Value >= heaviest * MinMonsterWeight)
            .ToDictionary(pair => pair.Key, pair => pair.Value / heaviest);

        Dictionary<MonsterKind, float> WeighMonsters(float center) => kinds.ToDictionary(kind => kind,
            kind => MathF.Exp(-MathF.Pow(MathF.Log(Math.Max(1, kind.HitPoints)) - center, 2) / (2 * line.Spread * line.Spread)));
    }

    private int DrawRooms(Random rng, int level, WallSet wallSet, int floorPixels)
    {
        float rate = DrawOnLine(rng, _model.Rooms, level, wallSet);
        if (_model.RoomRates.TryGetValue(wallSet, out var range))
        {
            rate = Math.Clamp(rate, range.Min, range.Max);
        }

        int rooms = (int)MathF.Round(floorPixels * MathF.Exp(rate) / PixelsPerRate);
        int max = wallSet == WallSet.Basement ? LabMaxRooms : _model.MaxRooms.GetValueOrDefault(wallSet, rooms);
        return Math.Clamp(rooms, MinRooms, Math.Max(MinRooms, max));
    }

    private LevelStyle[] DrawGates(Random rng, WallSet[] wallSets)
    {
        var gates = new LevelStyle[wallSets.Length];
        bool isOpening = wallSets.Length >= FirstIndoorLevel + OpeningGates.Length
            && wallSets.Skip(FirstIndoorLevel).Take(OpeningGates.Length).All(wallSet => wallSet == WallSet.Basement);

        int past = isOpening ? FirstIndoorLevel + OpeningGates.Length : FirstIndoorLevel;
        if (isOpening)
        {
            OpeningGates.CopyTo(gates, FirstIndoorLevel);
        }

        foreach (var run in Enumerable.Range(past, wallSets.Length - past).GroupBy(level => wallSets[level]))
        {
            var shares = _model.Gates[run.Key];
            float[] weights = shares.Select(share => share.Share).ToArray();
            int[] drawn = run
                .Select(_ => rng.NextWeighted(weights))
                .Order()
                .ToArray();

            foreach ((int level, int shareIndex) in run.Zip(drawn))
            {
                gates[level] = shares[shareIndex].GateStyle;
            }
        }

        return gates;
    }

    private Dictionary<KnownObject, int> DrawWeaponLevels(Random rng, int[] endMoney, int[] cash)
    {
        int count = _model.LevelCount;
        var levels = new Dictionary<KnownObject, int>();
        float[] drawn = DrawRisingValues(rng, _model.WeaponLevels, 1, Enumerable.Range(1, _model.Weapons.Count).Select(rank => (float)rank).ToArray());
        int previous = FirstIndoorLevel;
        for (int rank = 1; rank <= _model.Weapons.Count; rank++)
        {
            var weapon = _model.Weapons[rank - 1];
            int affordable = FirstIndoorLevel;
            int earned = endMoney[1] + cash[1];
            while (affordable <= count && earned < _model.Affordability * _model.WeaponPrices[weapon])
            {
                earned += endMoney[affordable] + cash[affordable];
                affordable++;
            }

            previous = Math.Max(Math.Max(previous, (int)MathF.Round(drawn[rank])), affordable);
            levels[weapon] = previous;
        }

        return levels;
    }

    private Dictionary<KnownObject, int> DrawPickups(Random rng, int level, Dictionary<ItemCategory, int> counts, KnownObject[] arsenal, KnownObject? next)
    {
        var pickups = new Dictionary<KnownObject, int>();
        if (counts.GetValueOrDefault(ItemCategory.Money) > 0)
        {
            pickups[KnownObject.Money] = counts[ItemCategory.Money];
        }

        foreach (var category in SharedCategories)
        {
            var ids = _model.PickupShares.Keys.Where(id => id.PickupCategory == category).ToArray();
            float[] shares = ids.Select(id => Math.Max(0, _model.PickupShares[id].GetValueAt(level))).ToArray();
            if (shares.Sum() <= 0)
            {
                continue;
            }

            for (int pickup = 0; pickup < counts.GetValueOrDefault(category); pickup++)
            {
                var id = ids[rng.NextWeighted(shares)];
                pickups[id] = pickups.GetValueOrDefault(id) + 1;
            }
        }

        var byAge = (next is null ? [] : new[] { next.Value }).Concat(arsenal.Reverse()).ToArray();
        int firstAge = next is null ? 1 : 0;
        var ages = _model.AmmoAges;
        float[] weights = Enumerable.Range(0, byAge.Length)
            .Select(index => index + firstAge < ages.Count ? ages[index + firstAge] : 0)
            .ToArray();

        if (weights.Sum() > 0)
        {
            for (int pickup = 0; pickup < counts.GetValueOrDefault(ItemCategory.Ammo); pickup++)
            {
                var ammo = byAge[rng.NextWeighted(weights)].WeaponAmmo!.Value;
                pickups[ammo] = pickups.GetValueOrDefault(ammo) + 1;
            }
        }

        return pickups;
    }
}
