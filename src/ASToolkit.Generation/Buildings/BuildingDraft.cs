using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Buildings;

internal sealed class BuildingDraft
{
    private int _group;

    public BuildingDraft(BuildingRequest request, GrammarRandom random)
    {
        Request = request;
        Random = random;
    }

    public BuildingRequest Request { get; }

    public GrammarRandom Random { get; }

    public BuildingGrid Grid { get; } = new();

    public List<(int From, int To)> Locks { get; } = [];

    public List<(int Room, int Passage)> Junctions { get; } = [];

    public List<RoomPair> ClosedWalls { get; } = [];

    public List<RoomPair> JammedWalls { get; } = [];

    public List<RoomPair> OpenWalls { get; } = [];

    public List<RoomPair> Shortcuts { get; } = [];

    public int? Start { get; set; }

    public List<int> Keys { get; } = [];

    public int? GateRoom { get; set; }

    public int? Trigger { get; set; }

    public int? End { get; set; }

    public int? Arena { get; set; }

    public List<int> Run { get; set; } = [];

    public HashSet<int> SecondWing { get; } = [];

    public Dictionary<int, float> FightShares { get; } = [];

    public HashSet<int> LockedSiteRooms { get; } = [];

    public float RoomSide { get; set; }

    public Dictionary<int, List<UnitRect>> Shapes { get; } = [];

    public HashSet<int> Shaped { get; } = [];

    public HashSet<int> WingPieces { get; } = [];

    public HashSet<int> KeepsOutline { get; } = [];

    public HashSet<int> OfficeWing { get; } = [];

    public HashSet<int> WingPods { get; } = [];

    public int NewGroup() => ++_group;

    public int AddArm(int owner, UnitRect rect, bool alongU)
    {
        int id = Grid.Add(rect, GridKind.Arm, Grid[owner].Group, Grid[owner].Phase, alongU: alongU, owner: owner);
        Shapes[id] = [rect];
        Shapes[owner].Add(rect);
        return id;
    }

    public UnitRect RectOf(int id) => Grid[id].Rect;

    public IReadOnlyList<UnitRect> GetShapes(int id) => Shapes.TryGetValue(id, out var shapes) ? shapes : [RectOf(id)];

    public int Size(float low, float high) => Math.Max(3, GrammarRandom.Round(RoomSide * Random.Uniform(low, high)));

    public RoomType DrawType(IReadOnlyList<(RoomType Type, float Weight)> types, RoomType main) => Random.Next() < 0.6f ? main : Random.Weighted(types);

}
