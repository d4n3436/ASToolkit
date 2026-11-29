using ASToolkit.Formats;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Analysis;

/// <summary>
/// Provides the loading and analysis of a level's map and script.
/// </summary>
public sealed class LevelLoader
{
    private readonly ObjectTable _objects;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelLoader"/> class.
    /// </summary>
    /// <param name="objects">The object table.</param>
    public LevelLoader(ObjectTable objects)
    {
        _objects = objects;
    }

    /// <summary>
    /// Loads a level of a game folder from its map and the level script beside it.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="level">The level to load.</param>
    /// <returns>The level, or null if the map doesn't have a route.</returns>
    public LoadedLevel? Load(string gameFolder, GameLevel level) => LoadMap(Path.Combine(gameFolder, level.MapPath), level);

    /// <summary>
    /// Loads a map and the level script beside it into a level.
    /// </summary>
    /// <param name="mapPath">The path of the map file.</param>
    /// <param name="level">The level of the game the map belongs to, or null if it belongs to none.</param>
    /// <returns>The level, or null if the map doesn't have a route.</returns>
    public LoadedLevel? LoadMap(string mapPath, GameLevel? level)
    {
        var map = MapResourceBuilder.Load(mapPath);
        var script = LevelScriptReader.Read(Path.ChangeExtension(mapPath, ".lgc"), _objects.ScriptVersion);
        var analysis = RouteAnalyzer.Analyze(level, map, script, _objects);
        if (analysis is null)
        {
            return null;
        }

        var measures = LevelMeasurer.Measure(map, script, analysis, _objects);
        var survey = LevelSurveyor.Survey(map, script, analysis, _objects, measures);
        return new LoadedLevel
        {
            Level = level,
            Map = map,
            Script = script,
            Analysis = analysis,
            Measures = measures,
            Model = analysis.Model,
            Survey = survey,
            Atlas = RoomAtlas.Read(survey, analysis.Grid.Edges, map.Sprites, _objects)
        };
    }
}
