using System.Drawing;
using System.Numerics;
using ASToolkit.Core;

namespace ASToolkit.Generation.Model;

internal readonly record struct Grid(bool IsBasement, Vector2 Origin)
{
    private const float FloorMargin = 500;

    public static Grid Basement => new(true, default);

    public static Grid Concrete => new(false, default);

    public int UnitCells => IsBasement ? 1 : 2;

    public float UnitPixels => 2 * Step.X * Step.Y * UnitCells * UnitCells;

    public Vector2 Step => IsBasement ? new Vector2(40, 28) : new Vector2(45, 32);

    public float CellSide => Step.Length();

    public Vector2 ToWorld(Vector2 position) => new(Origin.X + Step.X * (position.X + position.Y), Origin.Y + Step.Y * (position.Y - position.X));

    public Vector2 ToWorld(Point vertex) => ToWorld(vertex.ToVector2());

    public Vector2 ToGrid(Vector2 position)
    {
        float p = (position.X - Origin.X) / Step.X;
        float q = (position.Y - Origin.Y) / Step.Y;
        return new Vector2((p - q) / 2, (p + q) / 2);
    }

    public Vector2 GetCenter(Point cell) => ToWorld(cell.ToVector2() + new Vector2(0.5f));

    public Point GetCell(Vector2 position)
    {
        var at = ToGrid(position);

        return new Point((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
    }

    public Vector2 GetPiecePosition(GridEdge edge) => edge.IsSlash ? ToWorld(edge.At.ToVector2() + new Vector2(0.25f)) : ToWorld(new Vector2(edge.At.X - 0.25f, edge.At.Y + 0.75f));

    public Vector2 GetEdgeCenter(GridEdge edge) => edge.IsSlash ? ToWorld(new Vector2(edge.At.X + 0.5f, edge.At.Y)) : ToWorld(new Vector2(edge.At.X, edge.At.Y + 0.5f));

    public Grid PlaceOrigin(IEnumerable<Point> cells)
    {
        var probe = this with { Origin = default };
        var step = Step;
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        foreach (var cell in cells)
        {
            var world = probe.ToWorld(cell);
            minX = MathF.Min(minX, world.X);
            minY = MathF.Min(minY, world.Y);
        }

        float x = -minX + FloorMargin;
        float y = -minY + FloorMargin;
        if (IsBasement)
        {
            x = step.X * MathF.Ceiling(x / step.X);
            y = step.Y * MathF.Ceiling(y / step.Y);
            if (((long)MathF.Floor((x + step.X) / step.X) + (long)MathF.Floor(y / step.Y)) % 2 == 0)
            {
                y += step.Y;
            }
        }

        return this with { Origin = new Vector2(x, y) };
    }
}
