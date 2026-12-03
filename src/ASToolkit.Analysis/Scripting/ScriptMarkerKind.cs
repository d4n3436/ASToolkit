namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Specifies the kinds of events a level script marks on the map.
/// </summary>
public enum ScriptMarkerKind
{
    /// <summary>
    /// Any other event.
    /// </summary>
    Other,

    /// <summary>
    /// A unit being built.
    /// </summary>
    Spawn,

    /// <summary>
    /// A respawn point.
    /// </summary>
    Checkpoint,

    /// <summary>
    /// A blackout that locks the doors.
    /// </summary>
    Blackout,

    /// <summary>
    /// The end of the level.
    /// </summary>
    Exit
}
