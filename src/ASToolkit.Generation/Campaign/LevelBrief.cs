using System.Collections.ObjectModel;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Campaign;

/// <summary>
/// Represents the targets set by the campaign planner for a generated level.
/// </summary>
public sealed record LevelBrief
{
    /// <summary>
    /// Gets the number of the campaign level the brief is for, starting at 1.
    /// </summary>
    public required int Level { get; init; }

    /// <summary>
    /// Gets the number the level is played as in its campaign or add-on, from 1.
    /// </summary>
    public required int Number { get; init; }

    /// <summary>
    /// Gets the kind of building the level is.
    /// </summary>
    public required Building Building { get; init; }

    /// <summary>
    /// Gets the wall set of the level.
    /// </summary>
    public required WallSet WallSet { get; init; }

    /// <summary>
    /// Gets the gate style of the level.
    /// </summary>
    public required LevelStyle GateStyle { get; init; }

    /// <summary>
    /// Gets a value indicating whether the level is the first gated indoor level of its campaign, built small.
    /// </summary>
    public bool IsIntro { get; init; }

    /// <summary>
    /// Gets the hit points of the placed and spawned monsters of the level.
    /// </summary>
    public required int HitPoints { get; init; }

    /// <summary>
    /// Gets the share of the level's hit points in spawned monsters.
    /// </summary>
    public float SpawnedShare { get; init; }

    /// <summary>
    /// Gets the floor area of the level in square pixels.
    /// </summary>
    public int FloorPixels { get; init; }

    /// <summary>
    /// Gets the number of rooms of the level.
    /// </summary>
    public int Rooms { get; init; }

    /// <summary>
    /// Gets the number of secret closets of the level.
    /// </summary>
    public int SecretClosets { get; init; }

    /// <summary>
    /// Gets the weapons that no earlier level of the campaign has.
    /// </summary>
    public IReadOnlyList<KnownObject> NewWeapons { get; init; } = [];

    /// <summary>
    /// Gets the weapon pickups of the level.
    /// </summary>
    public IReadOnlyList<KnownObject> Weapons { get; init; } = [];

    /// <summary>
    /// Gets the health, armor, ammunition, cash, implant and bonus pickups of the level.
    /// </summary>
    public IReadOnlyDictionary<KnownObject, int> Pickups { get; init; } = ReadOnlyDictionary<KnownObject, int>.Empty;

    /// <summary>
    /// Gets the monster kinds of the level's stationary groups and ambushes, each with its weight in a draw of one monster.
    /// </summary>
    public IReadOnlyDictionary<KnownObject, float> Monsters { get; init; } = ReadOnlyDictionary<KnownObject, float>.Empty;

    /// <summary>
    /// Gets the monster kinds that first appear on the level.
    /// </summary>
    public IReadOnlyList<KnownObject> NewMonsters { get; init; } = [];

    /// <summary>
    /// Gets the bosses of the level.
    /// </summary>
    public IReadOnlyList<KnownObject> Bosses { get; init; } = [];

    /// <summary>
    /// Gets the money paid by the game at the end of the level.
    /// </summary>
    public required int EndMoney { get; init; }

    /// <summary>
    /// Gets the mounted cannons of the level.
    /// </summary>
    public int MountedCannons { get; init; }

    /// <summary>
    /// Gets the dynamite sites of the level.
    /// </summary>
    public int DynamiteSites { get; init; }

    /// <summary>
    /// Gets the second wing of a lab level.
    /// </summary>
    public LabWing? SecondWing { get; init; }

    /// <summary>
    /// Gets the kind of a warehouse level.
    /// </summary>
    public WarehouseKind WarehouseKind { get; init; }

    /// <summary>
    /// Gets the kind of outdoor level a level 1 is.
    /// </summary>
    public OutdoorKind? OutdoorKind { get; init; }
}
