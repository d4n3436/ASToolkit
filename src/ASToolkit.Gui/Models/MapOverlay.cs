using ASToolkit.Analysis.Navigation;
using ASToolkit.Analysis.Scripting;

namespace ASToolkit.Gui.Models;

/// <summary>
/// Represents the overlay drawn by the map viewer over a map, in map pixels.
/// </summary>
public sealed class MapOverlay
{
    /// <summary>
    /// Gets the events of the level script.
    /// </summary>
    public required IReadOnlyList<ScriptMarker> Markers { get; init; }

    /// <summary>
    /// Gets the walked tour of the level, or null when the level doesn't have one.
    /// </summary>
    public RouteAnalysis? Route { get; init; }
}
