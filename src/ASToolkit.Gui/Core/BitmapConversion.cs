using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace ASToolkit.Gui.Core;

/// <summary>
/// Provides conversions of toolkit images into Avalonia bitmaps.
/// </summary>
public static class BitmapConversion
{
    /// <summary>
    /// Copies an opaque image into a new bitmap.
    /// </summary>
    /// <param name="image">The image to copy.</param>
    /// <returns>The bitmap that holds the copy.</returns>
    public static unsafe WriteableBitmap ToBitmap(Image<Rgb24> image)
    {
        var bitmap = CreateOpaque(new PixelSize(image.Width, image.Height));
        using var buffer = bitmap.Lock();
        image.ProcessPixelRows(rows =>
        {
            for (int y = 0; y < rows.Height; y++)
            {
                var source = rows.GetRowSpan(y);
                var target = new Span<Bgra32>((byte*)buffer.Address + y * buffer.RowBytes, rows.Width);
                for (int x = 0; x < source.Length; x++)
                {
                    target[x] = new Bgra32(source[x].R, source[x].G, source[x].B);
                }
            }
        });

        return bitmap;
    }

    /// <summary>
    /// Creates an opaque 32-bit bitmap at the default resolution.
    /// </summary>
    /// <param name="size">The size of the bitmap in pixels.</param>
    /// <returns>The new bitmap.</returns>
    public static WriteableBitmap CreateOpaque(PixelSize size) => new(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

    /// <summary>
    /// Creates a 32-bit bitmap with premultiplied alpha at the default resolution.
    /// </summary>
    /// <param name="size">The size of the bitmap in pixels.</param>
    /// <returns>The new bitmap.</returns>
    public static WriteableBitmap CreatePremultiplied(PixelSize size) => new(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    /// <summary>
    /// Copies rows of pixels into a bitmap of the same width.
    /// </summary>
    /// <param name="bitmap">The bitmap to write to.</param>
    /// <param name="pixels">The pixels, row by row.</param>
    public static void Write(WriteableBitmap bitmap, ReadOnlySpan<Bgra32> pixels) => Write(bitmap, pixels, new PixelRect(bitmap.PixelSize));

    /// <summary>
    /// Copies rows of pixels into an area of a bitmap.
    /// </summary>
    /// <param name="bitmap">The bitmap to write to.</param>
    /// <param name="pixels">The pixels of the area, row by row.</param>
    /// <param name="area">The area of the bitmap to write, in pixels.</param>
    public static unsafe void Write(WriteableBitmap bitmap, ReadOnlySpan<Bgra32> pixels, PixelRect area)
    {
        using var buffer = bitmap.Lock();
        for (int row = 0; row < area.Height; row++)
        {
            pixels.Slice(row * area.Width, area.Width).CopyTo(new Span<Bgra32>((byte*)buffer.Address + (area.Y + row) * buffer.RowBytes + area.X * sizeof(Bgra32), area.Width));
        }
    }
}
