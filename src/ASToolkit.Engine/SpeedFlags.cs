namespace ASToolkit.Engine;

/// <summary>
/// Specifies the work skipped by a map to run faster (port-specific).
/// </summary>
[Flags]
public enum SpeedFlags
{
    /// <summary>
    /// Skip none of the work.
    /// </summary>
    None = 0,

    /// <summary>
    /// Skip drawing sprites, lights, weather and screen effects to the screen.
    /// </summary>
    SkipDrawing = 1 << 0,

    /// <summary>
    /// Skip decoding the pixels of sprite files and building their textures when a map loads, together with <see cref="SkipDrawing"/>.
    /// </summary>
    SkipPictures = 1 << 1,

    /// <summary>
    /// Reuse the sprite files converted from pictures by earlier sessions of the same run.
    /// </summary>
    ReuseConvertedPictures = 1 << 2,

    /// <summary>
    /// Reuse the surfaces decoded from hardware sprite files by earlier sessions of the same run.
    /// </summary>
    ReuseDecodedSurfaces = 1 << 3,

    /// <summary>
    /// Reuse the level scripts compiled by earlier sessions of the same run, while the session doesn't write a log.
    /// </summary>
    ReuseCompiledScripts = 1 << 4
}
