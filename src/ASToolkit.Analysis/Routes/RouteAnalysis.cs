using ASToolkit.Formats;
using ASToolkit.Analysis.Scripting;
using System.Numerics;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Analysis.Routes;

/// <summary>
/// Represents the tour of a level and where its gameplay elements sit on it.
/// </summary>
public sealed class RouteAnalysis
{
    /// <summary>
    /// Gets a value indicating whether the level ends once its monsters are cleared.
    /// </summary>
    public bool ShouldClearMonsters { get; init; }

    /// <summary>
    /// Gets the trigger area that ends the level, or null if no trigger area ends it.
    /// </summary>
    public TriggerArea? Exit { get; init; }

    /// <summary>
    /// Gets a value indicating whether the doors of the level start locked, or null when the level script doesn't say.
    /// </summary>
    public bool? DoorsInitiallyLocked { get; init; }

    /// <summary>
    /// Gets the level of the game the map belongs to.
    /// </summary>
    public required GameLevel? Level { get; init; }

    /// <summary>
    /// Gets the wall set of the analyzed level.
    /// </summary>
    public required WallSet WallSet { get; init; }

    /// <summary>
    /// Gets the model of the level the tour was planned on.
    /// </summary>
    public required LevelModel Model { get; init; }

    /// <summary>
    /// Gets the length of one cell step in pixels.
    /// </summary>
    public required float Step { get; init; }

    /// <summary>
    /// Gets the number of cells reachable from the start.
    /// </summary>
    public required int ReachableCells { get; init; }

    /// <summary>
    /// Gets the walked length of the tour in pixels.
    /// </summary>
    public required int RoutePixels { get; init; }

    /// <summary>
    /// Gets the shortest walking distance from the start to the farthest cell of the tour, in pixels.
    /// </summary>
    public required int SpinePixels { get; init; }

    /// <summary>
    /// Gets the share of the tour that walks over cells it already covered.
    /// </summary>
    public required float RevisitShare { get; init; }

    /// <summary>
    /// Gets the tour's stretches, merged by gate state.
    /// </summary>
    public required IReadOnlyList<RouteLeg> Legs { get; init; }

    /// <summary>
    /// Gets the objectives in completion order.
    /// </summary>
    public required IReadOnlyList<RouteObjective> Objectives { get; init; }

    /// <summary>
    /// Gets the gameplay elements.
    /// </summary>
    public required IReadOnlyList<RouteElement> Elements { get; init; }

    /// <summary>
    /// Gets the gate measurements.
    /// </summary>
    public required GateMeasurement Gating { get; init; }

    /// <summary>
    /// Gets the checkpoints the tour reaches.
    /// </summary>
    public required IReadOnlyList<RouteCheckpoint> Checkpoints { get; init; }

    /// <summary>
    /// Gets the fallbacks the tour needed, such as secret walls or forced gates.
    /// </summary>
    public required FallbackUsage FallbackUsage { get; init; }

    /// <summary>
    /// Gets the walked cells in order.
    /// </summary>
    public required IReadOnlyList<Cell> Tour { get; init; }

    /// <summary>
    /// Gets the routing grid.
    /// </summary>
    public required RouteGrid Grid { get; init; }

    internal IReadOnlyList<TriggerArea> RespawnTriggers { get; init; } = [];

    internal LevelScriptSummary Script { get; init; } = new();

    /// <summary>
    /// Splits the tour into stretches by gate state, dividing it in proportion to the lengths of the legs.
    /// </summary>
    /// <returns>The stretches of the tour.</returns>
    public TourRun[] GetTourRuns()
    {
        var points = Tour.Select(cell => Grid.Lattice.GetCenter(cell)).Select(center => center.ToVector2()).ToArray();
        if (points.Length < 2)
        {
            return [];
        }

        float[] lengths = new float[points.Length];
        for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
        {
            lengths[pointIndex] = lengths[pointIndex - 1] + Vector2.Distance(points[pointIndex], points[pointIndex - 1]);
        }

        float legTotal = Math.Max(1, Legs.Sum(leg => leg.Pixels));
        float total = Math.Max(1e-9f, lengths[^1]);
        var runs = new List<TourRun>();
        int start = 0;
        var current = GetPhase(0);
        for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
        {
            var phase = GetPhase(pointIndex);
            if (phase != current || pointIndex == points.Length - 1)
            {
                runs.Add(new TourRun(current, points[start..(pointIndex + 1)]));
                start = pointIndex;
                current = phase;
            }
        }

        return runs.ToArray();

        RoutePhase GetPhase(int point)
        {
            float share = lengths[point] / total;
            float walked = 0;
            var phase = RoutePhase.Free;
            foreach (var leg in Legs)
            {
                phase = leg.Phase;
                walked += leg.Pixels / legTotal;
                if (share < walked)
                {
                    break;
                }
            }

            return phase;
        }
    }
}
