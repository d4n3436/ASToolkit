using System.Drawing;
using ASToolkit.Bot.Rendering;
using ASToolkit.Engine;
using ASToolkit.Formats;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SixLabors.ImageSharp.PixelFormats;

namespace ASToolkit.Gui.Core;

internal sealed class AnimatedMapImage : IDisposable
{
    private readonly Map _map;
    private readonly Size _cell;
    private readonly int _columns;
    private readonly WriteableBitmap?[] _bitmaps;
    private readonly Rectangle[] _changed;
    private int _time;

    public AnimatedMapImage(Map map)
    {
        _map = map;
        Bounds = new Rectangle(0, 0, (int)MathF.Ceiling(map.Size.Width), (int)MathF.Ceiling(map.Size.Height));
        _cell = Size.Round(map.Session.Graphics.ScreenSize);
        _columns = (Bounds.Width + _cell.Width - 1) / _cell.Width;
        _bitmaps = new WriteableBitmap?[_columns * ((Bounds.Height + _cell.Height - 1) / _cell.Height)];
        _changed = new Rectangle[_bitmaps.Length];
        for (int i = 0; i < _changed.Length; i++)
        {
            _changed[i] = GetCellArea(i);
        }
    }

    public Rectangle Bounds { get; }

    public void AdvanceFrames(int elapsed)
    {
        int previous = _time;
        _time += elapsed;
        for (int layer = 0; layer < Map.LayerCount; layer++)
        {
            foreach (var sprite in _map.GetLayer(layer))
            {
                if (sprite is null or SText or Cannon || sprite == _map.Mouse || sprite.IsInvisible || sprite.Vid.IsHidden || sprite.Animation >= SpriteAnimation.Death
                    || sprite.LastFrame <= sprite.FirstFrame)
                    continue;

                int duration = Math.Max(1, sprite.Vid.GetVisualFrameDuration(sprite.Animation));
                int steps = _time / duration - previous / duration;
                if (steps == 0)
                    continue;

                int count = sprite.LastFrame - sprite.FirstFrame + 1;
                sprite.Frame = sprite.FirstFrame + ((sprite.Frame - sprite.FirstFrame + steps) % count + count) % count;
                MarkChanged(SpriteRenderer.GetFrameArea(sprite.Vid, sprite.Position));
            }
        }
    }

    public bool Render(Rectangle view)
    {
        bool isRendered = false;
        for (int i = 0; i < _changed.Length; i++)
        {
            var area = _changed[i];
            if (area.IsEmpty || !area.IntersectsWith(view))
                continue;

            _changed[i] = Rectangle.Empty;
            var cell = GetCellArea(i);
            var pixels = new Bgra32[area.Width * area.Height];
            MapImage.RenderScreenPart(_map, area, pixels);

            var bitmap = _bitmaps[i] ??= BitmapConversion.CreateOpaque(new Avalonia.PixelSize(cell.Width, cell.Height));
            BitmapConversion.Write(bitmap, pixels, new Avalonia.PixelRect(area.X - cell.X, area.Y - cell.Y, area.Width, area.Height));
            isRendered = true;
        }

        return isRendered;
    }

    public void Draw(DrawingContext context)
    {
        for (int i = 0; i < _bitmaps.Length; i++)
        {
            var bitmap = _bitmaps[i];
            if (bitmap is null)
                continue;

            var cell = GetCellArea(i);
            context.DrawImage(bitmap, new Avalonia.Rect(bitmap.Size), new Avalonia.Rect(cell.X, cell.Y, cell.Width, cell.Height));
        }
    }

    public void Dispose()
    {
        foreach (var bitmap in _bitmaps)
        {
            bitmap?.Dispose();
        }
    }

    private Rectangle GetCellArea(int index) =>
        Rectangle.Intersect(new Rectangle(index % _columns * _cell.Width, index / _columns * _cell.Height, _cell.Width, _cell.Height), Bounds);

    private void MarkChanged(Rectangle area)
    {
        area.Intersect(Bounds);
        if (area.IsEmpty)
            return;

        for (int row = area.Top / _cell.Height; row <= (area.Bottom - 1) / _cell.Height; row++)
        {
            for (int column = area.Left / _cell.Width; column <= (area.Right - 1) / _cell.Width; column++)
            {
                int index = row * _columns + column;
                var part = Rectangle.Intersect(area, GetCellArea(index));
                ref var changed = ref _changed[index];
                changed = changed.IsEmpty ? part : Rectangle.Union(changed, part);
            }
        }
    }
}
