using ASToolkit.Analysis.Rooms;
using ASToolkit.Core;

namespace ASToolkit.Generation.Buildings;

internal abstract partial class BuildingGrammar
{
    private const float CompactRoomUnits = 16;
    private const int CompactMinRooms = 7;
    private const int CompactFrontMin = 4;
    private const int CompactWingMin = 2;
    private const float LargeDepotUnits = 185;
    private const float PocketUnits = 40;

    private static readonly ValueRange<float> SpineShare = new(0.14f, 0.4f);
    private static readonly ValueRange<float> SpineAspect = new(2.7f, 3.4f);
    private static readonly ValueRange<float> WingShare = new(0.3f, 0.6f);
    private static readonly DoorSides[] DepotSides = [DoorSides.MaxX, DoorSides.MaxY, DoorSides.MinY];

    private static readonly (RoomType Item, float Weight)[] CompactRoomTypes =
        [(RoomType.Office, 0.35f), (RoomType.Depot, 0.3f), (RoomType.Bare, 0.2f), (RoomType.Storage, 0.1f), (RoomType.ComputerRoom, 0.05f)];

    private static readonly WarehouseTemplate CompactWarehouse = CreateCompactWarehouse();

    private static readonly WarehouseTemplate LargeWarehouse = CreateLargeWarehouse();

    private float FloorUnits => Request.FloorPixels / WallSetSettings.Concrete.UnitPixels;

    private static WarehouseTemplate CreateCompactWarehouse()
    {
        var room = new WarehouseArea(WarehouseShape.Small, new(4, 6), new(3, 4));
        var nook = new WarehouseArea(WarehouseShape.Small, new(3, 4), new(3, 4));
        var spine = new WarehouseNode(new(WarehouseShape.Hall, default, default) { Role = WarehouseRole.Fight, FightShare = new(0.25f, 0.31f) }) { Size = WarehouseSize.Spine, BayChance = 0.3f };
        HostPick<WarehouseNode> onSpine = new(HostKind.First, spine);
        var start = new WarehouseNode(nook with { HostSide = DoorSides.MinX, Type = RoomType.Bare, Role = WarehouseRole.Start }) { Host = onSpine, Reserve = 12 };
        var depot = new WarehouseNode(new(WarehouseShape.Depot, new(7, 11), new(6, 8)) { DoorLengths = [2, 3], Role = WarehouseRole.Fight, FightShare = new(0.11f, 0.48f) }) { Host = onSpine, Flanks = [Flank.First], Reserve = 63 };
        var key = new WarehouseNode(room with { Role = WarehouseRole.Generator | WarehouseRole.Fight, FightShare = new(0, 0.23f) })
        {
            Host = onSpine, Flanks = [Flank.Second], Pool = WarehousePool.Front, Count = new(2, 3), IsChain = true, DrawsType = true,
            Last = room with { Width = new(3, 5), Type = RoomType.MachineRoom }
        };

        var nooks = new WarehouseNode(nook) { Host = onSpine, Flanks = [Flank.First, Flank.Second], Pool = WarehousePool.Front, Count = new(1, 2) };
        var chains = new WarehouseNode(room with { Role = WarehouseRole.Fight, FightShare = new(0.13f, 0.33f) })
        {
            Host = onSpine, Flanks = [Flank.First, Flank.Second], Pool = WarehousePool.Front, Count = new(1, 3), IsChain = true, Repeats = true, DrawsType = true
        };

        var way = new WarehouseNode(room with { Role = WarehouseRole.End, FightShare = new(0.03f, 0.06f) })
        {
            Host = onSpine, Flanks = [Flank.Second], Phase = 1, Pool = WarehousePool.Wing, Count = new(2, 4), IsChain = true, DrawsType = true,
            First = room with { Type = RoomType.Bare }, Last = room with { Type = RoomType.Office }
        };

        var arena = new WarehouseNode(new(WarehouseShape.Hall, new(5, 6), new(14, 17)) { Role = WarehouseRole.Arena | WarehouseRole.End, FightShare = new(0.03f, 0.06f) })
        {
            Host = new(HostKind.Last, way), NeedsCannons = true, Reserve = 85
        };

        var sides = new WarehouseNode(room) { Host = new(HostKind.Cycle, way), Pool = WarehousePool.Wing, IsRest = true, DrawsType = true };
        return new([spine, start, depot, key, nooks, chains, way, arena, sides]);
    }

