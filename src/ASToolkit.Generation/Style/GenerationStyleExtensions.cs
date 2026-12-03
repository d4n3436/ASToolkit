namespace ASToolkit.Generation.Style;

/// <summary>
/// Provides extension members for <see cref="GenerationStyle"/>.
/// </summary>
public static class GenerationStyleExtensions
{
    extension(GenerationStyle style)
    {
        /// <summary>Gets the number of levels in a campaign of the style.</summary>
        public int LevelCount => style == GenerationStyle.AddOn ? 5 : 10;
    }
}
