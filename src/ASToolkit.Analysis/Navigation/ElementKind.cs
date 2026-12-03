namespace ASToolkit.Analysis.Navigation;

/// <summary>
/// Specifies the kinds of gameplay elements passed by a route.
/// </summary>
public enum ElementKind
{
    /// <summary>
    /// Placed monster.
    /// </summary>
    Monster,

    /// <summary>
    /// Boss.
    /// </summary>
    Boss,

    /// <summary>
    /// Scripted spawner.
    /// </summary>
    Spawner,

    /// <summary>
    /// Endless monster generator.
    /// </summary>
    EndlessGenerator,

    /// <summary>
    /// Monster teleport pad.
    /// </summary>
    TeleportPad,

    /// <summary>
    /// Dynamite site.
    /// </summary>
    DynamiteSite,

    /// <summary>
    /// The breaker.
    /// </summary>
    Breaker,

    /// <summary>
    /// Fence generator.
    /// </summary>
    Generator,

    /// <summary>
    /// Electric fence.
    /// </summary>
    Fence,

    /// <summary>
    /// Mounted cannon.
    /// </summary>
    MountedCannon,

    /// <summary>
    /// Breakable wall.
    /// </summary>
    SecretWall,

    /// <summary>
    /// Breakable wall over a monster hole, removed by the breaker.
    /// </summary>
    PowerTrap,

    /// <summary>
    /// Wall that blows open with its ambush.
    /// </summary>
    SpawnWall,

    /// <summary>
    /// Monster hole in a wall.
    /// </summary>
    MonsterHole,

    /// <summary>
    /// Breakable crate.
    /// </summary>
    Crate,

    /// <summary>
    /// Pickup on the floor.
    /// </summary>
    Pickup
}
