namespace ASToolkit.Generation.Patching;

/// <summary>
/// Represents a generated level and where it goes in the random add-on.
/// </summary>
/// <param name="Number">The level's number in the add-on.</param>
/// <param name="Level">The generated level.</param>
public sealed record RandomAddOnLevel(int Number, GeneratedLevel Level);
