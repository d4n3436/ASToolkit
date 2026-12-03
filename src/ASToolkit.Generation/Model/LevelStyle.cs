namespace ASToolkit.Generation.Model;

/// <summary>
/// Specifies how a level gates its route.
/// </summary>
public enum LevelStyle
{
    /// <summary>The doors are locked from the start until the breaker is pulled.</summary>
    LockedDoors,

    /// <summary>The lights go out and the doors lock at a trigger, until the breaker is pulled.</summary>
    Blackout,

    /// <summary>Electric fences close part of the base until a generator is destroyed.</summary>
    Fenced,

    /// <summary>The route is not gated.</summary>
    Ungated
}
