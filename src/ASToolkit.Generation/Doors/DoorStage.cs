using ASToolkit.Core;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed partial class DoorStage
{
    public const float MinDoorGap = 146;
    private const int MaxNeckStub = 4;
    private const float WideDoorShare = 0.47f;
    private const float LockedPhaseDoorShare = 0.28f;
    private const int PillarDepth = 4;
    private static readonly ValueRange<int> ArchWidth = (1, 2);

    private readonly Level _level;
    private readonly Random _rng;
    private readonly Dictionary<RoomPair, GridEdge[]> _boundaries = [];
    private readonly List<Doorway> _doorways = [];
    private RoomPair? _triggerDoor;
    private bool _isBlackout;
    private bool _isLocked;

    public DoorStage(Level level, Random rng)
    {
        _level = level;
        _rng = rng;
    }

    public void ChooseDoors()
    {
        FindBoundaries();
        _isBlackout = _level.TryFindRoom(RoomRole.Trigger, out int trigger);
        _isLocked = !_isBlackout && _level.Phases.Count > 1 && _level.Phases[1].Gate == DoorStyle.Lock && _level.Joins.Any(join => join.Mark == JoinMark.Lock);
        _triggerDoor = _isBlackout ? FindTriggerDoor(trigger) : null;
        ListDoorways();
        foreach (var doorway in _doorways.Where(doorway => doorway.Style != DoorStyle.Jammed))
        {
            SizeDoorway(doorway);
        }

        foreach (var doorway in _doorways.Where(doorway => doorway.Width > 0))
        {
            AlignDoorway(doorway);
        }

        SpaceDoorways();
        AddJammedDoorways();
        ReserveBreaker();
        if (_level.Failure is not null)
        {
            return;
        }

        int scale = _level.Grid.UnitCells;
        foreach (var doorway in _doorways.Where(doorway => doorway.Width > 0))
        {
            _level.Doors.Add(new Door(doorway.A, doorway.B, doorway.Style, doorway.Origin.ScaleCoordinates(scale), doorway.Width * scale));
        }

        VerifyDoors();
    }

    private static GridEdge[] FindLongestRun(List<GridEdge> edges)
    {
        edges.Sort((x, y) => x.Axis != y.Axis ? x.Axis.CompareTo(y.Axis) : x.Line != y.Line ? x.Line.CompareTo(y.Line) : x.Along.CompareTo(y.Along));
        int bestStart = 0;
        int bestLength = 0;
        int first = 0;
        for (int i = 1; i <= edges.Count; i++)
        {
            if (i == edges.Count || edges[i].Axis != edges[i - 1].Axis || edges[i].Line != edges[i - 1].Line || edges[i].Along != edges[i - 1].Along + 1)
            {
                if (i - first > bestLength)
                {
                    bestStart = first;
                    bestLength = i - first;
                }

                first = i;
            }
        }

        return edges.GetRange(bestStart, bestLength).ToArray();
    }

    private bool IsSide(int room) => (_level[room].Role & (RoomRole.Secret | RoomRole.Closet)) != 0;

    private bool IsTrigger(int room) => _level[room].Role.HasFlag(RoomRole.Trigger);

    private RoomPair? FindTriggerDoor(int trigger)
    {
        foreach (var join in _level.Joins)
        {
            int other = join.A == trigger ? join.B : join.B == trigger ? join.A : -1;
            if (other >= 0 && join.Mark != JoinMark.Jammed && !IsSide(other) && _level[other].Phase == 0)
            {
                return RoomPair.CreateOrdered(trigger, other);
            }
        }

        return null;
    }

    private DoorStyle ChooseStyle(int a, int b, JoinMark mark)
    {
        int phaseA = _level[a].Phase;
        int phaseB = _level[b].Phase;
        switch (mark)
        {
            case JoinMark.SecretRoom or JoinMark.SecretCloset:
                return DoorStyle.SecretWall;
            case JoinMark.SpawnCloset:
                return DoorStyle.SpawnWall;
            case JoinMark.Jammed:
                return DoorStyle.Jammed;
        }

        if (RoomPair.CreateOrdered(a, b) == _triggerDoor)
        {
            return DoorStyle.Door;
        }

        if (mark is JoinMark.Lock or JoinMark.Shortcut || phaseA != phaseB)
        {
            return _level.Phases.Count > 1 ? _level.Phases[Math.Clamp(Math.Max(phaseA, phaseB), 1, _level.Phases.Count - 1)].Gate : DoorStyle.Lock;
        }

        return (_isBlackout && phaseA == 0) || (_isLocked && phaseA > 0 && _rng.NextSingle() < LockedPhaseDoorShare) ? DoorStyle.Door : DoorStyle.Arch;
    }

    private void ListDoorways()
    {
        var seen = new HashSet<RoomPair>();
        foreach (var join in _level.Joins)
        {
            var pair = RoomPair.CreateOrdered(join.A, join.B);
            if (_boundaries.ContainsKey(pair) && seen.Add(pair))
            {
                _doorways.Add(new Doorway { A = join.A, B = join.B, Style = ChooseStyle(join.A, join.B, join.Mark), Boundary = _boundaries[pair] });
            }
        }

        foreach (var contact in _level.FindContacts())
        {
            var pair = new RoomPair(contact.A, contact.B);
            if (!contact.IsClosed && !IsSide(contact.A) && !IsSide(contact.B) && !IsTrigger(contact.A) && !IsTrigger(contact.B) && _boundaries.ContainsKey(pair) && seen.Add(pair))
            {
                _doorways.Add(new Doorway { A = contact.A, B = contact.B, Style = ChooseStyle(contact.A, contact.B, JoinMark.Junction), Boundary = _boundaries[pair] });
            }
        }
    }

    private void FindBoundaries()
    {
        var edges = new Dictionary<RoomPair, List<GridEdge>>();
        foreach (var room in _level.Rooms)
        {
            foreach (var cell in room.Cells)
            {
                for (int side = 0; side < 4; side++)
                {
                    var edge = GridEdge.Of(cell, side);
                    int other = _level.GetOwner(edge.GetOther(cell));
                    if (other > room.Id)
                    {
                        var pair = new RoomPair(room.Id, other);
                        (edges.TryGetValue(pair, out var list) ? list : edges[pair] = []).Add(edge);
                    }
                }
            }
        }

        foreach (var (pair, list) in edges)
        {
            _boundaries[pair] = FindLongestRun(list);
        }
    }

    private void SizeDoorway(Doorway doorway)
    {
        var boundary = doorway.Boundary.Span;
        var inner = doorway.GetInner();
        if (doorway.Style is DoorStyle.Fence or DoorStyle.SecretWall or DoorStyle.SpawnWall)
        {
            doorway.Origin = boundary[boundary.Length / 2];
            doorway.Width = 1;
            return;
        }

        bool isBasement = _level.Grid.IsBasement;
        doorway.Width = doorway.Style == DoorStyle.Arch
            ? Math.Min(_rng.NextInclusive(ArchWidth), isBasement ? inner.Length : Math.Max(1, inner.Length - 1))
            : inner.Length >= 2 && _rng.NextSingle() < WideDoorShare ? 2 : 1;
        if (isBasement && boundary.Length <= MaxNeckStub && inner.Length >= 2 && _level[doorway.A].Type == RoomType.Depot)
        {
            doorway.Width = 2;
        }

        doorway.Origin = inner[isBasement ? (inner.Length - doorway.Width) / 2 : _rng.Next(0, inner.Length - doorway.Width + 1)];
    }
}
