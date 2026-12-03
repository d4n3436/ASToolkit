using System.Collections.Frozen;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

/// <summary>
/// Represents the money and equipment the player has between campaign levels.
/// </summary>
/// <param name="Money">The money the player has before shopping.</param>
/// <param name="Loadout">The equipment from the previous level.</param>
public sealed record CampaignState(int Money, PlayerLoadout Loadout)
{
    /// <summary>
    /// Represents the money the player has when a new campaign starts.
    /// </summary>
    public const int StartingMoney = 20;

    /// <summary>
    /// Represents the extra lives the player has when a new campaign starts.
    /// </summary>
    public const int StartingLives = 2;

    /// <summary>
    /// Creates the state of a new campaign, or of one started at a later level.
    /// </summary>
    /// <param name="money">The money the player has before shopping.</param>
    /// <returns>The campaign state with the money and the starting lives.</returns>
    public static CampaignState CreateInitial(int money = StartingMoney) => new(money,
        new PlayerLoadout(0, FrozenDictionary<KnownObject, int>.Empty, default)
        { Items = new Dictionary<KnownObject, int> { [KnownObject.ExtraLife] = StartingLives }.ToFrozenDictionary() });
}
