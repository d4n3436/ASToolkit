using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Provides methods to read the events marked on the map by a level script.
/// </summary>
public static class ScriptMarkerReader
{
    /// <summary>
    /// Reads the events of the level script and of the sprite stacks of a map.
    /// </summary>
    /// <param name="script">The summary of the level script.</param>
    /// <param name="map">The map.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <returns>The markers of the level.</returns>
    public static ScriptMarker[] Read(LevelScriptSummary script, MapResourceBuilder map, ObjectTable objects)
    {
        var markers = new List<ScriptMarker>();
        if (script.Blackout is not null)
        {
            markers.Add(CreateMarker(ScriptMarkerKind.Blackout, script.Blackout.Value, "level script: turn the lights off and lock the doors"));
        }

        foreach (var checkpoint in script.Checkpoints)
        {
            markers.Add(CreateMarker(ScriptMarkerKind.Checkpoint, checkpoint, "level script: set the respawn point"));
        }

        if (script.Exit is not null)
        {
            markers.Add(CreateMarker(ScriptMarkerKind.Exit, script.Exit.Value, "level script: win the level"));
        }

        foreach (var sprite in map.Sprites)
        {
            if (StackAction.TryReadStack(sprite.Payload.Span, out var stack) && stack.Length > 0)
            {
                new SpriteStackReader(sprite, objects, markers).ReadStack(stack);
            }
        }

        return markers.ToArray();
    }

    /// <summary>
    /// Finds the level script of a map.
    /// </summary>
    /// <param name="mapPath">The path of the map file.</param>
    /// <returns>The path of the level script, or <see langword="null"/> if there isn't one next to the map.</returns>
    public static string? FindLevelScript(string mapPath)
    {
        string? folder = Path.GetDirectoryName(mapPath);

        return folder is null ? null : GamePath.Resolve(folder, Path.GetFileNameWithoutExtension(mapPath) + ".lgc");
    }

    private static ScriptMarker CreateMarker(ScriptMarkerKind kind, TriggerArea area, string label)
    {
        var center = new Vector3(area.Center.ToVector2(), 0);

        return new ScriptMarker(kind, center, area.Radius, center, label);
    }
}
