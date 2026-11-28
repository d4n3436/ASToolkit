using System.Drawing;
using ASToolkit.Analysis.Levels;
using ASToolkit.Core;

namespace ASToolkit.Generation.Buildings;

/// <summary>
/// Represents the unit and opening sizes that a wall set builds with.
/// </summary>
/// <param name="WallSet">The wall set.</param>
/// <param name="UnitCells">The number of cells in one layout unit.</param>
/// <param name="ArchWidth">The range of arch widths, in cells.</param>
public sealed record WallSetSettings(
    WallSet WallSet,
    int UnitCells,
    ValueRange<int> ArchWidth)
{
    /// <summary>
    /// Represents the settings of the basement set, which is built of one cell per unit.
    /// </summary>
    public static readonly WallSetSettings Basement = new(WallSet.Basement, 1, (1, 2));

    /// <summary>
    /// Represents the settings of the concrete set, which is built of 2 by 2 cells per unit.
    /// </summary>
    public static readonly WallSetSettings Concrete = new(WallSet.Concrete, 2, (1, 2));

    /// <summary>
    /// Gets the floor of one layout unit, in px².
    /// </summary>
    public float UnitPixels => 2 * Step.X * Step.Y * UnitCells * UnitCells;

    /// <summary>
    /// Gets the lattice whose cells are layout units.
    /// </summary>
    public Lattice UnitLattice => new(Step.X * UnitCells, Step.Y * UnitCells);

    private PointF Step => WallSet == WallSet.Basement ? Lattice.BasementStep : Lattice.ConcreteStep;

    /// <summary>
    /// Returns the settings of a wall set.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <returns>The settings of the basement set for basement levels, otherwise those of the concrete set.</returns>
    public static WallSetSettings For(WallSet wallSet) => wallSet == WallSet.Basement ? Basement : Concrete;
}
