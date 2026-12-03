using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents the route walked by a player through the objectives of a level.
/// </summary>
public sealed class RouteAnalysis
{
    /// <summary>
    /// Gets the level of the map.
    /// </summary>
    public GameLevel? Level { get; init; }

    /// <summary>
    /// Gets a value indicating whether the level ends once its monsters are cleared.
    /// </summary>
    public bool ShouldClearMonsters { get; init; }

    /// <summary>
    /// Gets the trigger area that ends the level.
    /// </summary>
    public TriggerArea? Exit { get; init; }

    /// <summary>
    /// Gets the starting position of the player.
    /// </summary>
    public Vector2 Start { get; init; }

    /// <summary>
    /// Gets the objectives in the order in which the route completes them.
    /// </summary>
    public IReadOnlyList<RouteObjective> Objectives { get; init; } = [];

    /// <summary>
    /// Gets the objectives the route doesn't reach, even with every gate opened.
    /// </summary>
    public IReadOnlyList<RouteObjective> Unreached { get; init; } = [];

    /// <summary>
    /// Gets the walks between the stops of the route.
    /// </summary>
    public IReadOnlyList<RouteLeg> Legs { get; init; } = [];

    /// <summary>
    /// Gets the gameplay elements passed by the route.
    /// </summary>
    public IReadOnlyList<RouteElement> Elements { get; init; } = [];

    /// <summary>
    /// Attempts to plan the route of a loaded level.
    /// </summary>
    /// <param name="grid">The walk grid of the loaded map.</param>
    /// <param name="search">The search over the grid.</param>
    /// <param name="file">The map file the level was loaded from.</param>
    /// <param name="script">The summary of the level script.</param>
    /// <param name="level">The level of the map, or <see langword="null"/> if the map isn't a level of a game.</param>
    /// <param name="analysis">The route when the level has a player start and an objective the player can reach; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the level has a route; otherwise, <see langword="false"/>.</returns>
    public static bool TryCreate(WalkGrid grid, PathSearch search, MapResourceBuilder file, LevelScriptSummary script, GameLevel? level, [NotNullWhen(true)] out RouteAnalysis? analysis) =>
        new RoutePlanner(grid, search, file, script, level).TryPlan(out analysis);
}