    private static WarehouseTemplate CreateLargeWarehouse()
    {
        var strip = new WarehouseNode(new(WarehouseShape.Strip, new(4, 5), new(14, 22)) { Ends = DoorSides.MaxX, Role = WarehouseRole.Start }) { Reserve = 105 };
        var start = new WarehouseNode(new(WarehouseShape.Depot, new(14, 20), new(8, 12)) { Role = WarehouseRole.Start }) { Chance = 0.5f, Else = strip, Reserve = 170 };
        var depots = new WarehouseNode(new(WarehouseShape.Depot, default, default) { DoorLengths = [2, 3, 4, 5] })
        {
            Size = WarehouseSize.DepotChain, Host = new(HostKind.First, start),
            Link = new(WarehouseShape.Strip, new(3, 3), new(9, 11)) { HostSide = DoorSides.MaxX, Ends = DoorSides.MinX | DoorSides.MaxX, IsCorridor = true }
        };

        var generator = new WarehouseNode(new(WarehouseShape.Small, new(3, 6), new(3, 6)) { Type = RoomType.MachineRoom, Role = WarehouseRole.Generator }) { Host = new(HostKind.Gate, depots) };
        var store = new WarehouseNode(new(WarehouseShape.Small, new(4, 8), new(3, 5)) { Type = RoomType.Storage }) { Host = new(HostKind.Drawn, depots), Chance = 0.6f };
        var dead = new WarehouseNode(new(WarehouseShape.Strip, new(3, 3), new(6, 9)) { HostSide = DoorSides.MaxX, Ends = DoorSides.MinX, Role = WarehouseRole.End })
        {
            Host = new(HostKind.Last, depots), Chance = 0.5f
        };

        return new([start, depots, generator, store, dead]);
    }

    private static Flank GetFlank(WarehouseNode node, int index) => node.Flanks.Count > 0 ? node.Flanks[index % node.Flanks.Count] : Flank.None;

    private List<WarehouseArea> DrawAreas(WarehouseTemplate template)
    {
        var walk = new WarehouseWalk(template, Request.MountedCannons > 0);
        foreach (var node in template.Nodes)
        {
            walk.Rooms.Open(node);
            if (node.NeedsCannons && !walk.HasCannons)
            {
                walk.Chosen[node] = null;
                continue;
            }

            var drawn = node.Chance >= 1 || Random.Next() < node.Chance ? node : node.Else;
            walk.Chosen[node] = drawn;
            if (drawn is null)
            {
                continue;
            }

            switch (drawn.Size)
            {
                case WarehouseSize.Spine:
                    AddSpine(walk, node, drawn);
                    break;
                case WarehouseSize.DepotChain:
                    AddDepotChain(walk, node, drawn);
                    break;
                default:
                    AddNodeRooms(walk, node, drawn);
                    break;
            }
        }

        return walk.Areas;
    }

    private void AddNodeRooms(WarehouseWalk walk, WarehouseNode node, WarehouseNode drawn)
    {
        if (!drawn.IsChain)
        {
            int count = drawn.Count is null && !drawn.IsRest ? 1 : TakeRooms(walk, drawn);
            for (int i = 0; i < count; i++)
            {
                AddRoom(walk, node, drawn, drawn.Area, ResolveHost(walk, node, drawn, i), GetFlank(drawn, i), drawn.Area.Role);
            }

            return;
        }

        for (int chain = 0; drawn.Repeats ? GetLeft(walk, drawn.Pool) > 0 : chain == 0; chain++)
        {
            int length = TakeRooms(walk, drawn);
            for (int i = 0; i < length; i++)
            {
                var area = i == 0 && drawn.First is not null ? drawn.First : i == length - 1 && drawn.Last is not null ? drawn.Last : drawn.Area;
                AddRoom(walk, node, drawn, area, i == 0 ? ResolveHost(walk, node, drawn, chain) : walk.Areas.Count - 1, i == 0 ? GetFlank(drawn, chain) : Flank.None,
                    i == length - 1 && (chain == 0 || !drawn.Repeats) ? drawn.Area.Role : WarehouseRole.None);
            }
        }
    }

    private void AddRoom(WarehouseWalk walk, WarehouseNode node, WarehouseNode drawn, WarehouseArea area, int? host, Flank flank, WarehouseRole role)
    {
        walk.Rooms.Add(node, walk.Areas.Count);
        walk.Areas.Add(area with
        {
            Host = host,
            Flank = flank,
            Role = role,
            FightShare = role == WarehouseRole.None ? default : drawn.Area.FightShare,
            Phase = drawn.Phase ?? (host is null ? 0 : walk.Areas[host.Value].Phase),
            Type = drawn.DrawsType && ReferenceEquals(area, drawn.Area) ? Random.Weighted(CompactRoomTypes) : area.Type
        });
    }

