namespace ASToolkit.Generation.Buildings;

internal sealed class TemplateRooms<TNode>
    where TNode : class
{
    private readonly Dictionary<TNode, List<int>> _rooms = new(ReferenceEqualityComparer.Instance);
    private readonly List<TNode> _order = [];

    public TemplateRooms(int hall)
    {
        Hall = hall;
    }

    public int Hall { get; }

    public List<int> this[TNode node] => _rooms[node];

    public void Open(TNode node)
    {
        _rooms[node] = [];
        _order.Add(node);
    }

    public void Add(TNode node, int room) => _rooms[node].Add(room);

    public int Resolve(HostPick<TNode> pick, TNode node, int index) => pick.Kind switch
    {
        HostKind.Hall => Hall,
        HostKind.Previous when index == 0 => pick.Node is null ? Hall : _rooms[pick.Node][0],
        HostKind.Previous => _rooms[node][index - 1],
        HostKind.Same => _rooms[pick.Node!][Math.Min(index, _rooms[pick.Node!].Count - 1)],
        HostKind.Last => _rooms[pick.Node!].Count > 0 ? _rooms[pick.Node!][^1] : _rooms[_order[0]][0],
        HostKind.Cycle => _rooms[pick.Node!][index % _rooms[pick.Node!].Count],
        HostKind.First => _rooms[pick.Node!][0],
        _ => throw new ArgumentOutOfRangeException(nameof(pick), pick.Kind, "Cannot resolve this pick from the placed rooms alone.")
    };

    public TemplateRooms<TNode> Map(Func<int, int> map)
    {
        var mapped = new TemplateRooms<TNode>(map(Hall));
        foreach (var node in _order)
        {
            mapped.Open(node);
            mapped[node].AddRange(_rooms[node].Select(map));
        }

        return mapped;
    }
}
