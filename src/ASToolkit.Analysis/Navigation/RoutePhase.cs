namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Specifies the gate state a leg of the route is walked in.
/// </summary>
public enum RoutePhase
{
    /// <summary>
    /// No gate is closed.
    /// </summary>
    Free,

    /// <summary>
    /// The doors are locked.
    /// </summary>
    DoorsLocked,

    /// <summary>
    /// The electric fences are up.
    /// </summary>
    FencesUp
}
