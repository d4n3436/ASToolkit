using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Survey;
using ASToolkit.Analysis.Scripting;

namespace ASToolkit.Analysis;

/// <summary>
/// Represents a level loaded from its map and script, with its analysis.
/// </summary>
public sealed class LoadedLevel
{
    /// <summary>Gets the level of the game the map belongs to.</summary>
    public required GameLevel? Level { get; init; }

    /// <summary>Gets the map of the level.</summary>
    public required MapResourceBuilder Map { get; init; }

    /// <summary>Gets the level script of the level.</summary>
    public required LevelScriptSummary Script { get; init; }

    /// <summary>Gets the route analysis of the level.</summary>
    public required RouteAnalysis Analysis { get; init; }

    /// <summary>Gets the measurements of the level besides its tour.</summary>
    public required LevelMeasurement Measures { get; init; }

    /// <summary>Gets the model of the level.</summary>
    public required LevelModel Model { get; init; }

    /// <summary>Gets the survey of the level.</summary>
    public required LevelSurvey Survey { get; init; }

    /// <summary>Gets the rooms of the level with their roles and types.</summary>
    public required RoomAtlas Atlas { get; init; }
}
