using System.Drawing;

namespace ASToolkit.Generation.Exterior;

internal sealed record Shape(int Width, int Depth, Notch[] Notches)
{
    public int Area => Width * Depth - Notches.Sum(notch => notch.Width * notch.Depth);

    public Rectangle[] GetRects(Point origin)
    {
        var rects = new List<Rectangle>();
        for (int v = 0; v < Depth; v++)
        {
            int from = 0, to = Width;
            foreach (var notch in Notches.Where(notch => notch.Corner is Corner.West or Corner.North ? v < notch.Depth : v >= Depth - notch.Depth))
            {
                if (notch.Corner is Corner.East or Corner.North)
                    to = Math.Min(to, Width - notch.Width);
                else
                    from = Math.Max(from, notch.Width);
            }

            if (rects.Count > 0 && rects[^1].X == origin.X + from && rects[^1].Width == to - from && rects[^1].Bottom == origin.Y + v)
                rects[^1] = rects[^1] with { Height = rects[^1].Height + 1 };
            else
                rects.Add(new Rectangle(origin.X + from, origin.Y + v, to - from, 1));
        }

        return rects.ToArray();
    }
}
