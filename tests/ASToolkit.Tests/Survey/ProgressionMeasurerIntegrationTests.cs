using ASToolkit.Formats;
using ASToolkit.Analysis;
using ASToolkit.Analysis.Survey;
using Xunit;

namespace ASToolkit.Tests.Survey;

[Trait("Category", "Integration")]
public class ProgressionMeasurerIntegrationTests
{
    private static readonly Lazy<LevelLoader> Loader = new(() => new LevelLoader(ObjectTable.Load(Path.Combine(TestGameFolder.RequireFolder(), "objects.res"))));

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
    [InlineData(GameType.Campaign, 2, new[] { 5, 6 }, new[] { false, false })]
    [InlineData(GameType.Campaign, 3, new[] { 9, 29 }, new[] { false, false })]
    [InlineData(GameType.Campaign, 4, new[] { 12, 10, 6 }, new[] { false, false, true })]
    [InlineData(GameType.Campaign, 5, new[] { 22 }, new[] { false })]
    [InlineData(GameType.Campaign, 10, new[] { 7, 3, 19 }, new[] { false, false, true })]
    [InlineData(GameType.AddOn, 2, new[] { 3, 7, 16 }, new[] { false, false, false })]
    [InlineData(GameType.AddOn2, 4, new[] { 5, 3 }, new[] { false, false })]
    public void Measure_Original_SplitsTheLevelIntoItsStates(GameType type, int number, int[] rooms, bool[] returnPasses)
    {
        var progression = new ProgressionMeasurer(Load(new GameLevel(type, number))).Measure();

        Assert.Equal(rooms, progression.Phases.Select(phase => phase.Places.Count));
        Assert.Equal(returnPasses, progression.Phases.Select(phase => phase.IsReturnPass));
    }

    [Fact]
    public void Measure_Level04_ClosesTheDoorBehindTheBlackoutTrigger()
    {
        var progression = new ProgressionMeasurer(Load(new GameLevel(GameType.Campaign, 4))).Measure();

        Assert.Equal([new LevelSeal(SealKind.DoorsClose, 3, 3, 2, 1)], progression.Seals);
    }

    [Fact]
    public void Measure_Level10_BuildsRubbleBetweenTheFirstYardAndRoom5()
    {
        var progression = new ProgressionMeasurer(Load(new GameLevel(GameType.Campaign, 10))).Measure();

        Assert.Equal([new LevelSeal(SealKind.Rubble, 7, 6, 5, 1)], progression.Seals);
    }

    [Theory]
    [MemberData(nameof(OriginalLevels))]
    public void Measure_Original_PutsEveryWalkedPlaceInOnePhaseAndSealsOnlyLevels4And10(GameType type, int number)
    {
        var survey = Load(new GameLevel(type, number));
        var progression = new ProgressionMeasurer(survey).Measure();

        int[] phased = progression.Phases
            .SelectMany(phase => phase.Places)
            .ToArray();

        Assert.Equal(phased.Length, phased.Distinct().Count());
        Assert.Equal(DoorGraph.Create(survey).Rooms.Order(), phased.Order());
        Assert.All(progression.Phases, phase => Assert.Equal(phase.Entrance, phase.Path[0]));
        Assert.Equal(type == GameType.Campaign && number is 4 or 10, progression.Seals.Count > 0);
    }

    private static LevelSurvey Load(GameLevel level)
    {
        var loaded = Loader.Value.Load(TestGameFolder.RequireFolder(), level);
        Assert.NotNull(loaded);
        return loaded.Survey;
    }
}
