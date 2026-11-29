using ASToolkit.Formats;
using ASToolkit.Analysis.Survey;
using Xunit;

namespace ASToolkit.Tests.Survey;

[Trait("Category", "Integration")]
public class LevelSurveyorIntegrationTests
{
    private const int MinOpenPlanPlacePixels = 40000;
    private const int PlayableFloorPixels = 10_000_000;

    public static TheoryData<GameType, int> OriginalLevels()
    {
        var levels = new TheoryData<GameType, int>();
        for (int number = 1; number <= 10; number++)
        {
            levels.Add(GameType.Campaign, number);
        }

        for (int number = 1; number <= 5; number++)
        {
            levels.Add(GameType.AddOn, number);
            levels.Add(GameType.AddOn2, number);
        }

        return levels;
    }

    [Theory]
    [MemberData(nameof(OriginalLevels))]
    public void Survey_OriginalLevel_NumbersPlacesAndConnectsThem(GameType type, int number)
    {
        var survey = SurveyLevel(new GameLevel(type, number));

        Assert.NotEmpty(survey.Places);
        Assert.Equal(Enumerable.Range(1, survey.Places.Count), survey.Places.Select(place => place.Id));
        Assert.Equal(survey.Places.Count, survey.Places.Select(place => place.Id).Distinct().Count());
        Assert.All(survey.Connections, connection =>
        {
            Assert.InRange(connection.A, 1, survey.Places.Count);
            Assert.InRange(connection.B, 1, survey.Places.Count);
            Assert.NotEqual(connection.A, connection.B);
        });
        Assert.All(survey.Encounters, encounter => Assert.InRange(encounter.Place, 1, survey.Places.Count));
        Assert.Contains(survey.Landmarks, landmark => landmark.Kind == LandmarkKind.RouteEnd);
    }

    [Fact]
    public void Survey_BasementLevelWithDoors_SplitsRoomsAtDoorsAndDoorways()
    {
        var survey = SurveyLevel(new GameLevel(GameType.AddOn, 2));

        Assert.True(survey.Places.Count >= 20, $"{survey.Places.Count} places");
        Assert.Contains(survey.Connections, connection => connection.Kind == ConnectionKind.Doorway);
        Assert.Contains(survey.Connections, connection => connection.Kind == ConnectionKind.LockedDoor);
    }

    [Theory]
    [InlineData(GameType.Campaign, 6)]
    [InlineData(GameType.Campaign, 7)]
    [InlineData(GameType.Campaign, 8)]
    [InlineData(GameType.Campaign, 9)]
    [InlineData(GameType.Campaign, 10)]
    [InlineData(GameType.AddOn, 4)]
    [InlineData(GameType.AddOn, 5)]
    [InlineData(GameType.AddOn2, 4)]
    public void Survey_OpenPlanLevel_MergesPocketsIntoThePlaceTheyOpenOn(GameType type, int number)
    {
        var survey = SurveyLevel(new GameLevel(type, number));

        Assert.All(survey.Places, place => Assert.True(place.AreaPixels >= MinOpenPlanPlacePixels, $"place {place.Id} is {place.AreaPixels} px²"));
    }

    [Fact]
    public void Survey_AddOnLevelWithFloorBeyondTheWalls_LeavesThatFloorOut()
    {
        var survey = SurveyLevel(new GameLevel(GameType.AddOn2, 4));

        Assert.True(survey.Signature.FloorPixels < PlayableFloorPixels, $"{survey.Signature.FloorPixels} px²");
        Assert.Equal(8, survey.Places.Count);
    }

    private static LevelSurvey SurveyLevel(GameLevel level) => TestGameFolder.Originals.GetSurvey(level);
}
