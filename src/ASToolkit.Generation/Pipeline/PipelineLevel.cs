using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Stages;

namespace ASToolkit.Generation.Pipeline;

/// <summary>
/// Represents a generated level ready to be written.
/// </summary>
public sealed class PipelineLevel
{
    /// <summary>
    /// Gets the number of the campaign level the generated level is drawn for.
    /// </summary>
    public required int Number { get; init; }

    /// <summary>
    /// Gets the level of the random add-on the generated level is played as.
    /// </summary>
    public required GameLevel GameLevel { get; init; }

    /// <summary>
    /// Gets the kind of building the generated level is.
    /// </summary>
    public required Building Building { get; init; }

    /// <summary>
    /// Gets the wall set of the generated level.
    /// </summary>
    public required WallSet WallSet { get; init; }

    /// <summary>
    /// Gets the generated map.
    /// </summary>
    public required MapResourceBuilder Map { get; init; }

    /// <summary>
    /// Gets the generated script.
    /// </summary>
    public required LevelScript Script { get; init; }

    /// <summary>
    /// Gets the text of the briefing.
    /// </summary>
    public required string Briefing { get; init; }

    /// <summary>
    /// Gets the summary of the level.
    /// </summary>
    public required LevelSummary Summary { get; init; }

    internal Level Model { get; init; } = new();

    internal WallGrid? WallGrid { get; init; }

    internal LevelBudget? Budget { get; init; }

    internal IReadOnlyList<PlannedFight> Fights { get; init; } = [];

    /// <summary>
    /// Writes the map and its script next to it.
    /// </summary>
    /// <param name="mapPath">The path of the map file to write.</param>
    public void Write(string mapPath)
    {
        File.WriteAllBytes(mapPath, Map.ToBytes());
        File.WriteAllBytes(Path.ChangeExtension(mapPath, ".lgc"), LevelScriptWriter.Format(Script));
    }
}
