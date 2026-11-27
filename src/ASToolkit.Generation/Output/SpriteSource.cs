namespace ASToolkit.Generation.Output;

/// <summary>
/// Specifies whether the generator built a sprite of a level from its layout or its own rules, or copied it from an original level's scene.
/// </summary>
public enum SpriteSource
{
    /// <summary>
    /// Walls, floor, roof, doors and fences laid from the layout.
    /// </summary>
    Layout,

    /// <summary>
    /// A piece of a scene or site copied from an original.
    /// </summary>
    CopiedScene,

    /// <summary>
    /// A piece placed by the generator's own rules.
    /// </summary>
    Model
}
