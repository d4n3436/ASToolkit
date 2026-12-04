namespace ASToolkit.Generation.Model;

internal readonly record struct Door(int A, int B, DoorStyle Style, GridEdge Origin, int Length)
{
    public int GetOther(int room) => room == A ? B : A;

    public GridEdge[] GetEdges() => Enumerable.Range(0, Length).Select(Origin.MoveAlong).ToArray();
}
