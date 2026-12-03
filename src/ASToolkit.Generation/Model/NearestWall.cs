namespace ASToolkit.Generation.Model;

/// <summary>
/// Represents the wall nearest to a spot.
/// </summary>
/// <param name="Side">The side of the wall that faces the spot.</param>
/// <param name="Distance">The distance to the wall, in cells.</param>
public readonly record struct NearestWall(WallSides Side, float Distance);
