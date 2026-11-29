using System.Drawing;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a style's fights.
/// </summary>
public sealed record EncounterModel
{
    /// <summary>
    /// The number of place size classes in each of the room and hall groups.
    /// </summary>
    public const int SizeBands = 3;

    /// <summary>
    /// Represents the size of the screen the fight measures are taken on, in pixels.
    /// </summary>
    public static readonly SizeF Screen = new(1280, 720);

    /// <summary>
    /// Gets the median spacing of the monsters of a standing group, in pixels.
    /// </summary>
    public required FittedValue<float> Spacing { get; init; }

    /// <summary>
    /// Gets the standing monsters per px² of rooms and halls by wall set, empty ones included, in ascending order.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, IReadOnlyList<IReadOnlyList<float>>> PlaceCrowds { get; init; }

    /// <summary>
    /// Gets the power of a room's floor that its fights' hit points grow with.
    /// </summary>
    public required FittedValue<float> AreaExponent { get; init; }

    /// <summary>
    /// Gets the counts of monsters the spawners of ambushes release, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<int>> SpawnerSizes { get; init; }

    /// <summary>
    /// Gets the ambushes released from spawn closets per regular room of a basement level.
    /// </summary>
    public required FittedValue<float> ClosetsPerRoom { get; init; }

    /// <summary>
    /// Gets the endless generators per dynamite site by wall set.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, FittedValue<float>> GeneratorsPerSite { get; init; }

    /// <summary>
    /// Gets the fence generators of a room that holds any.
    /// </summary>
    public required FittedValue<float> GeneratorsPerRoom { get; init; }

    /// <summary>
    /// Gets the fights a level holds per screen of its floor.
    /// </summary>
    public required FittedValue<float> FightsPerScreen { get; init; }

    /// <summary>
    /// Gets the minimum distance in pixels between two spawners of one fight.
    /// </summary>
    public required FittedValue<float> SpawnerSpacing { get; init; }

    /// <summary>
    /// Gets the maximum distance in pixels from a spawner to its trigger.
    /// </summary>
    public required FittedValue<float> SpawnerReach { get; init; }

    /// <summary>
    /// Gets the median share of a phase's hit points that its largest fight holds.
    /// </summary>
    public required FittedValue<float> ClimaxShare { get; init; }

    /// <summary>
    /// Gets the positions of the phases' largest fights along their phases, from 0 at the entrance to 1 at the end, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<float>> ClimaxPositions { get; init; }

    /// <summary>
    /// Gets the number of encounters each fight holds, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<int>> EncountersPerFight { get; init; }

    /// <summary>
    /// Gets the median share of a fight's hit points that its largest encounter holds, over the fights of more than one encounter.
    /// </summary>
    public required FittedValue<float> LeadShare { get; init; }

    /// <summary>
    /// Gets the standing encounters too small to count as fights that a level holds per screen of its floor.
    /// </summary>
    public required FittedValue<float> SkirmishesPerScreen { get; init; }

    /// <summary>
    /// Gets the median share of a level's hit points that its encounters too small to count as fights hold.
    /// </summary>
    public required FittedValue<float> SkirmishShare { get; init; }

    /// <summary>
    /// Returns the size class of a place: small, medium or large, counted apart for halls and rooms.
    /// </summary>
    /// <param name="isHall">Whether the place is a hall or corridor rather than a room.</param>
    /// <param name="areaPixels">The floor of the place in px².</param>
    /// <returns>The size class, from 0 for small rooms to <see cref="SizeBands"/> times 2 less one for large halls.</returns>
    public static int GetSizeClass(bool isHall, float areaPixels) =>
        (isHall ? SizeBands : 0) + (areaPixels < LevelPlace.MidAreaPixels ? 0 : areaPixels < LevelPlace.LargeAreaPixels ? 1 : 2);

    /// <summary>
    /// Returns the standing monsters per px² of the places of one class, empty ones included, in ascending order.
    /// </summary>
    /// <param name="wallSet">The wall set of the level.</param>
    /// <param name="isHall">Whether the place is a hall or corridor rather than a room.</param>
    /// <param name="areaPixels">The floor of the place in px².</param>
    /// <returns>The densities.</returns>
    public IReadOnlyList<float> GetStandingDensities(WallSet wallSet, bool isHall, float areaPixels) =>
        (PlaceCrowds.TryGetValue(wallSet, out var crowds) ? crowds : PlaceCrowds.Values.First())[GetSizeClass(isHall, areaPixels)];
}
