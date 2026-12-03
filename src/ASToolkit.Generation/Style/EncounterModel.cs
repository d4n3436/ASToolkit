using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a style's fights.
/// </summary>
public sealed record EncounterModel
{
    /// <summary>
    /// Represents the number of size classes in each of the room and hall groups.
    /// </summary>
    public const int SizeBands = 3;

    /// <summary>
    /// Represents the size of the screen used for the fight measures, in pixels.
    /// </summary>
    public static readonly SizeF Screen = new(1280, 720);

    private const int MidAreaPixels = 100_000;
    private const int LargeAreaPixels = 400_000;

    /// <summary>
    /// Gets the median spacing of the monsters of a stationary group, in pixels.
    /// </summary>
    public required float Spacing { get; init; }

    /// <summary>
    /// Gets the stationary monsters per px² of rooms and halls by wall set, empty ones included, in ascending order.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, IReadOnlyList<IReadOnlyList<float>>> PlaceCrowds { get; init; }

    /// <summary>
    /// Gets the power of a room's floor that its fights' hit points grow with.
    /// </summary>
    public required float AreaExponent { get; init; }

    /// <summary>
    /// Gets the counts of monsters released by the spawners of ambushes, in ascending order.
    /// </summary>
    public required IReadOnlyList<int> SpawnerSizes { get; init; }

    /// <summary>
    /// Gets the ambushes released from spawn closets per regular room of a basement level.
    /// </summary>
    public required float ClosetsPerRoom { get; init; }

    /// <summary>
    /// Gets the endless generators per dynamite site by wall set.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, float> GeneratorsPerSite { get; init; }

    /// <summary>
    /// Gets the fence generators of a room that has any.
    /// </summary>
    public required float GeneratorsPerRoom { get; init; }

    /// <summary>
    /// Gets the fights a level has per screen of its floor.
    /// </summary>
    public required float FightsPerScreen { get; init; }

    /// <summary>
    /// Gets the minimum distance in pixels between two spawners of one fight.
    /// </summary>
    public required float SpawnerSpacing { get; init; }

    /// <summary>
    /// Gets the maximum distance in pixels from a spawner to its trigger.
    /// </summary>
    public required float SpawnerReach { get; init; }

    /// <summary>
    /// Gets the median share of a phase's hit points that its largest fight has.
    /// </summary>
    public required float ClimaxShare { get; init; }

    /// <summary>
    /// Gets the positions of the phases' largest fights along their phases, from 0 at the entrance to 1 at the end, in ascending order.
    /// </summary>
    public required IReadOnlyList<float> ClimaxPositions { get; init; }

    /// <summary>
    /// Gets the number of encounters each fight has, in ascending order.
    /// </summary>
    public required IReadOnlyList<int> EncountersPerFight { get; init; }

    /// <summary>
    /// Gets the median share of a fight's hit points that its largest encounter has, over the fights of more than one encounter.
    /// </summary>
    public required float LeadShare { get; init; }

    /// <summary>
    /// Gets the stationary encounters too small to count as fights that a level has per screen of its floor.
    /// </summary>
    public required float SkirmishesPerScreen { get; init; }

    /// <summary>
    /// Gets the median share of a level's hit points that its encounters too small to count as fights have.
    /// </summary>
    public required float SkirmishShare { get; init; }

    /// <summary>
    /// Returns the size class of a place, counted apart for halls and rooms.
    /// </summary>
    /// <param name="isHall">Whether the place is a hall or corridor.</param>
    /// <param name="areaPixels">The floor of the place in px².</param>
    /// <returns>The size class, from 0 for small rooms to <see cref="SizeBands"/> times 2 less one for large halls.</returns>
    public static int GetSizeClass(bool isHall, float areaPixels) =>
        (isHall ? SizeBands : 0) + (areaPixels < MidAreaPixels ? 0 : areaPixels < LargeAreaPixels ? 1 : 2);

    /// <summary>
    /// Returns the stationary monsters per px² of the places of one class, empty ones included, in ascending order.
    /// </summary>
    /// <param name="wallSet">The wall set of the level.</param>
    /// <param name="isHall">Whether the place is a hall or corridor.</param>
    /// <param name="areaPixels">The floor of the place in px².</param>
    /// <returns>The densities.</returns>
    public IReadOnlyList<float> GetStandingDensities(WallSet wallSet, bool isHall, float areaPixels) => PlaceCrowds[wallSet][GetSizeClass(isHall, areaPixels)];
}