    private int? ResolveHost(WarehouseWalk walk, WarehouseNode node, WarehouseNode drawn, int index)
    {
        if (drawn.Host is null)
        {
            return null;
        }

        var pick = drawn.Host.Value;
        var hosts = pick.Node is null ? [] : walk.Rooms[pick.Node];
        return pick.Kind switch
        {
            HostKind.Gate => hosts[walk.Gate - 1],
            HostKind.Drawn => hosts[Random.Inclusive(0, hosts.Count - 2)],
            _ => walk.Rooms.Resolve(pick, node, index)
        };
    }

    private int TakeRooms(WarehouseWalk walk, WarehouseNode node)
    {
        int left = GetLeft(walk, node.Pool);
        int count = node.IsRest ? left : Math.Min(left, Random.Inclusive(node.Count!.Value));
        if (node.Pool != WarehousePool.None)
        {
            walk.Pools[node.Pool] -= count;
        }

        return count;
    }

    private int GetLeft(WarehouseWalk walk, WarehousePool pool)
    {
        if (pool == WarehousePool.None)
        {
            return int.MaxValue;
        }

        if (walk.Pools.Count == 0)
        {
            DrawPools(walk);
        }

        return walk.Pools[pool];
    }

    private void DrawPools(WarehouseWalk walk)
    {
        int rooms = Math.Max(CompactMinRooms, GrammarRandom.Round(walk.GetSpareUnits(FloorUnits) / CompactRoomUnits));
        int wing = Math.Clamp(GrammarRandom.Round(rooms * Random.Uniform(WingShare.Min, WingShare.Max)), CompactWingMin, rooms - CompactFrontMin);
        walk.Pools[WarehousePool.Wing] = wing;
        walk.Pools[WarehousePool.Front] = rooms - wing;
    }

    private void AddSpine(WarehouseWalk walk, WarehouseNode node, WarehouseNode drawn)
    {
        float spineUnits = FloorUnits * Random.Uniform(SpineShare.Min, SpineShare.Max);
        float aspect = Random.Uniform(SpineAspect.Min, SpineAspect.Max);
        int width = Math.Clamp(GrammarRandom.Round(MathF.Sqrt(spineUnits / aspect)), 5, 7);
        int length = Math.Clamp(GrammarRandom.Round(spineUnits / width), GrammarRandom.Round(SpineAspect.Min * width), GrammarRandom.Round(SpineAspect.Max * width));
        walk.TakenUnits += width * length;
        walk.Rooms.Add(node, walk.Areas.Count);
        walk.Areas.Add(drawn.Area with { Width = new(width, width), Length = new(length, length), HasBay = Random.Next() < drawn.BayChance });
    }

    private void AddDepotChain(WarehouseWalk walk, WarehouseNode node, WarehouseNode drawn)
    {
        float depotUnits = walk.GetSpareUnits(FloorUnits) - PocketUnits;
        int depots = Math.Clamp(GrammarRandom.Round(depotUnits / LargeDepotUnits), 3, 5);
        walk.Gate = Random.Inclusive(depots / 2, depots - 1);
        int previous = ResolveHost(walk, node, drawn, 0)!.Value;
        var side = walk.Areas[previous].Shape == WarehouseShape.Strip ? DoorSides.MaxX : DoorSides.None;
        for (int i = 0; i < depots; i++)
        {
            int phase = i >= walk.Gate ? 1 : 0;
            bool isArena = i == depots - 1;
            if (i > 0 && Random.Next() < 0.5f)
            {
                walk.Areas.Add(drawn.Link! with { Host = previous, Phase = phase });
                previous = walk.Areas.Count - 1;
                side = DoorSides.MaxX;
            }

            float units = (depotUnits - PocketUnits) / depots * Random.Uniform(0.75f, 1.25f) * (isArena ? 1.2f : 1);
            float aspect = Random.Uniform(1, 1.8f);
            int width = Math.Clamp(GrammarRandom.Round(MathF.Sqrt(units * aspect)), 8, 28);
            int depth = Math.Clamp(GrammarRandom.Round(units / width), 7, 18);
            walk.Rooms.Add(node, walk.Areas.Count);
            walk.Areas.Add(drawn.Area with
            {
                Width = new(width, width),
                Length = new(depth, depth),
                Host = previous,
                HostSide = side,
                In = side == DoorSides.MaxX ? DoorSides.MinX : DoorSides.None,
                Arms = i == walk.Gate - 1 ? 0 : Random.Inclusive(0, 1),
                Pillars = isArena ? Random.Inclusive(2, 3) : Random.Inclusive(0, 2),
                Phase = phase,
                Role = isArena ? WarehouseRole.Arena : WarehouseRole.None
            });
            previous = walk.Areas.Count - 1;
            side = Random.Choice(DepotSides);
        }
    }
}
