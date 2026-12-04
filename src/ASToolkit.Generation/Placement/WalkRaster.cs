using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Placement;

internal sealed class WalkRaster
{
    private const float Step = 4;
    private const float Margin = 64;
    private static readonly Size[] Corners = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];

    private readonly Vector2 _origin;
    private readonly int _columns;
    private readonly int _rows;
    private readonly bool[] _isBlocked;
    private bool[] _window = [];
    private bool[] _windowAfter = [];
    private int[] _labels = [];
    private int[] _labelsAfter = [];
    private int[] _queue = [];
    private int[] _joined = [];
    private bool[] _isOnBorder = [];

    public WalkRaster(Grid grid, IReadOnlyCollection<Point> floor)
    {
        var low = new Vector2(float.MaxValue);
        var high = new Vector2(float.MinValue);
        foreach (var cell in floor)
        {
            foreach (var corner in Corners)
            {
                var world = grid.ToWorld((cell + corner).ToVector2());
                low = Vector2.Min(low, world);
                high = Vector2.Max(high, world);
            }
        }

        _origin = (floor.Count == 0 ? Vector2.Zero : low) - new Vector2(Margin);
        var size = floor.Count == 0 ? Vector2.Zero : (high - low + new Vector2(2 * Margin)) / Step;
        _columns = (int)size.X + 1;
        _rows = (int)size.Y + 1;
        _isBlocked = new bool[_columns * _rows];
        var cells = floor as IReadOnlySet<Point> ?? floor.ToHashSet();
        for (int row = 0; row < _rows; row++)
        {
            for (int column = 0; column < _columns; column++)
            {
                _isBlocked[(row * _columns) + column] = !cells.Contains(grid.GetCell(GetSpot(column, row)));
            }
        }
    }

    public void MarkBox(Box box) => FillBox(_isBlocked, _columns, default, GetRange(box, 0), box);

    public void MarkSegment(Vector2 from, Vector2 to, float margin)
    {
        var range = GetRange(new Box((from + to) / 2, Vector2.Abs(to - from) / 2), margin);
        for (int row = range.Top; row < range.Bottom; row++)
        {
            for (int column = range.Left; column < range.Right; column++)
            {
                _isBlocked[(row * _columns) + column] |= GetSpot(column, row).MeasureDistanceToSegment(from, to) <= margin;
            }
        }
    }

    public bool CanPassAround(ReadOnlySpan<Box> boxes, float margin)
    {
        var low = boxes[0].Center - boxes[0].Half;
        var high = boxes[0].Center + boxes[0].Half;
        foreach (var box in boxes)
        {
            low = Vector2.Min(low, box.Center - box.Half);
            high = Vector2.Max(high, box.Center + box.Half);
        }

        var range = GetRange(new Box((low + high) / 2, (high - low) / 2), margin);
        int size = range.Width * range.Height;
        var before = CopyWindow(range);
        if (!before.Contains(true))
        {
            return true;
        }

        var after = _windowAfter.AsSpan(0, size);
        before.CopyTo(after);
        foreach (var box in boxes)
        {
            FillBox(after, range.Width, range.Location, Rectangle.Intersect(range, GetRange(box, 0)), box);
        }

        var labels = _labels.AsSpan(0, size);
        var labelsAfter = _labelsAfter.AsSpan(0, size);
        int routes = LabelRoutes(before, labels, range.Width, range.Height);
        int routesAfter = LabelRoutes(after, labelsAfter, range.Width, range.Height);
        var joined = _joined.AsSpan(0, routes + 1);
        joined.Fill(-1);
        for (int index = 0; index < size; index++)
        {
            if (!IsOnBorder(index, range.Size) || labels[index] == 0)
                continue;

            if (joined[labels[index]] < 0)
            {
                joined[labels[index]] = labelsAfter[index];
            }
            else if (joined[labels[index]] != labelsAfter[index])
            {
                return false;
            }
        }

        var isOnBorder = _isOnBorder.AsSpan(0, routesAfter + 1);
        isOnBorder.Clear();
        for (int index = 0; index < size; index++)
        {
            isOnBorder[labelsAfter[index]] |= IsOnBorder(index, range.Size);
        }

        for (int index = 0; index < size; index++)
        {
            if (labelsAfter[index] != 0 && joined[labels[index]] >= 0 && !isOnBorder[labelsAfter[index]])
            {
                return false;
            }
        }

        return true;
    }

    public bool HasSpotNear(Vector2 point, float reach, ReadOnlySpan<Box> boxes)
    {
        var range = GetRange(new Box(point, Vector2.Zero), reach);
        for (int row = range.Top; row < range.Bottom; row++)
        {
            for (int column = range.Left; column < range.Right; column++)
            {
                var spot = GetSpot(column, row);
                if (!_isBlocked[(row * _columns) + column] && Vector2.Distance(spot, point) <= reach && !IsInsideAnyBox(boxes, spot))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsOnBorder(int index, Size size)
    {
        (int row, int column) = Math.DivRem(index, size.Width);
        return row == 0 || column == 0 || row == size.Height - 1 || column == size.Width - 1;
    }

    private static bool IsInsideAnyBox(ReadOnlySpan<Box> boxes, Vector2 spot)
    {
        foreach (var box in boxes)
        {
            if (box.Contains(spot, 0))
            {
                return true;
            }
        }

        return false;
    }

    private int LabelRoutes(ReadOnlySpan<bool> isBlocked, Span<int> labels, int columns, int rows)
    {
        labels.Clear();
        var queue = _queue.AsSpan(0, labels.Length);
        int label = 0;
        int head = 0;
        int tail = 0;
        for (int start = 0; start < labels.Length; start++)
        {
            if (labels[start] != 0 || isBlocked[start])
                continue;

            labels[start] = ++label;
            queue[tail++] = start;
            while (head < tail)
            {
                int index = queue[head++];
                (int row, int column) = Math.DivRem(index, columns);
                foreach (var step in Occupancy.Steps)
                {
                    int nextColumn = column + step.Width;
                    int nextRow = row + step.Height;
                    int next = (nextRow * columns) + nextColumn;
                    if (nextColumn >= 0 && nextColumn < columns && nextRow >= 0 && nextRow < rows && labels[next] == 0 && !isBlocked[next])
                    {
                        labels[next] = label;
                        queue[tail++] = next;
                    }
                }
            }
        }

        return label;
    }

    private Span<bool> CopyWindow(Rectangle range)
    {
        int size = range.Width * range.Height;
        if (_window.Length < size)
        {
            _window = new bool[size];
            _windowAfter = new bool[size];
            _labels = new int[size];
            _labelsAfter = new int[size];
            _queue = new int[size];
            _joined = new int[size + 1];
            _isOnBorder = new bool[size + 1];
        }

        var window = _window.AsSpan(0, size);
        for (int row = 0; row < range.Height; row++)
        {
            _isBlocked.AsSpan(((range.Top + row) * _columns) + range.Left, range.Width).CopyTo(window.Slice(row * range.Width, range.Width));
        }

        return window;
    }

    private Rectangle GetRange(Box box, float margin)
    {
        int left = Math.Clamp((int)MathF.Floor((box.Center.X - box.Half.X - margin - _origin.X) / Step) - 1, 0, _columns);
        int top = Math.Clamp((int)MathF.Floor((box.Center.Y - box.Half.Y - margin - _origin.Y) / Step) - 1, 0, _rows);
        int right = Math.Clamp((int)MathF.Ceiling((box.Center.X + box.Half.X + margin - _origin.X) / Step) + 2, left, _columns);
        int bottom = Math.Clamp((int)MathF.Ceiling((box.Center.Y + box.Half.Y + margin - _origin.Y) / Step) + 2, top, _rows);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private Vector2 GetSpot(int column, int row) => _origin + new Vector2(column, row) * Step;

    private void FillBox(Span<bool> marks, int width, Point offset, Rectangle range, Box box)
    {
        for (int row = range.Top; row < range.Bottom; row++)
        {
            for (int column = range.Left; column < range.Right; column++)
            {
                if (box.Contains(GetSpot(column, row), 0))
                {
                    marks[((row - offset.Y) * width) + column - offset.X] = true;
                }
            }
        }
    }
}
