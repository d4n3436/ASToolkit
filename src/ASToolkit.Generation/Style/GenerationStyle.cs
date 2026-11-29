namespace ASToolkit.Generation.Style;

/// <summary>
/// Specifies whether a generator builds a ten-level campaign like the game's own or a five-level one that opens like an add-on.
/// </summary>
public enum GenerationStyle
{
    /// <summary>
    /// The campaign's ten levels.
    /// </summary>
    Campaign,

    /// <summary>
    /// An add-on's level 1, a compound or a city.
    /// </summary>
    AddOn
}
