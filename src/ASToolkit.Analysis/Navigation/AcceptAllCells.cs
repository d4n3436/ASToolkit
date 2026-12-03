namespace ASToolkit.Analysis.Navigation;

internal readonly struct AcceptAllCells : ICellFilter
{
    public bool IsAccepted(int cell) => true;
}
