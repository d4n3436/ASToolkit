using System.Drawing;

namespace ASToolkit.Generation.Model;

internal sealed class Room
{
    private int _minX = int.MaxValue;
    private int _minY = int.MaxValue;
    private int _maxX = int.MinValue;
    private int _maxY = int.MinValue;

    public Room(int id, RoomKind kind, RoomType type, int phase)
    {
        Id = id;
        Kind = kind;
        Type = type;
        Phase = phase;
    }

    public int Id { get; }

    public RoomKind Kind { get; set; }

    public RoomType Type { get; set; }

    public int Phase { get; set; }

    public RoomRole Role { get; set; }

    public float FightShare { get; set; }

    public HashSet<Point> Cells { get; } = [];

    public Rectangle Bounds => new(_minX, _minY, _maxX - _minX + 1, _maxY - _minY + 1);

    public void RemoveCell(Point cell)
    {
        if (!Cells.Remove(cell))
            return;

        (_minX, _minY, _maxX, _maxY) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        foreach (var other in Cells)
        {
            ExtendBounds(other);
        }
    }

    public void AddCell(Point cell)
    {
        Cells.Add(cell);
        ExtendBounds(cell);
    }

    private void ExtendBounds(Point cell)
    {
        _minX = Math.Min(_minX, cell.X);
        _minY = Math.Min(_minY, cell.Y);
        _maxX = Math.Max(_maxX, cell.X);
        _maxY = Math.Max(_maxY, cell.Y);
    }
}
