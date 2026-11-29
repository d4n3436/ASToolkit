namespace ASToolkit.Generation.Style;

/// <summary>
/// Provides extension members for <see cref="GenerationStyle"/>.
/// </summary>
public static class GenerationStyleExtensions
{
    extension(GenerationStyle style)
    {
        /// <summary>Gets the number of levels a campaign of the style generates.</summary>
        public int LevelCount => style == GenerationStyle.AddOn ? 5 : 10;
    }
}
