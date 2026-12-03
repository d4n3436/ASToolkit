using System.Drawing;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Formats;
using Xunit;

namespace ASToolkit.Tests.Scripting;

public class LevelScriptReaderIntegrationTests
{
    [Fact]
    public void Read_BlackoutLevel_FindsTheBlackoutAndTheCheckpointAreas()
    {
        var script = Read("ADDON2", "Level_04.lgc");

        Assert.Equal(new TriggerArea(new Point(3050, 776), 100), script.Blackout);
        Assert.Equal([new TriggerArea(new Point(2516, 2420), 400)], script.Checkpoints);
        Assert.Null(script.Exit);
        Assert.True(script.DoorsLocked);
        Assert.True(script.ShouldClearMonsters);
    }

    [Fact]
    public void Read_BossLevel_FindsTwoCheckpointsAndTheBlackoutAtTheLastOne()
    {
        var script = Read("ADDON2", "Level_05.lgc");

        Assert.Equal(new TriggerArea(new Point(2100, 1390), 230), script.Blackout);
        Assert.Equal([new TriggerArea(new Point(2761, 2929), 400), new TriggerArea(new Point(2100, 1390), 230)], script.Checkpoints);
        Assert.False(script.DoorsLocked);
    }

    [Fact]
    public void Read_FirstCampaignLevel_FindsTheExit()
    {
        var script = Read("", "Level_01.lgc");

        Assert.Equal(new TriggerArea(new Point(1550, 1295), 70), script.Exit);
        Assert.Null(script.Blackout);
        Assert.Empty(script.Checkpoints);
        Assert.False(script.ShouldClearMonsters);
    }

    [Fact]
    public void Read_CampaignLevel_ReadsNoBlackoutWhereTheScriptHasNone()
    {
        Assert.Null(Read("", "Level_02.lgc").Blackout);
    }

    private static LevelScriptSummary Read(string folder, string file)
    {
        string game = TestGameFolder.RequireFolder();

        return LevelScriptReader.Read(game, Path.Combine(game, "Maps", folder, file), TestGameFolder.Objects.ScriptVersion);
    }
}
