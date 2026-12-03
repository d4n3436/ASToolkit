using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using Xunit;

namespace ASToolkit.Tests.Generation;

[Trait("Category", "Integration")]
public class GeneratedWalkTests
{
    private const float StartReach = 60;
    private const int LeastCheckpoints = 18;

    [Fact]
    public void Generate_BothStyles_StandEverySpawnTriggerWhereEveryWalkThroughTheKeyToTheEndCrossesIt()
    {
        string[] broken = GeneratedLevels.GetInteriorCases().Select(generated => generated.WalkFaults.SpawnTrigger).OfType<string>().Order().ToArray();

        Assert.True(broken.Length == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_StandTheCheckpointBeforeTheBiggestFight()
    {
        int stood = GeneratedLevels.Campaign.Cases.Values.Concat(GeneratedLevels.AddOn.Cases.Values).Count(generated => generated.Level.Script.Checkpoint is not null);
        Assert.True(stood >= LeastCheckpoints, $"{stood} generated levels have a checkpoint, at least {LeastCheckpoints} expected");
        string[] broken = GeneratedLevels.GetInteriorCases().Select(generated => generated.WalkFaults.CheckpointOrder).OfType<string>().Order().ToArray();

        Assert.True(broken.Length == 0, string.Join(Environment.NewLine, broken));
    }

    [Fact]
    public void Generate_BothStyles_PassTheCheckpointOnTheWalkToTheBiggestFight()
    {
        string[] broken = GeneratedLevels.GetInteriorCases().Select(generated => generated.WalkFaults.CheckpointPass).OfType<string>().Order().ToArray();

        Assert.True(broken.Length == 0, string.Join(Environment.NewLine, broken));
    }

    internal static WalkFaults FindWalkFaults(GeneratedCase generated, WalkGrid grid)
    {
        if (!generated.IsInterior || generated.Analysis is null)
            return default;

        int start = grid.FindPassableCell(generated.Analysis.Start, StartReach, ClosedGates.None);
        bool hasCheckpoint = generated.Level.Script.Checkpoint is not null && generated.Level.Fights.Count > 0;

        return new WalkFaults(FindDodgedTriggers(generated, grid, start), hasCheckpoint ? FindCheckpointOrderFault(generated, grid, start) : null, hasCheckpoint ? FindCheckpointPassFault(generated, grid, start) : null);
    }

    private static string? FindDodgedTriggers(GeneratedCase generated, WalkGrid grid, int start)
    {
        var rooms = generated.Rooms;
        var triggers = LevelPipelineIntegrationTests.GetAmbushTriggers(generated).Distinct().ToArray();
        if (triggers.Length == 0 || !rooms.TryFindRoom(RoomRole.End, out int endRoom))
            return null;

        bool hasKey = rooms.TryFindRoom(RoomRole.Key, out int keyRoom);
        var dodged = triggers.Where(trigger => WalksAround(generated, grid, start, endRoom, trigger) && (!hasKey || WalksAround(generated, grid, start, keyRoom, trigger))).ToArray();

        return dodged.Length == 0 ? null
            : $"{generated.Name}: {dodged.Length} spawn triggers a walk through the key to the end can go around: {string.Join(", ", dodged.Select(trigger => $"{trigger.Center} r{trigger.Radius} room {generated.GetRoom(trigger.Center)}"))}";
    }

    private static string? FindCheckpointOrderFault(GeneratedCase generated, WalkGrid grid, int start)
    {
        int[] entered = GetEnteredRooms(generated);
        var search = new PathSearch(grid);
        search.SearchFrom(start, ClosedGates.None);
        int entry = search.Reached
            .ToArray()
            .Where(cell => entered.Contains(generated.GetRoom(grid.GetCenter(cell))))
            .Select(search.GetSteps)
            .DefaultIfEmpty(int.MaxValue)
            .Min();

        var checkpoint = generated.Level.Script.Checkpoint!.Value;
        int steps = search.GetSteps(grid.FindPassableCell(new Vector2(checkpoint.X, checkpoint.Y), StartReach, ClosedGates.None));

        return steps < 0 || steps > entry ? $"{generated.Name}: checkpoint past the biggest fight's room" : null;
    }

    private static string? FindCheckpointPassFault(GeneratedCase generated, WalkGrid grid, int start)
    {
        int[] entered = GetEnteredRooms(generated);
        var search = new PathSearch(grid);
        search.SearchFrom(start, ClosedGates.None);
        int entry = search.Reached
            .ToArray()
            .Where(cell => entered.Contains(generated.GetRoom(grid.GetCenter(cell))))
            .DefaultIfEmpty(-1)
            .MinBy(cell => cell < 0 ? int.MaxValue : search.GetSteps(cell));

        var walk = new List<Vector2>();
        var checkpoint = generated.Level.Script.Checkpoint!.Value;
        bool isPassed = entry >= 0 && search.TryGetPath(entry, walk)
            && walk.TakeWhile(point => !entered.Contains(generated.GetRoom(point))).Any(point => Vector2.Distance(point, new Vector2(checkpoint.X, checkpoint.Y)) < LevelScript.CheckpointRadius);

        return isPassed ? null : $"{generated.Name}: the walk to the biggest fight never comes within {LevelScript.CheckpointRadius} px of the checkpoint before the fight room";
    }

    private static int[] GetEnteredRooms(GeneratedCase generated)
    {
        var climax = generated.Level.Fights.MaxBy(fight => fight.HitPoints)!;

        return new[] { climax.Room, climax.Trigger?.Room ?? climax.Room }.Distinct().ToArray();
    }

    private static bool IsInside(WalkGrid grid, int cell, TriggerArea trigger) => Vector2.Distance(grid.GetCenter(cell), trigger.Center.ToVector2()) < trigger.Radius;

    private static bool WalksAround(GeneratedCase generated, WalkGrid grid, int start, int goalRoom, TriggerArea trigger)
    {
        int[] seen = new int[grid.Count];
        Array.Fill(seen, -1);
        var queue = new Queue<int>();
        if (!IsInside(grid, start, trigger))
        {
            seen[start] = 0;
            queue.Enqueue(start);
        }

        Span<int> steps = stackalloc int[8];
        while (queue.TryDequeue(out int cell))
        {
            if (generated.GetRoom(grid.GetCenter(cell)) == goalRoom)
                return true;

            grid.ExpandCell(cell, ClosedGates.None, seen, steps);
            foreach (int next in steps)
            {
                if (next >= 0 && seen[next] < 0 && !IsInside(grid, next, trigger))
                {
                    seen[next] = seen[cell] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }
}
