using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a candidate level that a generated level can match in wall set, gate style, hit points and money.
/// </summary>
/// <param name="Name">The map name of the level.</param>
/// <param name="WallSet">The wall set of the level's walls.</param>
/// <param name="GateStyle">The gate style of the level.</param>
/// <param name="HitPoints">The hit points of the level's standing and spawned monsters.</param>
/// <param name="Money">The money of the level's cash pickups.</param>
public readonly record struct DonorCandidate(string Name, WallSet WallSet, LevelStyle GateStyle, int HitPoints, int Money);
