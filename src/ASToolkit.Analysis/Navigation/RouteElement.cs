using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents a gameplay element of the level and where the route passes it.
/// </summary>
/// <param name="Kind">The element kind.</param>
/// <param name="Id">The object ID.</param>
/// <param name="Position">The position on the map.</param>
/// <param name="Progress">The share of the route walked at the point of the route nearest to the element.</param>
/// <param name="IsHidden">Whether the element is farther from the walkable ground than the player can see it from.</param>
/// <param name="Item">The pickup inside a crate, or the object ID of any other element.</param>
/// <param name="Trigger">The trigger area of a spawner.</param>
public sealed record RouteElement(ElementKind Kind, KnownObject Id, Vector2 Position, float Progress, bool IsHidden, KnownObject Item, TriggerArea? Trigger);
