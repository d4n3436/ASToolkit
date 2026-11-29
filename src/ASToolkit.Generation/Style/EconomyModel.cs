using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a style's pickups and objectives.
/// </summary>
public sealed record EconomyModel
{
    /// <summary>
    /// Gets the share of each category's pickups that lie in crates.
    /// </summary>
    public required IReadOnlyDictionary<ItemCategory, FittedValue<float>> CrateShares { get; init; }

    /// <summary>
    /// Gets the walls around each category's piles.
    /// </summary>
    public required IReadOnlyDictionary<ItemCategory, FittedValue<IReadOnlyList<PartSpot>>> PileSpots { get; init; }

    /// <summary>
    /// Gets the pickups per pixel of floor in rooms off the routes from the start to the objectives, relative to rooms on them.
    /// </summary>
    public required FittedValue<float> OffTourWeight { get; init; }

    /// <summary>
    /// Gets the categories of the pickups other than weapons in secret closets.
    /// </summary>
    public required FittedValue<IReadOnlyList<ItemCategory>> ClosetItems { get; init; }

    /// <summary>
    /// Gets the pickup counts of the secret closets that hold any.
    /// </summary>
    public required FittedValue<IReadOnlyList<int>> ClosetSizes { get; init; }

    /// <summary>
    /// Gets the share of spawn closets that hold pickups.
    /// </summary>
    public required FittedValue<float> StockedSpawnClosets { get; init; }

    /// <summary>
    /// Gets the walking distances from the start to the dynamite sites as shares of the level's longest walking distance.
    /// </summary>
    public required FittedValue<IReadOnlyList<float>> SitePositions { get; init; }

    /// <summary>
    /// Gets the median walking distance from a batch of charges to the next site of its phase as a share of the level's longest walking distance.
    /// </summary>
    public required FittedValue<float> ChargeLead { get; init; }

    /// <summary>
    /// Gets the share of levels with dynamite sites that hold charges in the start room.
    /// </summary>
    public required FittedValue<float> StartBatchShare { get; init; }

    /// <summary>
    /// Gets the share of levels with a checkpoint.
    /// </summary>
    public required FittedValue<float> CheckpointShare { get; init; }
}
