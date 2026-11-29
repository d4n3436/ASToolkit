using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Layout;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Core;
using ASToolkit.Generation.Style;
// ReSharper disable ArrangeObjectCreationWhenTypeNotEvident

namespace ASToolkit.Generation.Geometry;

public abstract partial class LevelBuilder
{
    internal const int BasementRoofZ = 90;
    private const int RaisedDoubleDoorZ = -70;
    private const int SunkenWallZ = -7;
    private const int RaisedSmallDoorZ = -63;
    private const float StuckDoorChance = 0.44f;
    private const float FramedShare = 0.68f;
    private const int ConcreteRoofZ = 95;
    private const int BasementFloorReach = 2;
    private const int ConcreteFloorReach = 2;
    private const float RoofMargin = 300;
    private const int ConcreteEdgingSteps = 2;
    private const float BigHoleShare = 0.67f;
    private const float ClosetShadowShare = 0.8f;
    private const float ClosetShadowDepth = 0.75f;
    private const float HoleRubbleShare = 0.25f;
    private const float RubbleZ = 25;
    private const float RubbleSpread = 8;
    private static readonly WallFinish BasementFinish = new(KnownObject.BasementWallSlash, KnownObject.BasementWallBack, KnownObject.BasementBeam, KnownObject.SmallDoorWall,
        KnownObject.DoubleDoorWall, default, 0, KnownObject.BreakableWall);
    private static readonly ValueRange<int> StuckDoorZ = (13, 35);
    private static readonly Dictionary<KnownObject, float> BrokenKeypadShares = new() { [KnownObject.SmallDoorFrame] = 0.97f, [KnownObject.DoubleDoorFrame] = 0.85f };


    private static readonly Dictionary<KnownObject, DoorFixture> DoorFixtures = new()
    {
        [KnownObject.SmallDoorWall] = new(KnownObject.ElectricPanel, 0.12f, new() { [0] = new(new PointF(-24, 27), 0, 128), [128] = new(new PointF(-40, -19), 0, 0) }),
        [KnownObject.DoubleDoorWall] = new(KnownObject.WallObjects, 0.1f, new() { [0] = new(new PointF(35, -11), 45, 128), [128] = new(new PointF(21, 28), 55, 102) })
    };
    private static readonly ValueRange<int> ClosetShadows = (7, 27);
    private static readonly ValueRange<int> HoleRubble = (25, 40);

