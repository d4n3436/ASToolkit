using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    private void BuildBasement()
    {
        var floor = GetCellsWithin(_cells.Keys, FloorReach).Keys
            .Where(cell => !IsPillarCell(cell))
            .OrderBy(cell => cell.X)
            .ThenBy(cell => cell.Y);

        AddTiles(KnownObject.BasementFloor, 0, floor.Select(_grid.GetCenter));
        var skip = _fakeDoors
            .Where(pair => pair.Value)
            .Select(pair => pair.Key.MoveAlong(-1))
            .ToHashSet();

        foreach ((var piece, bool isDouble) in GetArchPieces())
        {
            var position = _grid.GetPiecePosition(piece);
            _map.Add(isDouble ? KnownObject.DoubleDoorWall : KnownObject.SmallDoorWall, position, 0, piece.IsSlash ? Angle.North : Angle.South);
            AddDoor(isDouble ? KnownObject.DoubleDoorFrame : KnownObject.SmallDoorFrame, position, isDouble ? RaisedDoubleDoorZ : RaisedSmallDoorZ, piece.IsSlash);
        }

        LayWalls(skip);
        foreach (var edge in _hidden.Where(edge => _edges[edge] == EdgeKind.Wall))
        {
            _map.Add(edge.IsSlash ? KnownObject.BasementWallSlash : KnownObject.BasementWallBack, _grid.GetPiecePosition(edge), SunkenWallZ, BasementWallDirs[_rng.Next(BasementWallDirs.Length)]);
        }
    }

    private void LayWalls(HashSet<GridEdge> skip)
    {
        foreach (var edge in _visible)
        {
            var kind = _shown[edge];
            var position = _grid.GetPiecePosition(edge);
            var direction = edge.IsSlash ? Angle.North : Angle.South;
            if (kind is EdgeKind.DoubleDoorEnd or EdgeKind.Doorway || skip.Contains(edge))
            {
                continue;
            }

            switch (kind)
            {
                case EdgeKind.DoubleDoor:
                    _map.Add(_finish.DoubleDoorWall, position, _z, direction);
                    AddDoor(KnownObject.DoubleDoor, position, _z, edge.IsSlash);
                    break;
                case EdgeKind.Door:
                    _map.Add(_finish.SmallDoorWall, position, _z, direction);
                    AddDoor(KnownObject.SmallDoor, position, _z, edge.IsSlash);
                    break;
                case EdgeKind.SecretWall:
                    _map.Add(_finish.Breakable, position, _z, direction);
                    ShadeCloset(edge);
                    break;
                case EdgeKind.SpawnWall:
                    SpawnWalls[edge] = edge.IsSlash ? _map.Add(KnownObject.SpawnWallSlash, position, _z) : _map.Add(KnownObject.SpawnWallBack, position, _z, 64);
                    ShadeCloset(edge);
                    break;
                case EdgeKind.ShutDoor:
                    _map.Add(_finish.SmallDoorWall, position, _z, direction);
                    AddDoor(KnownObject.SmallDoorFrame, position, _z, edge.IsSlash);
                    break;
                default:
                    if (_fakeDoors.ContainsKey(edge) && _finish.DoorLeaf is not null)
                    {
                        _map.Add(_finish.SmallDoorWall, position, _z, edge.IsSlash ? Angle.North : Angle.East);
                        _map.Add(_finish.DoorLeaf.Value, edge.IsSlash ? _grid.ToWorld(new Vector2(edge.At.X + 0.25f, edge.At.Y + 0.32f)) : _grid.ToWorld(new Vector2(edge.At.X - 0.32f, edge.At.Y + 0.72f)), _z,
                            edge.IsSlash ? Angle.East : Angle.North);
                    }
                    else if (_fakeDoors.TryGetValue(edge, out bool isDouble))
                    {
                        _map.Add(isDouble ? _finish.DoubleDoorWall : _finish.SmallDoorWall, position, _z, direction);
                        float lift = _rng.NextSingle() < StuckDoorChance ? -_rng.NextInclusive(StuckDoorZ) : 0;
                        AddDoor(isDouble ? KnownObject.DoubleDoorFrame : KnownObject.SmallDoorFrame, position, _z + lift, edge.IsSlash);
                    }
                    else if (_holes.Contains(edge))
                    {
                        _map.Add(_rng.NextSingle() < BigHoleShare ? KnownObject.BigMonsterHole : KnownObject.SmallMonsterHole, position, 0, direction);
                        for (int piece = _rng.NextSingle() < HoleRubbleShare ? _rng.NextInclusive(HoleRubble) : 0; piece > 0; piece--)
                        {
                            _map.Add(KnownObject.RockDebris, position + new Vector2(_rng.NextSingle() * 2 - 1, _rng.NextSingle() * 2 - 1) * RubbleSpread, RubbleZ, _rng.NextAngle(), false);
                        }
                    }
                    else
                    {
                        _map.Add(edge.IsSlash ? _finish.Slash : _finish.Back, position, _z, BasementWallDirs[_rng.Next(BasementWallDirs.Length)]);
                    }

                    break;
            }
        }

        foreach (var post in FindPosts())
        {
            _map.Add(_finish.Beam, _grid.ToWorld(post.ToVector2() + new Vector2(0.25f)), _z, BeamDirs[_rng.Next(BeamDirs.Length)]);
        }
    }

    private void AddDoor(KnownObject door, Vector2 position, float z, bool isSlash)
    {
        bool isDouble = door is KnownObject.DoubleDoor or KnownObject.DoubleDoorFrame;
        bool isWorking = door is KnownObject.SmallDoor or KnownObject.DoubleDoor;
        bool isFrame = !isWorking;
        _map.Add(door, position, z, isSlash ? Angle.North : door == KnownObject.DoubleDoor || isFrame && _finish.IsYard ? Angle.East : Angle.South);
        var keypad = (_finish.IsYard && isFrame ? YardKeypads : Keypads)[door][isSlash ? 0 : 1];
        if (isWorking || _rng.NextSingle() < BrokenKeypadShares[door])
        {
            _map.Add(isWorking ? _isLocked ? KnownObject.KeypadOff : KnownObject.KeypadOn : KnownObject.BrokenKeypad, position + keypad.Offset, keypad.Z, keypad.Direction);
        }

        var fixture = DoorFixtures[isDouble ? KnownObject.DoubleDoorWall : KnownObject.SmallDoorWall];
        var spot = isSlash ? fixture.Slash : fixture.Back;
        if (_rng.NextSingle() < fixture.Share && _cells.ContainsKey(_grid.GetCell(position + spot.Offset)) && IsDropKept(fixture.Id, position + spot.Offset))
        {
            _map.Add(fixture.Id, position + spot.Offset, spot.Z, spot.Direction);
        }
    }

    private void ShadeCloset(GridEdge edge)
    {
        float side = _closets.Contains(edge.First) ? -1 : 1;
        for (int shadow = _rng.NextSingle() < ClosetShadowShare ? _rng.NextInclusive(ClosetShadows) : 0; shadow > 0; shadow--)
        {
            float depth = side * (0.05f + _rng.NextSingle() * ClosetShadowDepth);
            float along = _rng.NextSingle();
            var position = edge.IsSlash ? _grid.ToWorld(new Vector2(edge.At.X + along, edge.At.Y + depth)) : _grid.ToWorld(new Vector2(edge.At.X + depth, edge.At.Y + along));
            _map.Add(KnownObject.EmbeddedShadow, position, isUnique: false);
        }
    }

    private IEnumerable<ArchPiece> GetArchPieces()
    {
        var arches = _visible
            .Where(edge => _shown[edge] == EdgeKind.Doorway)
            .OrderBy(edge => edge.Axis)
            .ThenBy(edge => edge.Line)
            .ThenBy(edge => edge.Along)
            .ToArray();

        int runStart = 0;
        for (int i = 1; i <= arches.Length; i++)
        {
            if (i < arches.Length && arches[i].Axis == arches[i - 1].Axis && arches[i].Line == arches[i - 1].Line && arches[i].Along == arches[i - 1].Along + 1)
            {
                continue;
            }

            for (int piece = runStart; piece < i; piece += 2)
            {
                yield return piece + 1 < i ? new ArchPiece(arches[piece + 1], true) : new ArchPiece(arches[piece], false);
            }

            runStart = i;
        }
    }

    private bool IsDropKept(KnownObject id, Vector2 point) =>
        DropClearance is null || !DropClearance.TryGetDrop(id, out float drop, out float side) || new Walls(_grid, Edges).MeasureDrop(point, side, drop) >= drop;
}
