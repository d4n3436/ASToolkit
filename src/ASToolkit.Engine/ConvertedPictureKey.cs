namespace ASToolkit.Engine;

/// <summary>
/// Represents the key of a converted picture shared across maps.
/// </summary>
/// <param name="Path">The path of the picture file.</param>
/// <param name="IsText">Whether the picture is converted as text.</param>
public readonly record struct ConvertedPictureKey(string Path, bool IsText);
