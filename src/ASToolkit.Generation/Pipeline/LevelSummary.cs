namespace ASToolkit.Generation.Pipeline;

/// <summary>
/// Represents the size of a generated level.
/// </summary>
/// <param name="Rooms">The number of rooms, or 0 for an outdoor level.</param>
/// <param name="Doors">The number of doors between rooms, or 0 for an outdoor level.</param>
/// <param name="Phases">The number of phases unlocked in turn by the player, or 0 for an outdoor level.</param>
/// <param name="HitPoints">The hit points of the monsters placed in the level.</param>
public readonly record struct LevelSummary(int Rooms, int Doors, int Phases, int HitPoints);
