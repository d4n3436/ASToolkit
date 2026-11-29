using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Outdoor;

internal sealed record OutdoorShape(int Width, int Depth, OutdoorNotch[] Notches)
{
    public int Area => Width * Depth - Notches.Sum(notch => notch.Width * notch.Depth);

    public UnitRect[] GetRects(Cell origin)
    {
        var rects = new List<UnitRect>();
        for (int v = 0; v < Depth; v++)
        {
            int from = 0, to = Width;
            foreach (var notch in Notches)
            {
                bool inRows = notch.Corner is OutdoorCorner.West or OutdoorCorner.North ? v < notch.Depth : v >= Depth - notch.Depth;
                if (!inRows)
                    continue;

                if (notch.Corner is OutdoorCorner.East or OutdoorCorner.North)
                    to = Math.Min(to, Width - notch.Width);
                else
                    from = Math.Max(from, notch.Width);
            }

            if (rects.Count > 0 && rects[^1].U == origin.U + from && rects[^1].W == to - from && rects[^1].EndV == origin.V + v)
                rects[^1] = rects[^1] with { H = rects[^1].H + 1 };
            else
                rects.Add(new UnitRect(origin.U + from, origin.V + v, to - from, 1));
        }

        return rects.ToArray();
    }
}
