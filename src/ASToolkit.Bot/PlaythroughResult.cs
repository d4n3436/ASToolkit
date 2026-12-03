using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

/// <summary>
/// Represents the outcome of a bot player's playthrough of one level.
/// </summary>
/// <param name="StartingLoadout">The equipment the player has at the start of the level, after shopping.</param>
/// <param name="Survived">Whether the player met the level's victory condition alive.</param>
/// <param name="Time">The time the playthrough took in milliseconds.</param>
/// <param name="Progress">The share of the tour walked by the player.</param>
/// <param name="Kills">The number of monsters killed.</param>
/// <param name="Respawns">The number of extra lives used during the level.</param>
/// <param name="MinHealth">The lowest health the player had.</param>
/// <param name="Money">The money of the player when the run ended, including the money at the start of the level.</param>
/// <param name="Implants">The implants the player has at the end.</param>
/// <param name="Pickups">The pickups the player picked up, in order.</param>
/// <param name="Items">The utility items the player has at the end of the level.</param>
/// <param name="Ammo">The ammunition left for each weapon other than the pistols that the player has at the end, keyed by the weapon pickup.</param>
/// <param name="Script">The times of the level script's events in the playthrough.</param>
/// <param name="Demo">The demo the run recorded, or null when the run didn't record a demo.</param>
/// <param name="Attempt">The zero-based attempt of the level this run was, counting the failed runs before it.</param>
public sealed record PlaythroughResult(
    PlayerLoadout? StartingLoadout,
    bool Survived,
    int Time,
    float Progress,
    int Kills,
    int Respawns,
    int MinHealth,
    int Money,
    PlayerImplants Implants,
    IReadOnlyList<KnownObject> Pickups,
    IReadOnlyDictionary<KnownObject, int> Items,
    IReadOnlyDictionary<KnownObject, int> Ammo,
    ScriptTimeline Script,
    DemoResource? Demo,
    int Attempt = 0);
