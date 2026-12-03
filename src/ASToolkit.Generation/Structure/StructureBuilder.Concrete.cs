using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Structure;

internal sealed partial class StructureBuilder
{
    private const int FloorStepX = 80;
    private const int FloorStepY = 56;

    private void BuildConcrete()
    {
        var arches = _visible.Where(edge => _shown[edge] == EdgeKind.Doorway).ToHashSet();
        foreach (var edge in _visible)
        {
            Vector2 position;
            KnownObject id;
            Angle direction;
            if (edge.IsSlash && IsEven(edge.At.X))
            {
                position = _grid.ToWorld(new Vector2(edge.At.X + 1, edge.At.Y));
                id = KnownObject.MilitaryBaseWallSlash;
                direction = 128;
            }
            else if (!edge.IsSlash && IsEven(edge.At.Y))
            {
                position = _grid.ToWorld(new Vector2(edge.At.X, edge.At.Y + 1));
                id = KnownObject.MilitaryBaseWallBack;
                direction = 0;
            }
            else
            {
                continue;
            }

            if (arches.Contains(edge) || arches.Contains(edge.MoveAlong(1)))
            {
                if (arches.Contains(edge) && arches.Contains(edge.MoveAlong(1)) && !arches.Contains(edge.MoveAlong(-1)) && !arches.Contains(edge.MoveAlong(2)) && _rng.NextSingle() < FramedShare)
                {
                    _map.Add(KnownObject.FenceEmitter, position, 0, direction);
                }
            }
            else if (_fakeDoors.ContainsKey(edge))
            {
                _map.Add(KnownObject.MilitaryBaseDoorWall, position, 0, direction);
            }
            else
            {
                _map.Add(id, position, 0, ConcreteWallDirs[_rng.Next(ConcreteWallDirs.Length)]);
            }
        }

        foreach (var post in FindPosts().Where(post => IsEven(post.X) && IsEven(post.Y)))
        {
            _map.Add(KnownObject.MilitaryBaseCorner, _grid.ToWorld(new Vector2(post.X, post.Y - 1)), 0, CornerDirs[_rng.Next(CornerDirs.Length)]);
        }

        var centers = _cells.Keys.Select(_grid.GetCenter).ToArray();
        var near = GetCellsWithin(_cells.Keys, FloorReach);
        int firstColumn = (int)MathF.Floor((centers.Min(center => center.X) - 2 * FloorStepX) / FloorStepX);
        int lastColumn = (int)MathF.Floor((centers.Max(center => center.X) + 2 * FloorStepX) / FloorStepX);
        int firstRow = (int)MathF.Floor((centers.Min(center => center.Y) - 2 * FloorStepY) / FloorStepY);
        int lastRow = (int)MathF.Floor((centers.Max(center => center.Y) + 2 * FloorStepY) / FloorStepY);
        for (int column = firstColumn; column <= lastColumn; column++)
        {
            for (int row = firstRow; row <= lastRow; row++)
            {
                var spot = new Vector2(FloorStepX * column, FloorStepY * row);
                if (((column + row) & 1) == 0 && near.ContainsKey(_grid.GetCell(spot)))
                {
                    _map.Add(KnownObject.MilitaryBaseFloor, spot, 0, _rng.NextAngle());
                }
            }
        }
    }

    private void BuildFences()
    {
        foreach (var door in _level.Doors.Where(door => door.Style == DoorStyle.Fence))
        {
            var position = door.Origin.IsSlash ? _grid.ToWorld(new Vector2(door.Origin.At.X + 1, door.Origin.At.Y)) : _grid.ToWorld(new Vector2(door.Origin.At.X, door.Origin.At.Y + 1));
            var direction = door.Origin.IsSlash ? Angle.South : Angle.North;
            _map.Add(KnownObject.FenceEmitter, position, 0, direction);
            _map.Add(KnownObject.Fence, position - new Vector2(0, 14), 0, direction);
        }
    }
}
