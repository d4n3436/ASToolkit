using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Buildings;

internal sealed class DrawnArea
{
    public DrawnArea(HashSet<Cell> cells, RoomType type, int phase)
    {
        Cells = cells;
        Outline = cells.GetFilled();
        Type = type;
        Phase = phase;
    }

    public HashSet<Cell> Cells { get; }

    public HashSet<Cell> Outline { get; }

    public RoomType Type { get; }

    public int Phase { get; }

    public List<ShapeDoor> Doors { get; } = [];

    public DoorSides HostSide { get; set; }
}
