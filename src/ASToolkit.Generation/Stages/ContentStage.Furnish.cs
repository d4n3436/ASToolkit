using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Furnishing;
using ASToolkit.Generation.Model;
using SceneRequest = ASToolkit.Generation.Furnishing.SceneRequest;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    private const float HallRatio = 2.5f;
    private const float BlastReach = 500;

    private int _furnished;

    private LevelFurnisher CreateFurnisher()
    {
        var wallSet = _brief.WallSet;
        bool rubble = _structure.Grid.IsBasement && _rng.NextSingle() < Grammar.RubbleShare;
        return new LevelFurnisher(FurnitureGrammar.For(wallSet), _objects, new Random(_rng.Next()), _structure.Grid, _occupancy, wallSet, _model.GetWallClearance(wallSet), rubble);
    }

    private void StandWarehouseSites(LevelFurnisher furnisher)
    {
        var rooms = GetFurnishedRooms()
            .Select(room => room with { IsDressed = false })
            .ToArray();

        furnisher.StandScenes(rooms, _planned.Select(site => new SceneRequest(site.Room.Id, KnownObject.DynamiteSite, null, default, site.Fallbacks)).ToArray());
        foreach (var piece in WriteFurnished(furnisher))
        {
            if (piece.Id == KnownObject.DynamiteSite)
            {
                var world = _structure.Grid.ToWorld(piece.Point.ToVector2());
                _sites.Add(new StoodSite(world, _level[_structure.Cells.GetValueOrDefault(_structure.Grid.GetCell(world), _flow.Start)]));
            }
        }

        if (_sites.Count < _brief.DynamiteSites)
        {
            StandFloorSites(_planned.Take(_brief.DynamiteSites - _sites.Count));
        }
    }

    private void FurnishLevel(LevelFurnisher furnisher)
    {
        furnisher.FurnishRooms(GetFurnishedRooms(), GetSceneRequests());
        WriteFurnished(furnisher);
    }

    private ReadOnlySpan<Decor> WriteFurnished(LevelFurnisher furnisher)
    {
        var added = furnisher.Furnished.Skip(_furnished).ToArray();
        foreach (var piece in added)
        {
            _structure.Writer.Add(piece.Id, _structure.Grid.ToWorld(piece.Point.ToVector2()), piece.Z, piece.Direction, false, piece.Payload.Length == 0 ? null : piece.Payload);
        }

        _furnished = furnisher.Furnished.Count;
        _occupancy.Taken.UnionWith(furnisher.Blocked);
        return added;
    }

    private FurnishedRoom[] GetFurnishedRooms()
    {
        var floor = _structure.Cells.Keys.ToHashSet();
        return _level.Rooms
            .Where(room => _roomCells.ContainsKey(room.Id))
            .Select(room =>
        {
            var cells = _roomCells[room.Id];
            int width = cells.Max(cell => cell.X) - cells.Min(cell => cell.X) + 1, length = cells.Max(cell => cell.Y) - cells.Min(cell => cell.Y) + 1;
            return new FurnishedRoom(room.Id, cells, floor, room.Type, room.Kind == RoomKind.Hall, Math.Max(width, length) >= HallRatio * Math.Min(width, length),
                room.Kind == RoomKind.Room && room.Type != RoomType.Passage && (room.Role & RoomRole.Closet) == 0);
        })
            .ToArray();
    }

    private List<SceneRequest> GetSceneRequests()
    {
        var requests = new List<SceneRequest>();
        var key = FindRoom(RoomRole.Key);
        if (_level.Doors.Any(door => door.Style == DoorStyle.Fence) && key is not null)
        {
            var rooms = _level.Rooms.Where(room => room.Role.HasFlag(RoomRole.GateRoom) && _roomCells.ContainsKey(room.Id)).ToArray();
            rooms = rooms.Length > 0 ? rooms : [key];
            requests.AddRange(Enumerable.Range(0, Math.Max(rooms.Length, (int)MathF.Round(rooms.Length * _model.Encounters.GeneratorsPerRoom))).Select(index => new SceneRequest(rooms[index % rooms.Length].Id, KnownObject.Generator, null, default, [])));
        }

        if (!_structure.Grid.IsBasement)
        {
            var big = _level.Rooms.Where(room => room.Kind == RoomKind.Room && room.Type != RoomType.Passage && (room.Role & RoomRole.Closet) == 0 && _roomCells.TryGetValue(room.Id, out var cells) && cells.Length >= Grammar.RackCells).ToArray();
            _rng.Shuffle(big);
            requests.AddRange(big.Take(Grammar.Racks[_rng.Next(Grammar.Racks.Length)]).Select(room => new SceneRequest(room.Id, KnownObject.Missile, null, default, [])));
        }

        if (_breaker is not null && _breaker.Value.Room >= 0)
        {
            requests.Add(new SceneRequest(_breaker.Value.Room, KnownObject.BreakerOff, _breaker.Value.Point, default, []));
        }

        if (_cannon is not null)
        {
            requests.Add(new SceneRequest(_cannonHall, KnownObject.MountedCannon, _cannon.Value, _cannonDirection, []));
        }

        return requests;
    }

    private void StackEndlessGenerators()
    {
        if (_structure.Grid.IsBasement)
        {
            return;
        }

        int generators = Budget.EndlessGenerators;
        var pads = _structure.Writer.Sprites
            .Where(sprite => sprite.Id == KnownObject.TeleportPad)
            .Select(sprite => sprite.Position.AsVector2())
            .ToArray();

        foreach (var site in _sites.Select(site => site.Point).ToArray())
        {
            var near = pads.Where(candidate => Vector2.Distance(candidate, site) < BlastReach - Grammar.GeneratorRise[1]).ToArray();
            if (generators <= 0 || near.Length == 0)
            {
                continue;
            }

            var pad = near.MinBy(other => Vector2.Distance(other, site));
            for (int count = Math.Min(generators, _rng.Next(Grammar.GeneratorBatch[0], Grammar.GeneratorBatch[1] + 1)); count > 0; count--, generators--)
            {
                float rise = Grammar.GeneratorRise[0] + _rng.NextSingle() * (Grammar.GeneratorRise[1] - Grammar.GeneratorRise[0]);
                var id = Grammar.DrawEndlessGenerator(_rng, _brief.Level, new HashSet<KnownObject>());
                _structure.Writer.Add(id, new Vector2(pad.X + Grammar.GeneratorJitter * (2 * _rng.NextSingle() - 1), pad.Y - rise), 0, default, false, new byte[8], Army.Monsters);
            }
        }
    }
}
