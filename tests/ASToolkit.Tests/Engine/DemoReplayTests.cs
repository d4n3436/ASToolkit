using System.Text;
using ASToolkit.Bot;
using ASToolkit.Engine;
using ASToolkit.Engine.IO;
using ASToolkit.Formats;
using Xunit;

namespace ASToolkit.Tests.Engine;

public class DemoReplayTests
{
    private const int ClockReadsBeforeTheLoad = 2;
    private const int ClockReadsBeforeTheLoadBar = 1;

    [Theory]
    [InlineData("addon2-level1-walk")]
    [InlineData("level02-walk")]
    [InlineData("level03-walk")]
    public void DemoTact_RecordedWalk_MatchesTheGameExactly(string fixture)
    {
        var samples = FixtureReader.Read<WalkSample[]>(fixture + ".json");
        var points = Replay(LoadDemo(fixture), LoadDemo(fixture, isRequested: false));
        var stateBeforeFrame = new Dictionary<int, ReplayPoint>();
        for (int i = 1; i < points.Count; i++)
        {
            stateBeforeFrame.Add(points[i].Time, points[i - 1]);
        }

        int compared = 0;
        foreach (var sample in samples)
        {
            if (!stateBeforeFrame.TryGetValue(sample.Time, out var state))
                continue;

            Assert.Equal(sample.X, state.Position.X, 0f);
            Assert.Equal(sample.Y, state.Position.Y, 0f);
            Assert.Equal(sample.Speed, state.Speed);
            compared++;
        }

        Assert.True(compared > 300);
    }

    [Fact]
    public void DemoTact_RecordedFight_MatchesTheGamesDrawsAndPlayer()
    {
        var fixture = FixtureReader.Read<FightFixture>("level09-fire.json");
        var map = LoadDemo("level09-fire", fixture.LoadingScreenRecords);
        int seed = ReadDemo("level09-fire").Seed;
        var points = Replay(map, LoadDemo("level09-fire", fixture.LoadingScreenRecords, isRequested: false));

        Assert.NotEmpty(fixture.Draws);
        Assert.NotEmpty(fixture.Samples);
        for (int frame = 1; frame <= fixture.Draws.Length; frame++)
        {
            Assert.Equal(fixture.Draws[frame - 1], CountDraws(seed, points[frame].RandomState));
        }

        var stateBeforeFrame = new Dictionary<int, ReplayPoint>();
        for (int i = 1; i < points.Count; i++)
        {
            stateBeforeFrame.Add(points[i].Time, points[i - 1]);
        }

        foreach (var sample in fixture.Samples)
        {
            var state = stateBeforeFrame[sample.Time];

            Assert.Equal(sample.X, state.Position.X, 0f);
            Assert.Equal(sample.Y, state.Position.Y, 0f);
            Assert.Equal(sample.Speed, state.Speed);
            Assert.Equal(sample.Health, state.Health);
        }
    }

    [Fact]
    public void Map_RecordedDemoLoad_BuildsTheSpritesWithTheGamesDraws()
    {
        var fixture = FixtureReader.Read<LoadFixture>("addon2-level1-load.json");
        var demo = ReadDemo("addon2-level1-load");
        var map = LoadDemo("addon2-level1-load", fixture.LoadingScreenRecords, isRequested: false);
        var layer = map.GetLayer(1);

        Assert.Equal(fixture.Draws, CountDraws(demo.Seed, map.RandomState));
        Assert.Equal(fixture.Sprites.Length, layer.Count);
        for (int slot = 0; slot < fixture.Sprites.Length; slot++)
        {
            var sprite = layer[slot]!;
            int[] expected = fixture.Sprites[slot];

            int[] actual = [(int)sprite.Vid.Id, sprite.LastTickTime, sprite.FirstFrame, sprite.Frame, sprite.LastFrame, (int)sprite.Animation, sprite.Direction.Value];

            Assert.Equal(expected, actual);
        }
    }

    private static DemoResource ReadDemo(string fixture) => new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture + ".dem")));

    private static Map LoadDemo(string fixture, ReadOnlySpan<int> loadingScreenRecords = default, bool isRequested = true)
    {
        string game = TestGameFolder.RequireFolder();
        string demoPath = "demos\\" + fixture + ".dem";
        var files = new MemoryWriteOverlay(new OriginalGameFolder(game));
        files.Set(demoPath, ReadDemo(fixture).Data);

        var clock = new SteppedClock();
        var registry = EngineTestMap.CreateCaptureRegistry();
        var map = new MapSteam(new GameSession(files, EngineTestMap.ProgramPath, EngineTestMap.CaptureDisplayModes, registry, clock, writeLog: false) { Objects = TestGameFolder.Objects }, EngineTestMap.CaptureDisplaySettings, "");
        int readsBefore = isRequested ? ClockReadsBeforeTheLoad + ClockReadsBeforeTheLoadBar : ClockReadsBeforeTheLoadBar;
        clock.ScheduleRedraws(loadingScreenRecords.ToArray().Select(record => record + readsBefore));
        map.Input.PostMessage(WindowMessageId.ActivateApp, 1, 0);
        if (isRequested)
        {
            map.RequestLoad(Encoding.ASCII.GetBytes(demoPath));
        }
        else
        {
            map.LoadAt(Encoding.ASCII.GetBytes(demoPath), EngineTestMap.StartRealTime);
        }

        return map;
    }

    private static List<ReplayPoint> Replay(Map map, Map loaded)
    {
        var points = new List<ReplayPoint> { GetPoint(loaded) };
        while (true)
        {
            uint realTime = map.TryGetNextDemoTime(out int next) ? map.RealCurrentTime + (uint)(next - map.CurrentTime) : map.GetPacer().TakeNextRealTime(map);
            if (map.TactAt(realTime) || !map.IsPlayingDemo)
                break;

            points.Add(GetPoint(map));
        }

        return points;
    }

    private static ReplayPoint GetPoint(Map map)
    {
        var man = map.Flagman(0) ?? EngineTestMap.FindPlacedMan(map);

        return new ReplayPoint(map.CurrentTime, man.Position, man.Speed, man.Hp, map.RandomState);
    }

    private static int CountDraws(int seed, int state)
    {
        var random = new GameRandom(seed);
        int draws = 0;
        while (random.State != state)
        {
            random.Next();
            draws++;
        }

        return draws;
    }
}
