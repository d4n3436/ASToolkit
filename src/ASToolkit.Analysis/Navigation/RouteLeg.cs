using System.Numerics;

namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Represents the walk from one stop of the route to the next.
/// </summary>
/// <param name="Phase">The gate state the leg is walked in.</param>
/// <param name="Points">The corners of the leg's polyline, from its start to its stop.</param>
/// <param name="Pixels">The walked length of the leg.</param>
/// <param name="Relaxed">The gates the plan opened for the leg that no objective of the route opens.</param>
public sealed record RouteLeg(RoutePhase Phase, Vector2[] Points, float Pixels, ClosedGates Relaxed = ClosedGates.None);
