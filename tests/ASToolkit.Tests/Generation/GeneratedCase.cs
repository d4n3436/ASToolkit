using System.Drawing;
using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Style;

namespace ASToolkit.Tests.Generation;

internal sealed class GeneratedCase
{
    private Dictionary<Point, int> _owners = [];

    public required string Style { get; init; }

    public required int Seed { get; init; }

    public required int Number { get; init; }

    public required LevelBrief Brief { get; init; }

    public required PipelineLevel Level { get; init; }

    public required RouteAnalysis? Analysis { get; init; }

    public required StyleModel Model { get; init; }

    public required ObjectTable Objects { get; init; }

    public WalkFaults WalkFaults { get; set; }

    public string Name => $"{Style} seed {Seed} level {Number}";

    public bool IsInterior => Level.Building != Building.Grounds;

    public bool IsWalked => Seed <= GeneratedLevels.WalkedSeeds;

    public Level Rooms => Level.Model;

    public WallGrid WallGrid => Level.WallGrid!;

    public Dictionary<Point, int> Owners
    {
        get
        {
            if (_owners.Count == 0)
            {
                _owners = Rooms.ExpandCells();
            }

            return _owners;
        }
    }


    public int GetRoom(float x, float y) => Owners.GetValueOrDefault(Rooms.Grid.GetCell(new Vector2(x, y)), -1);

    public int GetRoom(Vector2 position) => GetRoom(position.X, position.Y);

    public int GetRoom(Vector3 position) => GetRoom(position.X, position.Y);

    public int GetRoom(PointF position) => GetRoom(position.X, position.Y);

    public bool HoldsFights(Room room) =>
        room.Kind != RoomKind.Joint && (room.Role & (RoomRole.Closet | RoomRole.Secret | RoomRole.Start)) == 0
        && (!Rooms.Rooms.Any(other => other.Role.HasFlag(RoomRole.SecondWing)) || room.Role.HasFlag(RoomRole.SecondWing));
}
