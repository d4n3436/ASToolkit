using ASToolkit.Generation.Buildings;
using ASToolkit.Generation.Mission;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis;
using ASToolkit.Analysis.Survey;
using Xunit;

namespace ASToolkit.Tests.Generation;

[Trait("Category", "Integration")]
public class BuildingBuilderIntegrationTests
{
    private const int Seeds = 20;

    private static readonly Lazy<OriginalLevels> References = new(() => TestGameFolder.Originals);

    private static BuildingPlan[] BuildSeeds(BuildingRequest request)
    {
        var buildings = new BuildingPlan[Seeds];
        Parallel.For(1, Seeds + 1, seed => buildings[seed - 1] = new BuildingBuilder(new Random(seed)).Build(request));
        return buildings;
    }

    // Counts the closets more than twice the level's median closet, which are the walled rooms entered through a jammed door beside a breakable wall
    private static int CountWalledRooms(LoadedLevel level)
    {
        int[] closets = level.Atlas.Rooms
            .Where(room => room.Type == Analysis.Rooms.RoomType.Closet)
            .Select(room => room.Place.Cells.Count)
            .Order()
            .ToArray();

        return closets.Length == 0 ? 0 : closets.Count(cells => cells > 2 * closets[closets.Length / 2]);
    }

    public static TheoryData<string> Originals { get; } = new(OriginalLevels.CampaignLevels.Where(level => level != 10).Select(OriginalLevels.GetCampaignName).Where(name => OriginalLevels.GetBuilding(name) != Building.Grounds));

    [Theory]
    [MemberData(nameof(Originals))]
    public void Build_OriginalsProgram_KeepsTheBuildingsGuarantees(string level)
    {
        var original = References.Value.GetLevel(level);
        var kind = OriginalLevels.GetBuilding(level);
        var keys = new ProgressionMeasurer(original.Survey).Measure().Keys.Select(key => key.Kind).ToHashSet();
        var request = new BuildingRequest
        {
            Building = kind,
            Level = int.Parse(Path.GetFileNameWithoutExtension(level)[6..]),
            Gate = keys.Contains(LandmarkKind.Generator) ? LevelStyle.Fenced
                : keys.Contains(LandmarkKind.BlackoutTrigger) ? LevelStyle.Blackout
                : keys.Contains(LandmarkKind.Breaker) ? LevelStyle.LockedDoors
                : LevelStyle.Ungated,
            Rooms = original.Atlas.Rooms.Count(room => room.Type is not (Analysis.Rooms.RoomType.Hall or Analysis.Rooms.RoomType.Passage or Analysis.Rooms.RoomType.Closet)) + CountWalledRooms(original),
            IsIntro = level is "Level_02.map",
            HasSites = false,
            SecretClosets = original.Survey.Places.Count(place => place.Kind == PlaceKind.SecretCloset),
            SpawnClosets = original.Survey.Places.Count(place => place.Kind == PlaceKind.SpawnCloset),
            FloorPixels = original.Survey.Places.Sum(place => place.AreaPixels),
            WarehouseKind = level is "Level_06.map" or "Level_07.map" ? WarehouseKind.Compact : WarehouseKind.Large
        };

        var buildings = BuildSeeds(request);
        for (int seed = 1; seed <= Seeds; seed++)
        {
            AssertGuarantees(buildings[seed - 1], request, $"{level} seed {seed}");
            var doors = new DoorStage().Choose(buildings[seed - 1]);
            var broken = DoorGuarantees.Check(buildings[seed - 1], doors);
            Assert.True(broken.Count == 0, $"{level} seed {seed}: {string.Join(", ", broken)}");
            var inconsistent = BuildingChecks.Find(buildings[seed - 1]);
            Assert.True(inconsistent.Count == 0, $"{level} seed {seed}: {string.Join(", ", inconsistent)}");
            Assert.DoesNotContain(BuildingFault.LockSourceOffPath, doors.Faults.Keys);
            Assert.DoesNotContain(BuildingFault.DarkRoomPastBreaker, doors.Faults.Keys);
        }
    }

