using System.Numerics;

namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Represents an event of a level script at a place on the map.
/// </summary>
/// <param name="Kind">The kind of the event.</param>
/// <param name="Position">The center of the area the player has to come within.</param>
/// <param name="Radius">The radius the player has to come within.</param>
/// <param name="Source">The position of the sprite that runs the event.</param>
/// <param name="Label">The description of the event.</param>
public readonly record struct ScriptMarker(ScriptMarkerKind Kind, Vector3 Position, float Radius, Vector3 Source, string Label);
