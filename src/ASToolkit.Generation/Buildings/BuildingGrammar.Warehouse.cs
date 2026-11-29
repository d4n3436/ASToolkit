using System.Drawing;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Buildings;

internal abstract partial class BuildingGrammar
{
    private const int WarehouseDraws = 8;

    protected void BuildWarehouse()
    {
        for (int draw = 0; draw < WarehouseDraws; draw++)
        {
            Count(BuildingTally.WarehouseDraws);
            var areas = DrawAreas(Request.WarehouseKind == WarehouseKind.Compact ? CompactWarehouse : LargeWarehouse);
            var shapes = DrawShapes(areas);
            if (shapes.Count == 0)
            {
                continue;
            }

            var placed = ComposeAreas(areas, shapes);
            if (placed.Count > 0)
            {
                WriteAreas(areas, shapes, placed);
                return;
            }
        }

        Count(BuildingTally.WarehouseUnsolved);
        throw new InvalidOperationException("Cannot lay the warehouse.");
    }

    private List<DrawnArea> DrawShapes(IReadOnlyList<WarehouseArea> areas)
    {
        var shapes = new List<DrawnArea>();
        // Draw the flank sides once per level and share the draw among every area on a flank
        (var first, var second) = Random.Next() < 0.5f ? (DoorSides.MinY, DoorSides.MaxY) : (DoorSides.MaxY, DoorSides.MinY);
        foreach (var area in areas)
        {
            DrawnArea? shape = null;
            for (int attempt = 0; attempt < 30 && shape is null; attempt++)
            {
                shape = DrawShape(area);
                if (!shape.Outline.IsConnected())
                {
                    shape = null;
                }
            }

            if (shape is null)
            {
                return [];
            }

            shape.HostSide = area.Flank switch { Flank.First => first, Flank.Second => second, _ => area.HostSide };
            shapes.Add(shape);
        }

        return shapes;
    }

    private DrawnArea DrawShape(WarehouseArea area)
    {
        int w = Random.Inclusive(area.Width);
        int l = Random.Inclusive(area.Length);
        return area.Shape switch
        {
            WarehouseShape.Hall => HallShape(w, l, area),
            WarehouseShape.Strip => StripShape(w, l, area),
            WarehouseShape.Small => new DrawnArea(Box(0, 0, w, l), area.Type, area.Phase),
            _ => new DrawnArea(DepotFloor(w, l, area.Arms, area.Pillars, area.In == DoorSides.None ? 0 : area.DoorLengths.Max() + 1), area.Type, area.Phase)
        };
    }

    private Dictionary<int, HashSet<Cell>> ComposeAreas(IReadOnlyList<WarehouseArea> areas, List<DrawnArea> shapes)
    {
        var level = new LayoutProblem<int> { MinimumDistance = 2 };
        for (int i = 0; i < areas.Count; i++)
        {
            var shape = shapes[i];
            level.AddRoom(i, [new RoomShape(shape.Outline, shape.Doors.Count > 0 ? shape.Doors : DoorsOf(shape, areas[i]), CanTurn(areas[i]) ? RoomShape.AllTurns : [ShapeTurn.Identity])],
                areas[i].IsCorridor);
        }

        for (int i = 0; i < areas.Count; i++)
        {
            int? host = areas[i].Host;
            if (host is null)
            {
                continue;
            }

            level.Join(host.Value, i);
            if (areas[i].In != DoorSides.None)
            {
                level.DoorSides[(i, host.Value)] = areas[i].In;
            }

            if (shapes[i].HostSide != DoorSides.None)
            {
                level.DoorSides[(host.Value, i)] = shapes[i].HostSide;
            }
        }

        if (Request.WarehouseKind == WarehouseKind.Compact)
        {
            level.MayTouchPairs.AddRange(Enumerable.Range(0, areas.Count).SelectMany(i => Enumerable.Range(i + 1, areas.Count - i - 1).Select(j => (i, j))));
        }

        var layout = new BlockSolver(Random).Solve(level);
        return layout.ToDictionary(room => room.Key, room => Fit(shapes[room.Key], room.Value));
    }

    private static bool CanTurn(WarehouseArea area) => area.Shape is not (WarehouseShape.Hall or WarehouseShape.Strip) && area.In == DoorSides.None;

