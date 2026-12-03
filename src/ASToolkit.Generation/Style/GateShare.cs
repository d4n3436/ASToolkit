using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the share of a wall set's levels that one gate style closes.
/// </summary>
/// <param name="GateStyle">The gate style.</param>
/// <param name="Share">The share of the wall set's levels closed by the gate style.</param>
public readonly record struct GateShare(LevelStyle GateStyle, float Share);
