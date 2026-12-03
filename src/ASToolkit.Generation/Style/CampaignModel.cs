using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a style's campaigns.
/// </summary>
public sealed class CampaignModel
{
    /// <summary>
    /// Gets the number of levels of a campaign.
    /// </summary>
    public required int LevelCount { get; init; }

    /// <summary>
    /// Gets the money of a cash pickup.
    /// </summary>
    public required int CashValue { get; init; }

    /// <summary>
    /// Gets the natural logarithm of the hit points of a level's monsters per px² of its floor by the level.
    /// </summary>
    public required LinearFit HitPoints { get; init; }

    /// <summary>
    /// Gets the range of the natural logarithm of the hit points per px² of floor over the campaign's levels.
    /// </summary>
    public required ValueRange<float> HitPointDensities { get; init; }

    /// <summary>
    /// Gets the mean natural logarithm of the hit points per px² of floor on the style's last levels.
    /// </summary>
    public required float LastHitPointDensity { get; init; }

    /// <summary>
    /// Gets the log-odds of the share of a level's hit points in spawned monsters by level.
    /// </summary>
    public required LinearFit SpawnedShare { get; init; }

    /// <summary>
    /// Gets the line of the natural logarithm of a level's floor area in square pixels over the level number.
    /// </summary>
    public required WallSetLine FloorPixels { get; init; }

    /// <summary>
    /// Gets the line of the logarithm of rooms per million floor pixels over the level number.
    /// </summary>
    public required WallSetLine Rooms { get; init; }

    /// <summary>
    /// Gets the minimum and maximum natural logarithm of rooms per million floor pixels among the fitting levels of each wall set.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, ValueRange<float>> RoomRates { get; init; }

    /// <summary>
    /// Gets the maximum number of rooms that a fitting level of each wall set has.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, int> MaxRooms { get; init; }

    /// <summary>
    /// Gets the natural logarithm of the money paid by the game at the end of a level by the natural logarithm of the level.
    /// </summary>
    public required LinearFit EndMoney { get; init; }

    /// <summary>
    /// Gets the buildings of the levels after the first in campaign order, with their shares and wall sets.
    /// </summary>
    public required IReadOnlyList<BuildingShare> Buildings { get; init; }

    /// <summary>
    /// Gets the gate styles of the levels of each wall set in the order the campaigns introduce them.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, IReadOnlyList<GateShare>> Gates { get; init; }

    /// <summary>
    /// Gets the weapon pickups from the cheapest in the shop to the dearest.
    /// </summary>
    public required IReadOnlyList<KnownObject> Weapons { get; init; }

    /// <summary>
    /// Gets the shop price of each weapon.
    /// </summary>
    public required IReadOnlyDictionary<KnownObject, int> WeaponPrices { get; init; }

    /// <summary>
    /// Gets the first level of a weapon by its place in the price order, from 1.
    /// </summary>
    public required LinearFit WeaponLevels { get; init; }

    /// <summary>
    /// Gets the minimum share of a new weapon's price that the money paid and picked up before the weapon's level reaches.
    /// </summary>
    public required float Affordability { get; init; }

    /// <summary>
    /// Gets the number of a level's pickups of weapons that earlier levels have, by level.
    /// </summary>
    public required LinearFit RepeatedWeapons { get; init; }

    /// <summary>
    /// Gets the pickups of each category per million square pixels of floor by level.
    /// </summary>
    public required IReadOnlyDictionary<ItemCategory, LinearFit> PickupRates { get; init; }

    /// <summary>
    /// Gets the share of each health, armor, implant and bonus pickup in its category by level.
    /// </summary>
    public required IReadOnlyDictionary<KnownObject, LinearFit> PickupShares { get; init; }

    /// <summary>
    /// Gets the share of the ammunition of each weapon by age, first the weapon that comes next, then the newest and on to the oldest.
    /// </summary>
    public required IReadOnlyList<float> AmmoAges { get; init; }

    /// <summary>
    /// Gets the secret closets of a level of basement walls per million square pixels of floor by level.
    /// </summary>
    public required LinearFit SecretClosets { get; init; }

    /// <summary>
    /// Gets the dynamite sites of an indoor level per million square pixels of floor by level, by gate style.
    /// </summary>
    public required IReadOnlyDictionary<LevelStyle, LinearFit> DynamiteSites { get; init; }

    /// <summary>
    /// Gets the most dynamite sites an indoor level has, by gate style.
    /// </summary>
    public required IReadOnlyDictionary<LevelStyle, int> MaxDynamiteSites { get; init; }

    /// <summary>
    /// Gets the monster kinds of the style's stationary groups and ambushes, excluding the bosses, with the first level of each.
    /// </summary>
    public required IReadOnlyList<MonsterKind> Monsters { get; init; }

    /// <summary>
    /// Gets the natural logarithm of the mean hit points of a level's monsters by level, with the spread of one level's monsters about that mean.
    /// </summary>
    public required LinearFit MonsterHitPoints { get; init; }

    /// <summary>
    /// Gets the boss kinds of the style with the first level of each.
    /// </summary>
    public required IReadOnlyList<MonsterKind> Bosses { get; init; }

    /// <summary>
    /// Gets the level 1s that generated level 1s are built after.
    /// </summary>
    public required IReadOnlyList<FirstLevel> FirstLevels { get; init; }
}