    private static readonly Angle[] BasementWallDirs = [0, 0, 0, 0, 0, 0, 128, 128, 128, 64, 64, 32];
    private static readonly Angle[] ConcreteWallDirs = [0, 0, 0, 0, 0, 85, 85, 170];
    private static readonly Angle[] BeamDirs = [128, 128, 0];
    private static readonly Angle[] CornerDirs = [0, 0, 85];
    private static readonly SizeF BasementRoofShift = new(0, 17);
    private static readonly SizeF[] ConcreteCellFill = [new(-5, 0), new(5, 0), new(0, -4), new(0, 4)];
    private static readonly Cell[] Around = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(-1, -1), new(1, -1), new(-1, 1)];

    /// <summary>
    /// Places the lattice with every cell at positive map coordinates and basement floors on the ground tile phase.
    /// </summary>
    /// <param name="layout">The fine layout.</param>
    /// <param name="wallSet">The wall set.</param>
    public static void PlaceLattice(FineLayout layout, WallSet wallSet)
    {
        (float sx, float sy) = wallSet == WallSet.Basement ? Lattice.BasementStep : Lattice.ConcreteStep;
        var probe = new Lattice(sx, sy);
        
        var points = layout.Cells.Keys
            .Select(c => probe.ToWorld(c.U, c.V))
            .ToArray();
        
        float ox = -points.Min(p => p.X) + 500;
        float oy = -points.Min(p => p.Y) + 500;
        if (wallSet == WallSet.Basement)
        {
            ox = sx * MathF.Ceiling(ox / sx);
            oy = sy * MathF.Ceiling(oy / sy);
            if (((long)MathF.Floor((ox + sx) / sx) + (long)MathF.Floor(oy / sy)) % 2 == 0)
            {
                oy += sy;
            }
        }

        layout.Lattice = new Lattice(sx, sy, ox, oy);
    }

    /// <summary>
    /// Turns two to five hall walls that face the camera from the hall into closed fake doors.
    /// </summary>
    /// <param name="rng">The random source.</param>
    /// <param name="layout">The fine layout.</param>
    /// <param name="plan">The layout plan.</param>
    public static void AddFakeDoors(Random rng, FineLayout layout, LayoutPlan plan)
    {
        var halls = plan.Stations.Where(s => s.IsHall).Select(s => s.Id).ToHashSet();
        bool concrete = plan.Settings.WallSet == WallSet.Concrete;
        
        var candidates = layout.Edges
            .Where(p => p.Value == EdgeKind.Wall)
            .Select(p => p.Key)
            .Where(k =>
            {
                var (a, b) = k.Cells;
                bool ia = layout.Cells.TryGetValue(a, out int ra);
                bool ib = layout.Cells.TryGetValue(b, out int rb);
                bool nearIsFloor = k.Axis == 'v' ? ib : ia;
                return ia != ib && nearIsFloor && halls.Contains(ia ? ra : rb) && (!concrete || (k.Axis == 'v' ? IsEven(k.A) : IsEven(k.B)));
            })
            .OrderBy(k => k.Axis)
            .ThenBy(k => k.A)
            .ThenBy(k => k.B)
            .ToArray();
        
        rng.Shuffle(candidates);
        var candidateSet = candidates.ToHashSet();
        int count = rng.Next(2, 6);
        var doors = layout.Edges
            .Where(p => p.Value is EdgeKind.Door or EdgeKind.DoubleDoor or EdgeKind.DoubleDoorEnd or EdgeKind.Doorway)
            .Select(p => GetEdgeCenter(layout.Lattice, p.Key))
            .ToList();

        foreach (var candidate in candidates.Where(k => !HasMeetingWall(layout.Edges, k)))
        {
            if (count == 0)
            {
                break;
            }

            var center = GetEdgeCenter(layout.Lattice, candidate);
            if (doors.Any(door => MathF.Sqrt((door.X - center.X) * (door.X - center.X) + (door.Y - center.Y) * (door.Y - center.Y)) < PlanWriter.MinDoorGap))
            {
                continue;
            }

            count--;
            doors.Add(center);
            var previous = GetPreviousEdge(candidate);
            if (!concrete && candidateSet.Contains(previous) && !HasMeetingWall(layout.Edges, previous) && !layout.FakeDoors.ContainsKey(previous) && rng.NextSingle() < 0.5f)
            {
                layout.FakeDoors[candidate] = true;
            }
            else if (!layout.FakeDoors.ContainsKey(previous))
            {
                layout.FakeDoors[candidate] = false;
            }
        }
    }

    /// <summary>
    /// Builds the basement floors, walls, monster holes, doors with their keypads and posts of the visible edges, then the walls that close the closets off from the void.
    /// </summary>
    /// <remarks>
    /// The walls of the closets are sunk under the roof and don't have posts. No door hangs a panel in front of a hole site.
    /// </remarks>
    /// <param name="rng">The random source for the visible edges.</param>
    /// <param name="map">The map builder.</param>
    /// <param name="layout">The fine layout.</param>
    /// <param name="edges">The visible edges.</param>
    /// <param name="closetRng">The random source for the closets.</param>
    /// <param name="closetEdges">The edges of the closets.</param>
    /// <param name="closets">The cells of the closets.</param>
    /// <param name="holes">The edges of the monster holes.</param>
    /// <param name="holeSites">The points in front of the monster holes.</param>
    /// <param name="locked">Whether the doors are locked.</param>
    /// <param name="clearance">The table of wall clearances.</param>
    /// <returns>The sprite index of each spawn wall.</returns>
    public static Dictionary<EdgeKey, int> BuildBasement(Random rng, MapBuilder map, FineLayout layout, IReadOnlyDictionary<EdgeKey, EdgeKind> edges,
        Random closetRng, IReadOnlyDictionary<EdgeKey, EdgeKind> closetEdges, IReadOnlySet<Cell> closets, IReadOnlySet<EdgeKey> holes, IReadOnlyList<PointF> holeSites, bool locked, WallClearanceTable clearance)
    {
        var floor = GetCellsWithin(layout.Cells.Keys, BasementFloorReach).Keys.OrderBy(c => c.U).ThenBy(c => c.V);
        AddTiles(rng, map, KnownObject.BasementFloor, 0, floor.Select(layout.Lattice.GetCenter));

        bool canHang(PointF point, KnownObject id) => layout.Cells.ContainsKey(layout.Lattice.GetCell(point.X, point.Y)) && clearance.KeepsDrop(id, layout.Lattice, layout.Edges, point.X, point.Y)
            && !holeSites.Any(site => LevelOccupancy.IsInFrontOfSite(site, point));
        var spawnWalls = new Dictionary<EdgeKey, int>();
        var skip = layout.FakeDoors
            .Where(p => p.Value)
            .Select(p => GetPreviousEdge(p.Key))
            .ToHashSet();

        foreach ((var piece, bool isDouble) in GetArchPieces(edges))
        {
            ((float x, float y), bool slash) = GetBasementPosition(layout.Lattice, piece);
            map.Add(isDouble ? KnownObject.DoubleDoorWall : KnownObject.SmallDoorWall, x, y, 0, slash ? Angle.North : Angle.South);
            AddDoor(rng, map, canHang, DoorSet.Lab, isDouble ? KnownObject.DoubleDoorFrame : KnownObject.SmallDoorFrame, x, y, isDouble ? RaisedDoubleDoorZ : RaisedSmallDoorZ, slash, locked);
        }

        LayWalls(rng, map, layout.Lattice, edges, BasementFinish, layout.FakeDoors, skip, canHang, locked, holes, closets, spawnWalls, 0);

        foreach (var edge in closetEdges.Where(p => p.Value == EdgeKind.Wall).Select(p => p.Key))
        {
            ((float x, float y), bool slash) = GetBasementPosition(layout.Lattice, edge);
            map.Add(slash ? KnownObject.BasementWallSlash : KnownObject.BasementWallBack, x, y, SunkenWallZ, BasementWallDirs[closetRng.Next(BasementWallDirs.Length)]);
        }

        return spawnWalls;
    }

    /// <summary>
    /// Builds the concrete walls, doorway frames, posts and floor tiles of the visible edges.
    /// </summary>
    /// <param name="rng">The random source.</param>
    /// <param name="map">The map builder.</param>
    /// <param name="layout">The fine layout.</param>
    /// <param name="edges">The visible edges.</param>
    public static void BuildConcrete(Random rng, MapBuilder map, FineLayout layout, IReadOnlyDictionary<EdgeKey, EdgeKind> edges)
    {
        var l = layout.Lattice;
        var arches = edges.Where(p => p.Value == EdgeKind.Doorway).Select(p => p.Key).ToHashSet();
        foreach (var edge in edges.Keys)
        {
            float x, y;
            KnownObject id;
            Angle dir;
            if (edge.Axis == 'v' && IsEven(edge.A))
            {
                // Span this edge and the next with a wall piece, leaving arches open and framing the ones a single piece wide
                (x, y) = l.ToWorld(edge.A + 1, edge.B);
                if (CrossesArch(arches, 'v', edge.A, edge.B))
                {
                    AddFrame(rng, map, arches, 'v', edge.A, edge.B, x, y, 128);
                    continue;
                }

                id = KnownObject.MilitaryBaseWallSlash;
                dir = 128;
            }
            else if (edge.Axis == 'u' && IsEven(edge.B))
            {
                (x, y) = l.ToWorld(edge.A, edge.B + 1);
                if (CrossesArch(arches, 'u', edge.A, edge.B))
                {
                    AddFrame(rng, map, arches, 'u', edge.A, edge.B, x, y, 0);
                    continue;
                }

                id = KnownObject.MilitaryBaseWallBack;
                dir = 0;
            }
            else
            {
                continue;
            }

            if (layout.FakeDoors.ContainsKey(edge))
            {
                map.Add(KnownObject.MilitaryBaseDoorWall, x, y, 0, dir);
            }
            else
            {
                map.Add(id, x, y, 0, ConcreteWallDirs[rng.Next(ConcreteWallDirs.Length)]);
            }
        }

        foreach ((int a, int b) in FindPosts(edges))
        {
            if (IsEven(a) && IsEven(b))
            {
                (float x, float y) = l.ToWorld(a, b - 1);
                map.Add(KnownObject.MilitaryBaseCorner, x, y, 0, CornerDirs[rng.Next(CornerDirs.Length)]);
            }
        }

        // 503 tiles use their own 80 by 56 lattice and reach under the walls
        var centers = layout.Cells.Keys.Select(l.GetCenter).ToArray();
        var near = GetCellsWithin(layout.Cells.Keys, ConcreteFloorReach);
        int i0 = (int)MathF.Floor((centers.Min(p => p.X) - 160) / 80);
        int i1 = (int)MathF.Floor((centers.Max(p => p.X) + 160) / 80);
        int j0 = (int)MathF.Floor((centers.Min(p => p.Y) - 112) / 56);
        int j1 = (int)MathF.Floor((centers.Max(p => p.Y) + 112) / 56);
        for (int i = i0; i <= i1; i++)
        {
            for (int j = j0; j <= j1; j++)
            {
                if (((i + j) & 1) != 0)
                {
                    continue;
                }

                float x = 80 * i;
                float y = 56 * j;
                if (near.ContainsKey(l.GetCell(x, y)))
                {
                    map.Add(KnownObject.MilitaryBaseFloor, x, y, 0, rng.NextAngle());
                }
            }
        }
    }

    /// <summary>
    /// Places the 653 emitter pair and the 164 fence above it in each edge of a fence link.
    /// </summary>
    /// <param name="map">The map builder.</param>
    /// <param name="lattice">The lattice of the cells.</param>
    /// <param name="unitEdges">The edges of the fence links.</param>
    /// <param name="unitCells">The number of cells in one unit.</param>
    public static void BuildFence(MapBuilder map, Lattice lattice, IEnumerable<EdgeKey> unitEdges, int unitCells)
    {
        foreach (var unitEdge in unitEdges)
        {
            ((float x, float y), var dir) = unitEdge.Axis == 'v' ? (lattice.ToWorld(unitCells * unitEdge.A + 1, unitCells * unitEdge.B), Angle.South) : (lattice.ToWorld(unitCells * unitEdge.A, unitCells * unitEdge.B + 1), Angle.North);
            map.Add(KnownObject.FenceEmitter, x, y, 0, dir);
            map.Add(KnownObject.Fence, x, y - 14, 0, dir);
        }
    }

    /// <summary>
    /// Returns the map position of a basement wall piece on an edge and whether it runs along '/'.
    /// </summary>
    /// <param name="l">The lattice of the cells.</param>
    /// <param name="k">The edge.</param>
    /// <returns>The map position and whether the piece runs along '/'.</returns>
    public static (PointF Position, bool Slash) GetBasementPosition(Lattice l, EdgeKey k) =>
        k.Axis == 'v' ? (l.ToWorld(k.A + 0.25f, k.B + 0.25f), true) : (l.ToWorld(k.A - 0.25f, k.B + 0.75f), false);

    /// <summary>
    /// Returns the cells of the closed alcove behind a monster hole, which is three cells along its wall and two deep, grown by a margin on its sides and back.
    /// </summary>
    /// <param name="hole">The edge of the monster hole.</param>
    /// <param name="margin">The number of cells to grow the alcove by on its sides and back.</param>
    /// <returns>The cells of the alcove.</returns>
    public static Cell[] GetHoleAlcove(EdgeKey hole, int margin = 0)
    {
        var outside = hole.Axis == 'v' ? hole.Cells.First : hole.Cells.Second;
        var (along, away) = hole.Axis == 'v' ? (new Cell(1, 0), new Cell(0, -1)) : (new Cell(0, 1), new Cell(1, 0));
        return Enumerable.Range(-1 - margin, 3 + 2 * margin)
            .SelectMany(offset => Enumerable.Range(0, 2 + margin).Select(depth => outside + along * offset + away * depth))
            .ToArray();
    }

    /// <summary>
    /// Returns the edges that wall a monster hole's alcove off from the void, without the room's own wall.
    /// </summary>
    /// <param name="hole">The edge of the monster hole.</param>
    /// <returns>The edges of the alcove walls.</returns>
    public static IEnumerable<EdgeKey> GetHoleAlcoveWalls(EdgeKey hole)
    {
        var alcove = GetHoleAlcove(hole).ToHashSet();
        var front = new[] { GetPreviousEdge(hole), hole, hole.Axis == 'v' ? new EdgeKey('v', hole.A + 1, hole.B) : new EdgeKey('u', hole.A, hole.B + 1) };
        foreach (var cell in alcove)
        {
            foreach (var (neighbor, edge) in EdgeKey.GetNeighbors(cell))
            {
                if (!alcove.Contains(neighbor) && !front.Contains(edge))
                {
                    yield return edge;
                }
            }
        }
    }

    /// <summary>
    /// Returns the edge before an edge along its own direction.
    /// </summary>
    /// <param name="k">The edge.</param>
    /// <returns>The previous edge.</returns>
    public static EdgeKey GetPreviousEdge(EdgeKey k) => k.Axis == 'v' ? new EdgeKey('v', k.A - 1, k.B) : new EdgeKey('u', k.A, k.B - 1);

    /// <summary>
    /// Adds roof tiles over the cells that are not shown, out to a margin around the layout.
    /// </summary>
    /// <param name="rng">The random source.</param>
    /// <param name="wallSet">The wall set.</param>
    /// <param name="layout">The fine layout.</param>
    /// <param name="shown">The cells that are shown.</param>
    /// <param name="map">The map builder.</param>
    public static void BuildRoof(Random rng, WallSet wallSet, FineLayout layout, IReadOnlySet<Cell> shown, MapBuilder map)
    {
        int z = wallSet == WallSet.Basement ? BasementRoofZ : ConcreteRoofZ;
        var lattice = layout.Lattice;
        var centers = layout.Cells.Keys.Select(lattice.GetCenter).ToArray();
        var area = RectangleF.FromLTRB(centers.Min(center => center.X) - RoofMargin, centers.Min(center => center.Y) - RoofMargin,
            centers.Max(center => center.X) + RoofMargin, centers.Max(center => center.Y) + RoofMargin + z);
        
        var corners = new[] { lattice.GetCell(area.Left, area.Top), lattice.GetCell(area.Right, area.Top), lattice.GetCell(area.Left, area.Bottom), lattice.GetCell(area.Right, area.Bottom) };
        var hidden = Enumerable.Range(corners.Min(corner => corner.U), corners.Max(corner => corner.U) - corners.Min(corner => corner.U) + 1)
            .SelectMany(u => Enumerable.Range(corners.Min(corner => corner.V), corners.Max(corner => corner.V) - corners.Min(corner => corner.V) + 1).Select(v => new Cell(u, v)))
            .Where(cell => !shown.Contains(cell) && area.Contains(lattice.GetCenter(cell)))
            .ToArray();
        
        if (wallSet == WallSet.Basement)
        {
            AddTiles(rng, map, KnownObject.Earth, z, hidden.Select(cell => lattice.GetCenter(cell) + BasementRoofShift));
            return;
        }

        var steps = GetCellsWithin(shown, ConcreteEdgingSteps);
        var edging = hidden.Where(steps.ContainsKey).SelectMany(cell => ConcreteCellFill.Select(offset => lattice.GetCenter(cell) + offset));
        int left = (int)MathF.Floor(area.Left / Lattice.BasementStep.X);
        int right = (int)MathF.Ceiling(area.Right / Lattice.BasementStep.X);
        int top = (int)MathF.Floor(area.Top / Lattice.BasementStep.Y);
        int bottom = (int)MathF.Ceiling(area.Bottom / Lattice.BasementStep.Y);
        var far = Enumerable.Range(left, right - left + 1)
            .SelectMany(column => Enumerable.Range(top, bottom - top + 1).Where(row => ((column + row) & 1) == 1).Select(row => new PointF(Lattice.BasementStep.X * column, Lattice.BasementStep.Y * row)))
            .Where(spot => !steps.TryGetValue(lattice.GetCell(spot), out int step) || step == ConcreteEdgingSteps);
        
        AddTiles(rng, map, KnownObject.Earth, z, edging.Concat(far));
    }

    private protected static void LayPosts(Random rng, MapBuilder map, Lattice lattice, WallFinish finish, IEnumerable<Point> posts, float z)
    {
        foreach ((int a, int b) in posts)
        {
            (float x, float y) = lattice.ToWorld(a + 0.25f, b + 0.25f);
            map.Add(finish.Beam, x, y, z, BeamDirs[rng.Next(BeamDirs.Length)]);
        }
    }

    private protected static void LayWalls(Random rng, MapBuilder map, Lattice lattice, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, WallFinish finish,
        IReadOnlyDictionary<EdgeKey, bool> fakeDoors, IReadOnlySet<EdgeKey> skip, Func<PointF, KnownObject, bool> canHang, bool locked, IReadOnlySet<EdgeKey> holes,
        IReadOnlySet<Cell> closets, Dictionary<EdgeKey, int> spawnWalls, float z)
    {
        foreach (var (edge, kind) in edges)
        {
            ((float x, float y), bool slash) = GetBasementPosition(lattice, edge);
            if (kind is EdgeKind.DoubleDoorEnd or EdgeKind.Doorway || skip.Contains(edge))
            {
                continue;
            }

            switch (kind)
            {
                case EdgeKind.DoubleDoor:
                    map.Add(finish.DoubleDoorWall, x, y, z, slash ? Angle.North : Angle.South);
                    AddDoor(rng, map, canHang, finish.Doors ?? DoorSet.Lab, KnownObject.DoubleDoor, x, y, z, slash, locked);
                    break;
                case EdgeKind.Door:
                    map.Add(finish.SmallDoorWall, x, y, z, slash ? Angle.North : Angle.South);
                    AddDoor(rng, map, canHang, finish.Doors ?? DoorSet.Lab, KnownObject.SmallDoor, x, y, z, slash, locked);
                    break;
                case EdgeKind.SecretWall:
                    map.Add(finish.Breakable, x, y, z, slash ? Angle.North : Angle.South);
                    ShadeCloset(rng, map, lattice, edge, closets);
                    break;
                case EdgeKind.SpawnWall:
                    spawnWalls[edge] = slash ? map.Add(KnownObject.SpawnWallSlash, x, y, z) : map.Add(KnownObject.SpawnWallBack, x, y, z, 64);
                    ShadeCloset(rng, map, lattice, edge, closets);
                    break;
                case EdgeKind.ShutDoor:
                    map.Add(finish.SmallDoorWall, x, y, z, slash ? Angle.North : Angle.South);
                    AddDoor(rng, map, canHang, finish.Doors ?? DoorSet.Lab, KnownObject.SmallDoorFrame, x, y, z, slash, locked);
                    break;
                default:
                    if (fakeDoors.ContainsKey(edge) && finish.DoorLeaf is not null)
                    {
                        map.Add(finish.SmallDoorWall, x, y, z, slash ? Angle.North : Angle.East);
                        (float leafX, float leafY) = slash ? lattice.ToWorld(edge.A + 0.25f, edge.B + 0.32f) : lattice.ToWorld(edge.A - 0.32f, edge.B + 0.72f);
                        map.Add(finish.DoorLeaf.Value, leafX, leafY, z, slash ? Angle.East : Angle.North);
                    }
                    else if (fakeDoors.TryGetValue(edge, out bool isDouble))
                    {
                        map.Add(isDouble ? finish.DoubleDoorWall : finish.SmallDoorWall, x, y, z, slash ? Angle.North : Angle.South);
                        float lift = rng.NextSingle() < StuckDoorChance ? -rng.NextInclusive(StuckDoorZ) : 0;
                        AddDoor(rng, map, canHang, finish.Doors ?? DoorSet.Lab, isDouble ? KnownObject.DoubleDoorFrame : KnownObject.SmallDoorFrame, x, y, z + lift, slash, locked);
                    }
                    else if (holes.Contains(edge))
                    {
                        map.Add(rng.NextSingle() < BigHoleShare ? KnownObject.BigMonsterHole : KnownObject.SmallMonsterHole, x, y, z, slash ? Angle.North : Angle.South);
                        for (int piece = rng.NextSingle() < HoleRubbleShare ? rng.NextInclusive(HoleRubble) : 0; piece > 0; piece--)
                        {
                            map.Add(KnownObject.RockDebris, x + (rng.NextSingle() * 2 - 1) * RubbleSpread, y + (rng.NextSingle() * 2 - 1) * RubbleSpread, RubbleZ, rng.NextAngle(),
                                unique: false);
                        }
                    }
                    else
                    {
                        map.Add(slash ? finish.SlashWall : finish.BackWall, x, y, z, BasementWallDirs[rng.Next(BasementWallDirs.Length)]);
                    }

                    break;
            }
        }

        LayPosts(rng, map, lattice, finish, FindPosts(edges), z);
    }

    private protected static void AddTiles(Random rng, MapBuilder map, KnownObject id, float z, IEnumerable<PointF> spots)
    {
        foreach (var spot in spots)
        {
            map.Add(id, spot.X, spot.Y, z, rng.NextAngle(), unique: false);
        }
    }

    private static void AddDoor(Random rng, MapBuilder map, Func<PointF, KnownObject, bool> canHang, DoorSet doors, KnownObject door, float x, float y, float z, bool slash, bool locked)
    {
        Angle dir = slash ? Angle.North : door == KnownObject.DoubleDoor ? Angle.East : door is KnownObject.SmallDoorFrame or KnownObject.DoubleDoorFrame ? doors.BackFrame : Angle.South;
        map.Add(door, x, y, z, dir);
        var keypad = doors.Keypads[door][dir];
        bool working = door is KnownObject.SmallDoor or KnownObject.DoubleDoor;
        if (working || rng.NextSingle() < BrokenKeypadShares[door])
        {
            map.Add(working ? locked ? KnownObject.KeypadOff : KnownObject.KeypadOn : KnownObject.BrokenKeypad, x + keypad.Offset.X, y + keypad.Offset.Y, keypad.Z, keypad.Direction);
        }

        var fixture = DoorFixtures[door is KnownObject.DoubleDoor or KnownObject.DoubleDoorFrame ? KnownObject.DoubleDoorWall : KnownObject.SmallDoorWall];
        var spot = fixture.Spots[slash ? 0 : 128];
        var fixturePoint = new PointF(x + spot.Offset.X, y + spot.Offset.Y);
        if (rng.NextSingle() < fixture.Share && canHang(fixturePoint, fixture.Id))
        {
            map.Add(fixture.Id, x + spot.Offset.X, y + spot.Offset.Y, spot.Z, spot.Direction);
        }
    }

    // Frame most arches one wall piece wide with walls on both sides
    private static void AddFrame(Random rng, MapBuilder map, HashSet<EdgeKey> arches, char axis, int a, int b, float x, float y, Angle dir)
    {
        if (arches.Contains(Along(0)) && arches.Contains(Along(1)) && !arches.Contains(Along(-1)) && !arches.Contains(Along(2)) && rng.NextSingle() < FramedShare)
        {
            map.Add(KnownObject.FenceEmitter, x, y, 0, dir);
        }

        return;

        EdgeKey Along(int offset) => axis == 'v' ? new EdgeKey('v', a + offset, b) : new EdgeKey('u', a, b + offset);
    }

    // Returns whether a wall piece on the given edge crosses an open arch
    private static bool CrossesArch(HashSet<EdgeKey> arches, char axis, int a, int b)
    {
        for (int offset = 0; offset <= 1; offset++)
        {
            var key = axis == 'v' ? new EdgeKey('v', a + offset, b) : new EdgeKey('u', a, b + offset);
            if (arches.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    // An open doorway is a pair of edges under one sunken double frame, or a single edge under a single one
    private static IEnumerable<(EdgeKey Piece, bool IsDouble)> GetArchPieces(IReadOnlyDictionary<EdgeKey, EdgeKind> edges)
    {
        var lines = new Dictionary<(char Axis, int Line), List<EdgeKey>>();
        foreach (var (key, kind) in edges)
        {
            if (kind != EdgeKind.Doorway)
            {
                continue;
            }

            var line = key.Axis == 'v' ? ('v', key.B) : ('u', key.A);
            if (lines.TryGetValue(line, out var run))
            {
                run.Add(key);
            }
            else
            {
                lines[line] = [key];
            }
        }

        foreach (var line in lines.Values)
        {
            var sorted = line.OrderBy(GetLinePosition).ToArray();
            int runStart = 0;
            for (int i = 1; i <= sorted.Length; i++)
            {
                if (i < sorted.Length && GetLinePosition(sorted[i]) == GetLinePosition(sorted[i - 1]) + 1)
                {
                    continue;
                }

                for (int pieceIndex = runStart; pieceIndex < i; pieceIndex += 2)
                {
                    yield return pieceIndex + 1 < i ? (sorted[pieceIndex + 1], true) : (sorted[pieceIndex], false);
                }

                runStart = i;
            }
        }
    }

    private static int GetLinePosition(EdgeKey edge) => edge.Axis == 'v' ? edge.A : edge.B;

    private static PointF GetEdgeCenter(Lattice lattice, EdgeKey edge) =>
        edge.Axis == 'v' ? lattice.ToWorld(edge.A + 0.5f, edge.B) : lattice.ToWorld(edge.A, edge.B + 0.5f);

    private static void ShadeCloset(Random rng, MapBuilder map, Lattice lattice, EdgeKey edge, IReadOnlySet<Cell> closets)
    {
        float side = closets.Contains(edge.Cells.First) ? -1 : 1;
        for (int shadow = rng.NextSingle() < ClosetShadowShare ? rng.NextInclusive(ClosetShadows) : 0; shadow > 0; shadow--)
        {
            float depth = side * (0.05f + rng.NextSingle() * ClosetShadowDepth), along = rng.NextSingle();
            (float x, float y) = edge.Axis == 'v' ? lattice.ToWorld(edge.A + along, edge.B + depth) : lattice.ToWorld(edge.A + depth, edge.B + along);
            map.Add(KnownObject.EmbeddedShadow, x, y, unique: false);
        }
    }

    private static bool IsEven(int value) => (value & 1) == 0;

    private static bool HasMeetingWall(IReadOnlyDictionary<EdgeKey, EdgeKind> edges, EdgeKey k)
    {
        foreach ((int a, int b) in k.Axis == 'u' ? new[] { (k.A, k.B), (k.A, k.B + 1) } : new[] { (k.A, k.B), (k.A + 1, k.B) })
        {
            bool isMeeting = k.Axis == 'u'
                ? edges.ContainsKey(new EdgeKey('v', a - 1, b)) || edges.ContainsKey(new EdgeKey('v', a, b))
                : edges.ContainsKey(new EdgeKey('u', a, b - 1)) || edges.ContainsKey(new EdgeKey('u', a, b));
            if (isMeeting)
            {
                return true;
            }
        }

        return false;
    }

    // Posts go where walls meet but don't run straight through
    private static Point[] FindPosts(IReadOnlyDictionary<EdgeKey, EdgeKind> edges)
    {
        var vertices = new List<Point>();
        var seen = new HashSet<Point>();
        foreach (var edge in edges.Keys)
        {
            foreach (var vertex in edge.Axis == 'v' ? new[] { new Point(edge.A, edge.B), new Point(edge.A + 1, edge.B) } : [new Point(edge.A, edge.B), new Point(edge.A, edge.B + 1)])
            {
                if (seen.Add(vertex))
                {
                    vertices.Add(vertex);
                }
            }
        }

        var posts = new List<Point>();
        foreach ((int a, int b) in vertices)
        {
            bool w1 = edges.ContainsKey(new EdgeKey('v', a - 1, b));
            bool w2 = edges.ContainsKey(new EdgeKey('v', a, b));
            bool s1 = edges.ContainsKey(new EdgeKey('u', a, b - 1));
            bool s2 = edges.ContainsKey(new EdgeKey('u', a, b));
            bool straight = (w1 && w2 && !s1 && !s2) || (s1 && s2 && !w1 && !w2);
            if ((w1 || w2 || s1 || s2) && !straight)
            {
                posts.Add(new Point(a, b));
            }
        }

        return posts.ToArray();
    }

    private static Dictionary<Cell, int> GetCellsWithin(IEnumerable<Cell> cells, int reach)
    {
        var steps = cells.ToDictionary(cell => cell, _ => 0);
        var frontier = steps.Keys.ToArray();
        for (int step = 1; step <= reach; step++)
        {
            var next = new List<Cell>();
            foreach (var cell in frontier)
            {
                foreach ((int du, int dv) in Around)
                {
                    var neighbor = new Cell(cell.U + du, cell.V + dv);
                    if (steps.TryAdd(neighbor, step))
                    {
                        next.Add(neighbor);
                    }
                }
            }

            frontier = next.ToArray();
        }

        return steps;
    }
}
