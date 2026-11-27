using System.Numerics;
using System.Runtime.CompilerServices;
using ASToolkit.Engine;
using ASToolkit.Formats;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace ASToolkit.Bot.Rendering;

/// <summary>
/// Represents an image of a whole map with the mapping from map coordinates to image pixels.
/// </summary>
public sealed class MapImage : IDisposable
{
    private const uint Black = 0xff000000;
    private const int LightSampleMargin = 32;

    private static readonly ConditionalWeakTable<Map, Screen> Screens = [];

    /// <summary>
    /// Gets the image configuration with only the PNG format.
    /// </summary>
    public static Configuration PngConfiguration { get; } = new(new PngConfigurationModule());

    /// <summary>
    /// Gets the image.
    /// </summary>
    public required Image<Rgb24> Image { get; init; }

    /// <summary>
    /// Gets the point of the map at the image's top-left corner, in map pixels.
    /// </summary>
    public required Vector2 Origin { get; init; }

    /// <summary>
    /// Gets the scale of the image, in image pixels per map pixel.
    /// </summary>
    public required float Scale { get; init; }

    /// <summary>
    /// Draws a whole map one screen at a time, with the camera on that screen, leaving out text shown on the screen.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="scale">The scale of the image, in image pixels per map pixel, above 0 and at most 1.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not above 0 and at most 1.</exception>
    public static MapImage Render(Map map, float scale)
    {
        return Render(map, GetMapBounds(map), scale);
    }

    /// <summary>
    /// Draws an area of a map one screen at a time, with the camera on that screen, leaving out text shown on the screen.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="area">The area, in map pixels. The part outside the map is drawn black.</param>
    /// <param name="scale">The scale of the image, in image pixels per map pixel, above 0 and at most 1.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not above 0 and at most 1, or <paramref name="area"/> is empty.</exception>
    public static MapImage Render(Map map, System.Drawing.Rectangle area, float scale)
    {
        if (scale is <= 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The scale must be above 0 and at most 1.");

        if (area.Width <= 0 || area.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(area), area, "The area must not be empty.");

        var bounds = System.Drawing.Rectangle.Intersect(area, GetMapBounds(map));
        var tile = System.Drawing.Size.Round(map.Session.Graphics.ScreenSize);
        var pixels = new Bgra32[Math.Min(tile.Width, bounds.Width) * Math.Min(tile.Height, bounds.Height)];
        var image = new Image<Rgb24>(PngConfiguration, Math.Max(1, (int)MathF.Ceiling(area.Width * scale)), Math.Max(1, (int)MathF.Ceiling(area.Height * scale)));
        for (int top = bounds.Top / tile.Height * tile.Height; top < bounds.Bottom; top += tile.Height)
        {
            for (int left = bounds.Left / tile.Width * tile.Width; left < bounds.Right; left += tile.Width)
            {
                var part = System.Drawing.Rectangle.Intersect(new System.Drawing.Rectangle(left, top, tile.Width, tile.Height), bounds);
                if (part.IsEmpty)
                    continue;

                RenderScreenPart(map, part, pixels);
                var offset = new Point((int)MathF.Round((part.Left - area.Left) * scale), (int)MathF.Round((part.Top - area.Top) * scale));
                var target = new Size(
                    Math.Max(1, (int)MathF.Round((part.Right - area.Left) * scale) - offset.X),
                    Math.Max(1, (int)MathF.Round((part.Bottom - area.Top) * scale) - offset.Y));

                using var drawn = SixLabors.ImageSharp.Image.LoadPixelData(PngConfiguration, pixels.AsSpan(0, part.Width * part.Height), part.Width, part.Height);
                if (target.Width != part.Width || target.Height != part.Height)
                {
                    drawn.Mutate(context => context.Resize(target));
                }

                drawn.ProcessPixelRows(image, (source, destination) =>
                {
                    int width = Math.Min(source.Width, destination.Width - offset.X);
                    for (int y = 0; y < source.Height && offset.Y + y < destination.Height; y++)
                    {
                        PixelOperations<Bgra32>.Instance.ToRgb24(PngConfiguration, source.GetRowSpan(y)[..width], destination.GetRowSpan(offset.Y + y).Slice(offset.X, width));
                    }
                });
            }
        }

        return new MapImage { Image = image, Origin = new Vector2(area.Left, area.Top), Scale = scale };
    }

    /// <summary>
    /// Draws an area of a map that lies within one screen of a grid of screens starting at the map's origin, with the camera on that screen, leaving out text shown on the screen.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="area">The area, in map pixels.</param>
    /// <param name="pixels">The span that receives the pixels of the area, row by row.</param>
    /// <exception cref="ArgumentException"><paramref name="area"/> crosses the edge of a screen of the grid, or <paramref name="pixels"/> is smaller than <paramref name="area"/>.</exception>
    public static void RenderScreenPart(Map map, System.Drawing.Rectangle area, Span<Bgra32> pixels)
    {
        var tile = System.Drawing.Size.Round(map.Session.Graphics.ScreenSize);
        var screenArea = new System.Drawing.Rectangle(area.Left / tile.Width * tile.Width, area.Top / tile.Height * tile.Height, tile.Width, tile.Height);
        if (!screenArea.Contains(area))
            throw new ArgumentException("The area must lie within one screen of the grid.", nameof(area));

        var screen = Screens.GetValue(map, _ => new Screen(tile, true));
        lock (screen)
        {
            var savedShift = map.Shift;
            var texts = HideTexts(map);
            try
            {
                map.Shift = new Vector2(screenArea.Left, screenArea.Top);
                var kept = area with { X = area.X - screenArea.Left, Y = area.Y - screenArea.Top };
                screen.Viewport = System.Drawing.Rectangle.Intersect(System.Drawing.Rectangle.Inflate(kept, LightSampleMargin, LightSampleMargin), new System.Drawing.Rectangle(System.Drawing.Point.Empty, tile));
                Graphics.ClearScreen(screen, Black);
                for (var layer = ObjectLayer.Ground; layer < ObjectLayer.Menu; layer++)
                {
                    map.DrawLayer(screen, layer);
                }

                screen.CopyTo(pixels, kept);
            }
            finally
            {
                map.Shift = savedShift;
                foreach (var text in texts)
                {
                    text.IsInvisible = false;
                }
            }
        }
    }

    /// <summary>
    /// Converts a point on the map to its place in the image.
    /// </summary>
    /// <param name="point">The point, in map pixels.</param>
    /// <returns>The place in the image, in image pixels.</returns>
    public PointF ToImage(Vector2 point) => (point - Origin) * Scale;

    /// <inheritdoc/>
    public void Dispose() => Image.Dispose();

    private static List<SText> HideTexts(Map map)
    {
        var texts = new List<SText>();
        for (var layer = ObjectLayer.Ground; layer < ObjectLayer.Menu; layer++)
        {
            foreach (var sprite in map.GetLayer((int)layer))
            {
                if (sprite is SText { IsInvisible: false } text)
                {
                    text.IsInvisible = true;
                    texts.Add(text);
                }
            }
        }

        return texts;
    }

    private static System.Drawing.Rectangle GetMapBounds(Map map)
    {
        var size = map.Size;
        return new System.Drawing.Rectangle(0, 0, (int)MathF.Ceiling(size.Width), (int)MathF.Ceiling(size.Height));
    }
}
