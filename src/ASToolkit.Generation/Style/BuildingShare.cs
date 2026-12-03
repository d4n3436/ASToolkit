using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the share of a building among a style's levels after level 1, with where its levels fall in their campaigns.
/// </summary>
/// <param name="Building">The building.</param>
/// <param name="Share">The share of the levels after the first that are the building, among the drawn buildings.</param>
/// <param name="Position">The mean place of the building's levels in their campaigns, from 0 at the second level to 1 at the last.</param>
/// <param name="Samples">The number of levels that are the building.</param>
/// <param name="IsRequired">Whether every generated campaign has at least one level of the building.</param>
public sealed record BuildingShare(Building Building, float Share, float Position, int Samples, bool IsRequired);
