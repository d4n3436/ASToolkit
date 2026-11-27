using System.Drawing;
using System.Numerics;
using ASToolkit.Bot.Rendering;
using ASToolkit.Core;
using ASToolkit.Engine;
using Avalonia.Media.Imaging;
using SixLabors.ImageSharp.PixelFormats;

namespace ASToolkit.Gui.Core;

internal static class SpriteRenderer
{
    public const uint ProbeColor = 0xff010203;

    public static Rectangle GetFrameArea(Vid vid, Vector3 position)
    {
        var size = new Size(Math.Max(1, vid.FrameSize.Width * 2), Math.Max(1, vid.FrameSize.Height * 2));
        var center = position.ToDrawPosition();
        return new Rectangle((int)center.X - size.Width / 2, (int)center.Y - size.Height / 2, size.Width, size.Height);
    }

    public static bool Covers(Vid vid, Vector3 position, Point point)
    {
        var center = position.ToDrawPosition();
        var half = vid.FrameSize.Center;
        return Math.Abs(point.X - center.X) <= half.X + 1 && Math.Abs(point.Y - center.Y) <= half.Y + 1;
    }

    public static Screen Draw(Map map, Sprite sprite, Rectangle area, uint backdrop)
    {
        var screen = new Screen(area.Size, sprite.Vid is not VidHighColor);
        Graphics.ClearScreen(screen, backdrop);
        var savedShift = map.Shift;
        bool isHidden = sprite.Vid.IsHidden;
        map.Shift = new Vector2(area.X, area.Y);
        sprite.Vid.IsHidden = false;
        try
        {
            if (sprite is BuiltTerrain)
            {
                sprite.Vid.Draw(screen, sprite);
            }
            else
            {
                sprite.Draw(screen);
            }
        }
        finally
        {
            sprite.Vid.IsHidden = isHidden;
            map.Shift = savedShift;
        }

        return screen;
    }

    public static bool IsDrawnAt(Map map, Sprite sprite, Point point) =>
        IsDrawn(Draw(map, sprite, new Rectangle(point, new Size(1, 1)), ProbeColor), 0, ProbeColor);

    public static int GetDepthAt(Map map, Sprite sprite, Point point)
    {
        var screen = Draw(map, sprite, new Rectangle(point, new Size(1, 1)), ProbeColor);
        return IsDrawn(screen, 0, ProbeColor) ? screen.Depth[0] : -1;
    }

    public static Rectangle FindDrawnArea(Screen screen, uint backdrop)
    {
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int y = 0; y < screen.Size.Height; y++)
        {
            for (int x = 0; x < screen.Size.Width; x++)
            {
                if (!IsDrawn(screen, y * screen.Pitch + x, backdrop))
                    continue;

                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }

        return left > right ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
    }

    public static WriteableBitmap ToBitmap(Screen screen, Rectangle area, uint backdrop, bool clearBackdrop)
    {
        var cropped = new Bgra32[area.Width * area.Height];
        screen.CopyTo(cropped, area);
        for (int y = 0; clearBackdrop && y < area.Height; y++)
        {
            for (int x = 0; x < area.Width; x++)
            {
                if (!IsDrawn(screen, (area.Y + y) * screen.Pitch + area.X + x, backdrop))
                {
                    cropped[y * area.Width + x] = default;
                }
            }
        }

        var size = new Avalonia.PixelSize(area.Width, area.Height);
        var bitmap = clearBackdrop ? BitmapConversion.CreatePremultiplied(size) : BitmapConversion.CreateOpaque(size);
        BitmapConversion.Write(bitmap, cropped);
        return bitmap;
    }

    private static bool IsDrawn(Screen screen, int index, uint backdrop) =>
        screen.IsTrueColor ? screen.TrueColorPixels[index] != backdrop : screen.HighColorPixels[index] != screen.Format.Pack(backdrop);
}