    [Fact]
    public void Build_SameSeed_BuildsTheSameBuilding()
    {
        var request = new BuildingRequest
        {
            Building = Building.UndergroundLab, Gate = LevelStyle.LockedDoors, Rooms = 20, IsIntro = false, HasSites = false, SecretClosets = 3,
            SpawnClosets = 2
        };

        var first = new BuildingBuilder(new Random(7)).Build(request);
        var second = new BuildingBuilder(new Random(7)).Build(request);

        Assert.Equal(first.Rooms.SelectMany(room => room.Rects), second.Rooms.SelectMany(room => room.Rects));
        Assert.Equal(first.Contacts, second.Contacts);
    }

    private static void AssertGuarantees(BuildingPlan building, BuildingRequest request, string name)
    {
        var owner = new Dictionary<Cell, int>();
        foreach (var room in building.Rooms)
        {
            foreach (var cell in room.Rects.SelectMany(rect => rect.Units))
            {
                Assert.True(owner.TryAdd(cell, room.Id) || owner[cell] == room.Id, $"{name}: rooms {owner.GetValueOrDefault(cell)} and {room.Id} overlap at {cell}");
            }
        }

        var walkable = building.Rooms.Where(room => room.Kind is BuildingRoomKind.Hall or BuildingRoomKind.Room).Select(room => room.Id).ToHashSet();
        var neighbors = building.Contacts
            .SelectMany(pair => new[] { (pair.A, pair.B), (pair.B, pair.A) })
            .ToLookup(pair => pair.Item1, pair => pair.Item2);

        var reached = new HashSet<int> { building.Start };
        var stack = new Stack<int>([building.Start]);
        while (stack.Count > 0)
        {
            foreach (int next in neighbors[stack.Pop()])
            {
                if (reached.Add(next))
                {
                    stack.Push(next);
                }
            }
        }

        Assert.True(walkable.SetEquals(reached), $"{name}: rooms {string.Join(", ", walkable.Except(reached))} out of reach of the start");
        int regular = building.Rooms.Count(room => room.Kind == BuildingRoomKind.Room && room.Type != Analysis.Rooms.RoomType.Passage);
        Assert.True(regular >= request.Rooms * 0.7, $"{name}: {regular} rooms built of {request.Rooms}");
        foreach (var room in building.Rooms.Where(room => room.Kind is BuildingRoomKind.SecretCloset or BuildingRoomKind.SpawnCloset or BuildingRoomKind.SecretRoom))
        {
            Assert.NotNull(room.Host);
            var host = building.Rooms[room.Host.Value];
            Assert.True(room.Rects.Any(rect => host.Rects.Any(other => rect.GetSharedEdges(other).Length > 0)), $"{name}: side room {room.Id} off its host's wall");
        }

        foreach ((int from, int to) in building.Locks)
        {
            Assert.True(building.Rooms[to].Phase > building.Rooms[from].Phase, $"{name}: lock {from}-{to} not into a later phase");
        }

        Assert.All(building.Keys, key => Assert.True(walkable.Contains(key), $"{name}: key {key} is no walkable room"));
        switch (request.Gate)
        {
            case LevelStyle.LockedDoors or LevelStyle.Fenced:
                Assert.Single(building.Keys);
                Assert.Equal(0, building.Rooms[building.Keys[0]].Phase);
                Assert.NotNull(building.GateRoom);
                Assert.NotEmpty(building.Locks);
                break;
            case LevelStyle.Blackout:
                Assert.Single(building.Keys);
                Assert.NotNull(building.Trigger);
                Assert.Equal(1, building.Rooms[building.Trigger.Value].Phase);
                Assert.Equal(1, building.Rooms[building.Keys[0]].Phase);
                break;
        }
    }
}
