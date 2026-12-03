namespace ASToolkit.Bot;

/// <summary>
/// Represents the results of a campaign run and the player's state at its end.
/// </summary>
/// <param name="Levels">The results of the levels played, in campaign order.</param>
/// <param name="State">The money and equipment the player has after the last completed level.</param>
/// <param name="IsCompleted">Whether every given level was completed.</param>
public sealed record CampaignResult(IReadOnlyList<PlaythroughResult> Levels, CampaignState State, bool IsCompleted);
