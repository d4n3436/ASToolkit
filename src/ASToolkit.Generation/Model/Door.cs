namespace ASToolkit.Generation.Model;

internal readonly record struct Door(int A, int B, DoorStyle Style, GridEdge Origin, int Length)
{
    public int GetOther(int room) => room == A ? B : A;

    public GridEdge[] GetEdges()
    {
        var edges = new GridEdge[Length];
        for (int i = 0; i < edges.Length; i++)
        {
            edges[i] = Origin.MoveAlong(i);
        }

        return edges;
    }
}
