using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct WarehouseRoom(Pick Pick, Size Size, RoomType Type, RoomKind Kind, float Share, int Phase)
{
    public int Cells => Size.Width * Size.Height;
}
