namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents the cell with the highest rating among the cells offered so far.
/// </summary>
public struct BestCell
{
    private float _floor;

    /// <summary>
    /// Initializes a new instance of the <see cref="BestCell"/> structure.
    /// </summary>
    /// <param name="floor">The rating a cell has to beat.</param>
    public BestCell(float floor)
    {
        _floor = floor;
        Cell = -1;
    }

    /// <summary>
    /// Gets the index of the best cell, or -1 if no cell beat the floor.
    /// </summary>
    public int Cell { get; private set; }

    /// <summary>
    /// Offers a cell.
    /// </summary>
    /// <param name="cell">The index of the cell.</param>
    /// <param name="rating">The rating of the cell, where a higher rating is better.</param>
    /// <returns><see langword="true"/> if the cell is the best so far; otherwise, <see langword="false"/>.</returns>
    public bool Offer(int cell, float rating)
    {
        if (rating <= _floor)
            return false;

        _floor = rating;
        Cell = cell;

        return true;
    }
}
