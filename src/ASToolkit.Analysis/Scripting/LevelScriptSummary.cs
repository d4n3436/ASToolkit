using ASToolkit.Formats;

namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Represents the doors and the trigger areas set up by a level script.
/// </summary>
public sealed class LevelScriptSummary
{
    /// <summary>
    /// Gets a value indicating whether the level ends after its monsters and dynamite sites are cleared.
    /// </summary>
    public bool ShouldClearMonsters { get; init; }

    /// <summary>
    /// Gets a value indicating whether the doors are locked from the start.
    /// </summary>
    public bool DoorsLocked { get; init; }

    /// <summary>
    /// Gets the trigger that turns the lights off and locks the doors, or null.
    /// </summary>
    public TriggerArea? Blackout { get; init; }

    /// <summary>
    /// Gets the triggers that move the respawn point.
    /// </summary>
    public IReadOnlyList<TriggerArea> Checkpoints { get; init; } = [];

    /// <summary>
    /// Gets the trigger that wins the level, or null.
    /// </summary>
    public TriggerArea? Exit { get; init; }
}