    // Returns doors on the outer walls of the shape that face its ways, one for each join length
    private static List<ShapeDoor> DoorsOf(DrawnArea shape, WarehouseArea area)
    {
        var units = new HashSet<(Cell From, Cell To, char Face)>();
        foreach (var cell in shape.Cells)
        {
            foreach ((int du, int dv, char face, var from, var to) in new[]
            {
                (-1, 0, 'W', cell, cell with { V = cell.V + 1 }), (1, 0, 'E', cell with { U = cell.U + 1 }, new Cell(cell.U + 1, cell.V + 1)),
                (0, -1, 'N', cell, cell with { U = cell.U + 1 }), (0, 1, 'S', cell with { V = cell.V + 1 }, new Cell(cell.U + 1, cell.V + 1))
            })
            {
                if (!shape.Outline.Contains(new Cell(cell.U + du, cell.V + dv)))
                {
                    units.Add((from, to, face));
                }
            }
        }

        var doors = new HashSet<(Cell, Cell)>();
        foreach ((var from, var to, char face) in units)
        {
            (int du, int dv) = (to.U - from.U, to.V - from.V);
            foreach (int length in area.DoorLengths)
            {
                if (Enumerable.Range(0, length).All(k => units.Contains((new Cell(from.U + du * k, from.V + dv * k), new Cell(from.U + du * (k + 1), from.V + dv * (k + 1)), face))))
                {
                    doors.Add((from, new Cell(from.U + du * length, from.V + dv * length)));
                }
            }
        }

        return doors.Select(door => new ShapeDoor(new Point(door.Item1.U, door.Item1.V), new Point(door.Item2.U, door.Item2.V))).ToList();
    }

    private void WriteAreas(IReadOnlyList<WarehouseArea> areas, List<DrawnArea> shapes, Dictionary<int, HashSet<Cell>> placed)
    {
        int[] ids = new int[areas.Count];
        var open = new HashSet<RoomPair>();
        for (int i = 0; i < areas.Count; i++)
        {
            var shape = shapes[i];
            var rects = placed[i].ToRects();
            if (shape.Type == RoomType.Hall)
            {
                var ordered = rects.OrderByDescending(rect => rect.W * rect.H).ToArray();
                ids[i] = AddHall(ordered[0], shape.Phase, ordered[0].W >= ordered[0].H);
                foreach (var arm in ordered.Skip(1))
                {
                    AddArm(ids[i], arm, arm.W >= arm.H);
                }
            }
            else
            {
                ids[i] = AddDepot(rects, shape.Type, shape.Phase, NewGroup());
            }
        }

        for (int i = 0; i < areas.Count; i++)
        {
            int? host = areas[i].Host;
            if (host is not null)
            {
                AddDesignedDoor(ids[host.Value], ids[i], open);
            }
        }

        CloseWing(ids, open, new HashSet<int>());
        Start = Role(WarehouseRole.Start);
        Keys.Add(Role(WarehouseRole.Generator));
        int end = Role(WarehouseRole.End);
        int arena = Role(WarehouseRole.Arena);
        End = end >= 0 ? end : arena;
        Arena = arena >= 0 ? arena : null;
        var fights = Enumerable.Range(0, areas.Count).Where(i => areas[i].Role.HasFlag(WarehouseRole.Fight)).ToList();
        if (fights.Count > 0 && End is not null && !fights.Any(i => ids[i] == End))
        {
            fights.Add(Array.IndexOf(ids, End.Value));
        }

        foreach (int i in fights)
        {
            FightShares[ids[i]] = Random.Uniform(areas[i].FightShare.Min, areas[i].FightShare.Max);
        }

        int gate = Locks.Select(pair => pair.To).DefaultIfEmpty(-1).First();
        GateRoom = gate >= 0 ? gate : null;
        return;

        int Role(WarehouseRole role) => Enumerable.Range(0, areas.Count).Where(i => areas[i].Role.HasFlag(role)).Select(i => ids[i]).DefaultIfEmpty(-1).Last();
    }

