using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Survey;
using Xunit;

namespace ASToolkit.Tests.Rooms;

[Trait("Category", "Integration")]
public class RoomAtlasIntegrationTests
{
    private const int ArenaBays = 10;

    public static TheoryData<GameType, int> OriginalLevels()
    {
        var levels = new TheoryData<GameType, int>();
        for (int number = 2; number <= 10; number++)
        {
            levels.Add(GameType.Campaign, number);
        }

        for (int number = 2; number <= 5; number++)
        {
            levels.Add(GameType.AddOn, number);
            levels.Add(GameType.AddOn2, number);
        }

        return levels;
    }

    [Theory]
    [MemberData(nameof(OriginalLevels))]
    public void Read_OriginalLevel_PlacesEveryTypeReadByEyeOnARoom(GameType type, int number)
    {
        var (atlas, _) = ReadLevel(new GameLevel(type, number));

        Assert.All(atlas.Rooms.Where(room => room.Type != room.ProposedType || room.Side is not null), room => Assert.True(room.IsRoom));
    }

    [Theory]
    [MemberData(nameof(OriginalLevels))]
    public void Read_OriginalLevel_ReadsEveryRoomIntoOneArea(GameType type, int number)
    {
        var (atlas, survey) = ReadLevel(new GameLevel(type, number));

        int[] read = atlas.Areas
            .SelectMany(area => area.Places)
            .ToArray();

        Assert.Equal(read.Length, read.Distinct().Count());
        Assert.Empty(survey.Places.Where(place => place.Zone != GateZone.Secret).Select(place => place.Id).Except(read));
        Assert.All(atlas.Areas, area => Assert.NotEmpty(area.Places));
    }

    [Fact]
    public void Read_ArenaLevel_TypesItsBaysAsArenas()
    {
        var (atlas, _) = ReadLevel(new GameLevel(GameType.Campaign, 10));

        Assert.Equal(ArenaBays, atlas.Rooms.Count(room => room.Type == RoomType.Arena));
    }

    [Theory]
    [InlineData(GameType.AddOn, 4)]
    [InlineData(GameType.AddOn2, 5)]
    public void Read_BasementWallsOnMilitaryBaseFloor_HasTheConcreteFloorSet(GameType type, int number)
    {
        var (_, survey) = ReadLevel(new GameLevel(type, number));

        Assert.Equal(WallSet.Basement, survey.WallSet);
        Assert.Equal(WallSet.Concrete, survey.FloorSet);
    }

    private static (RoomAtlas Atlas, LevelSurvey Survey) ReadLevel(GameLevel level)
    {
        var reference = TestGameFolder.Originals.GetLevel(level);
        return (reference.Atlas, reference.Survey);
    }
}
