namespace ASToolkit.Analysis.Navigation;

internal readonly record struct CellDistance(float Distance, int Cell) : IComparable<CellDistance>
{
    public int CompareTo(CellDistance other)
    {
        int byDistance = Distance.CompareTo(other.Distance);

        return byDistance != 0 ? byDistance : Cell.CompareTo(other.Cell);
    }
}
