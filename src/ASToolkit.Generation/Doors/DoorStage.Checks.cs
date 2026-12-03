using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Doors;

internal sealed partial class DoorStage
{
    private void VerifyDoors()
    {
        _level.TryFindRoom(RoomRole.Start, out int start);
        int last = _level.Rooms.Max(room => room.Phase);
        int keyPhase = _level.TryFindRoom(RoomRole.Key, out int key) ? _level[key].Phase : last;
        for (int state = 0; state <= last; state++)
        {
            var reached = Level.MeasureHops([start], GetOpenDoors(state));
            foreach (var room in _level.Rooms.Where(room => !IsSide(room.Id) || state == last))
            {
                if ((state == last || room.Phase <= (state == 0 ? keyPhase : state)) && !reached.ContainsKey(room.Id))
                {
                    _level.Fail($"The room {room.Id} can't be reached in state {state}.");
                    return;
                }

                if (state == 0 && room.Phase > keyPhase && reached.ContainsKey(room.Id))
                {
                    _level.Fail($"The room {room.Id} can be reached before the key.");
                    return;
                }
            }
        }
    }

    private IEnumerable<RoomPair> GetOpenDoors(int state) => _level.Doors
        .Where(door => door.Style is DoorStyle.Door or DoorStyle.Arch or DoorStyle.SecretWall or DoorStyle.SpawnWall
            || (door.Style is DoorStyle.Lock or DoorStyle.Fence && state >= 1 && Math.Max(_level[door.A].Phase, _level[door.B].Phase) <= state))
        .Select(door => new RoomPair(door.A, door.B));
}
