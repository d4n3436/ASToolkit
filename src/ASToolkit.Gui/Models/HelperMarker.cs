using System.Numerics;
using ASToolkit.Engine;
using Avalonia.Media.Imaging;

namespace ASToolkit.Gui.Models;

/// <summary>
/// Represents the marker the map viewer draws over a helper sprite, a sprite placed on the map that the game never shows, such as a monster spawner, a script trigger or a hidden blocker.
/// </summary>
/// <param name="Sprite">The sprite.</param>
/// <param name="Kind">The role of the sprite.</param>
public sealed record HelperMarker(Sprite Sprite, HelperKind Kind)
{
    /// <summary>
    /// Gets the image of the frame displayed by the sprite.
    /// </summary>
    public Bitmap? Image { get; init; }

    /// <summary>
    /// Gets the top left corner of <see cref="Image"/> on the map, in map pixels.
    /// </summary>
    public Vector2 ImageOrigin { get; init; }
}
