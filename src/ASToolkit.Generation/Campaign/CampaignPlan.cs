namespace ASToolkit.Generation.Campaign;

/// <summary>
/// Represents a generated campaign.
/// </summary>
public sealed record CampaignPlan
{
    /// <summary>
    /// Gets the brief of each level from level 1.
    /// </summary>
    public required IReadOnlyList<LevelBrief> Levels { get; init; }
}
