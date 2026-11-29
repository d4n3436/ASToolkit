namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a level 1 that generated level 1s are built after.
/// </summary>
/// <param name="Kind">The kind of outdoor level.</param>
/// <param name="HitPoints">The hit points of the level's standing and spawned monsters.</param>
/// <param name="Money">The money of the level's cash pickups.</param>
public readonly record struct FirstLevel(OutdoorKind Kind, int HitPoints, int Money);
