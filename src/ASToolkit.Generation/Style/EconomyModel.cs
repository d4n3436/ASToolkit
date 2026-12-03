using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a style's pickups and objectives.
/// </summary>
public sealed record EconomyModel
{
    /// <summary>
    /// Gets the share of each category's pickups that are in crates.
    /// </summary>
    public required IReadOnlyDictionary<ItemCategory, float> CrateShares { get; init; }

    /// <summary>
    /// Gets the walls around each category's piles.
    /// </summary>
    public required IReadOnlyDictionary<ItemCategory, IReadOnlyList<PartSpot>> PileSpots { get; init; }

    /// <summary>
    /// Gets the pickups per pixel of floor in rooms off the routes from the start to the objectives, relative to rooms on them.
    /// </summary>
    public required float OffTourWeight { get; init; }

    /// <summary>
    /// Gets the categories of the pickups other than weapons in secret closets.
    /// </summary>
    public required IReadOnlyList<ItemCategory> ClosetItems { get; init; }

    /// <summary>
    /// Gets the pickup counts of the secret closets that have any.
    /// </summary>
    public required IReadOnlyList<int> ClosetSizes { get; init; }

    /// <summary>
    /// Gets the share of spawn closets that have pickups.
    /// </summary>
    public required float StockedSpawnClosets { get; init; }

    /// <summary>
    /// Gets the walking distances from the start to the dynamite sites as shares of the level's longest walking distance.
    /// </summary>
    public required IReadOnlyList<float> SitePositions { get; init; }

    /// <summary>
    /// Gets the median walking distance from a batch of charges to the next site of its phase as a share of the level's longest walking distance.
    /// </summary>
    public required float ChargeLead { get; init; }

    /// <summary>
    /// Gets the share of levels with dynamite sites that have charges in the start room.
    /// </summary>
    public required float StartBatchShare { get; init; }

    /// <summary>
    /// Gets the share of levels with a checkpoint.
    /// </summary>
    public required float CheckpointShare { get; init; }
}
