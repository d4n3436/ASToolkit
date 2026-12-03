namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Defines a filter for the cells <see cref="WalkGrid.FindPassableCell{TFilter}"/> considers.
/// </summary>
public interface ICellFilter
{
    /// <summary>
    /// Determines whether a cell can be the result of the search.
    /// </summary>
    /// <param name="cell">The index of the cell.</param>
    /// <returns><see langword="true"/> if the search may return the cell; otherwise, <see langword="false"/>.</returns>
    bool IsAccepted(int cell);
}