    private static HashSet<Cell> Fit(DrawnArea shape, PlacedRoom<int> placed)
    {
        var target = placed.Cells;

        var moved = shape.Outline.Select(Turn).ToList();
        (int du, int dv) = (target.Min(c => c.U) - moved.Min(c => c.U), target.Min(c => c.V) - moved.Min(c => c.V));
        if (moved.Count != target.Count || !moved.All(c => target.Contains(new Cell(c.U + du, c.V + dv))))
        {
            throw new InvalidOperationException("Cannot fit the area into its placed outline.");
        }

        return shape.Cells.Select(Turn).Select(c => new Cell(c.U + du, c.V + dv)).ToHashSet();

        Cell Turn(Cell cell) => placed.Turn.Apply(cell);
    }

    // Draws a hall l long and w deep, giving it one bay on a side if it has a bay
    private DrawnArea HallShape(int w, int l, WarehouseArea area)
    {
        var cells = Box(0, 0, l, w);
        if (area.HasBay && l >= 8 && Random.Next() < 0.9f)
        {
            int bl = Random.Inclusive(4, Math.Min(7, l - 4)), bd = Random.Inclusive(2, 3);
            int b0 = l - bl - 2 >= 2 ? Random.Inclusive(2, l - bl - 2) : 0;
            cells.UnionWith(Random.Next() < 0.5f ? Box(b0, -bd, b0 + bl, 0) : Box(b0, w, b0 + bl, w + bd));
        }

        return new DrawnArea(cells, RoomType.Hall, area.Phase);
    }

    private static DrawnArea StripShape(int w, int l, WarehouseArea area)
    {
        var shape = new DrawnArea(Box(0, 0, l, w), RoomType.Hall, area.Phase);
        if (area.Ends.HasFlag(DoorSides.MinX))
        {
            shape.Doors.Add(new ShapeDoor(new Point(0, 0), new Point(0, w)));
        }

        if (area.Ends.HasFlag(DoorSides.MaxX))
        {
            shape.Doors.Add(new ShapeDoor(new Point(l, 0), new Point(l, w)));
        }

        return shape;
    }

    // Draws a depot floor as a box, an L, a T or an I, keeping `keep` pieces of its west and east walls straight for doors, with two-by-two pillars
    // inside
    private HashSet<Cell> DepotFloor(int w, int d, int arms, int pillars, int keep)
    {
        var form = arms == 0 ? Random.Choice((DepotForm[])[DepotForm.Box, DepotForm.LShape]) : Random.Choice((DepotForm[])[DepotForm.LShape, DepotForm.TShape, DepotForm.IShape]);
        int band = Math.Max(3, d * 2 / 5);
        if (form == DepotForm.IShape && (d - band) / 2 < keep)
        {
            form = DepotForm.TShape;
        }

        var cells = Box(0, 0, w, d);
        int b = Math.Min(Random.Inclusive(d / 3, d / 2), d - keep);
        if (form == DepotForm.LShape && b >= 2)
        {
            int a = Random.Inclusive(w / 3, w / 2);
            int cu = Random.Next() < 0.5f ? 0 : w - a;
            cells.ExceptWith(Box(cu, d - b, cu + a, d));
        }
        else if (form == DepotForm.TShape)
        {
            int sw = Math.Max(3, w / 3), sl = Math.Max(3, d / 2), su = (w - sw) / 2;
            cells.UnionWith(Box(su, d, su + sw, d + sl));
        }
        else if (form == DepotForm.IShape)
        {
            int cut = Math.Max(2, w / 4), v0 = (d - band) / 2 + 1;
            cells.ExceptWith(Box(0, v0, cut, v0 + band));
            cells.ExceptWith(Box(w - cut, v0, w, v0 + band));
        }

        for (int pillar = 0; pillar < pillars; pillar++)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int pu = Random.Inclusive(3, Math.Max(3, w - 5)), pv = Random.Inclusive(3, Math.Max(3, d - 5));
                var hole = Box(pu, pv, pu + 2, pv + 2);
                if (hole.All(cell => Box(cell.U - 2, cell.V - 2, cell.U + 3, cell.V + 3).All(cells.Contains)))
                {
                    cells.ExceptWith(hole);
                    break;
                }
            }
        }

        return cells;
    }

    private static HashSet<Cell> Box(int u0, int v0, int u1, int v1) => UnitRect.FromEdges(u0, v0, u1, v1).ToCells();
}
