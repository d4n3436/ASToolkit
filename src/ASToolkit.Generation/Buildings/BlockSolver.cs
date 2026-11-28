using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Buildings;

internal sealed class BlockSolver
{
    private readonly GrammarRandom _random;

    public BlockSolver(GrammarRandom random)
    {
        _random = random;
    }

    public Dictionary<T, PlacedRoom<T>> Solve<T>(LayoutProblem<T> problem)
        where T : notnull => new LayoutSolver<T>(problem, _random.Inclusive(1, 1_000_000)).Solve();

    // Solves one room against rooms held as one block that opens only at the given door segments, with the room keeping the given distance from the banned units or standing past the door end, and returns the cells of the room
    public HashSet<Cell> SolveAgainst(HashSet<Cell> block, IReadOnlyList<ShapeDoor> openings, IReadOnlyList<RoomShape> shapes, HashSet<Cell> banned, bool isBeyond, int distance)
    {
        if (openings.Count == 0)
        {
            return [];
        }

        // Add the block first to pin it where it stands
        var problem = new LayoutProblem<BlockPart> { MinimumDistance = distance };
        problem.AddRoom(BlockPart.Block, [new RoomShape(block, openings, [ShapeTurn.Identity])]);
        problem.AddRoom(BlockPart.Room, shapes);
        problem.Join(BlockPart.Room, BlockPart.Block);
        if (isBeyond)
        {
            problem.DoorSides[(BlockPart.Room, BlockPart.Block)] = DoorSides.MaxY;
            problem.BeyondPairs.Add((BlockPart.Room, BlockPart.Block));
        }
        else if (banned.Count > 0)
        {
            problem.ClearPairs.Add((BlockPart.Block, BlockPart.Room));
            problem.Obstacles.Add((BlockPart.Block, banned.ToRects()));
        }

        var layout = Solve(problem);
        if (layout.Count == 0)
        {
            return [];
        }

        var placedBlock = layout[BlockPart.Block].Cells;
        (int du, int dv) = (block.Min(cell => cell.U) - placedBlock.Min(cell => cell.U), block.Min(cell => cell.V) - placedBlock.Min(cell => cell.V));
        return layout[BlockPart.Room].Cells.Select(cell => new Cell(cell.U + du, cell.V + dv)).ToHashSet();
    }
}
