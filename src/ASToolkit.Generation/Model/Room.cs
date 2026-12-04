using System.Drawing;

namespace ASToolkit.Generation.Model;

internal sealed class Room
{
    public Room(int id, RoomKind kind, RoomType type, int phase)
    {
        Id = id;
        Kind = kind;
        Type = type;
        Phase = phase;
    }

    public int Id { get; }

    public RoomKind Kind { get; }

    public RoomType Type { get; }

    public int Phase { get; }

    public RoomRole Role { get; set; }

    public float FightShare { get; set; }

    public HashSet<Point> Cells { get; } = [];

    public Rectangle Bounds => Rectangle.FromLTRB(Cells.Min(cell => cell.X), Cells.Min(cell => cell.Y), Cells.Max(cell => cell.X) + 1, Cells.Max(cell => cell.Y) + 1);
}
