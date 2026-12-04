using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed partial class DoorStage
{
    private static bool IsBeside(GridEdge edge, Point cell) => edge.First == cell || edge.Second == cell;

    private void ReserveBreaker()
    {
        if (!_level.TryFindRoom(RoomRole.Key, out _) || !_isBlackout && !_doorways.Exists(doorway => doorway.Style == DoorStyle.Lock))
        {
            return;
        }

        var space = _level.BreakerSpace;
        int top = space.Top + 1;
        _level.BreakerWall = new GridEdge(EdgeAxis.U, new Point(space.Left, top + _rng.Next(space.Height - 2)));
        _breakerCell = _level.BreakerWall.Value.First;
    }
}
