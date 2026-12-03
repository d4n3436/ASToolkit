using System.Numerics;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents an objective completed along the route.
/// </summary>
/// <param name="Kind">The objective kind.</param>
/// <param name="Position">The position on the map.</param>
/// <param name="Progress">The share of the route walked when the objective is completed.</param>
/// <param name="TriggerRadius">The script's trigger radius when the objective is a blackout.</param>
public sealed record RouteObjective(ObjectiveKind Kind, Vector2 Position, float Progress, float TriggerRadius = 0);
