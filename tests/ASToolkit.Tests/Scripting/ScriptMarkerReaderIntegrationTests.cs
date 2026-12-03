using System.Numerics;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Formats;
using Xunit;

namespace ASToolkit.Tests.Scripting;

[Trait("Category", "Integration")]
public class ScriptMarkerReaderIntegrationTests
{
    [Fact]
    public void Read_OriginalBlackoutLevel_FindsTheBlackout()
    {
        string game = TestGameFolder.RequireFolder();
        var objects = ObjectTable.Load(Path.Combine(game, "objects.res"));
        if (objects.IsAlienShooter2)
            Assert.Skip("The test game is not Alien Shooter.");

        string path = Path.Combine(game, "Maps", "Level_04.map");
        var markers = ScriptMarkerReader.Read(LevelScriptReader.Read(game, ScriptMarkerReader.FindLevelScript(path)!, objects.ScriptVersion), MapResourceBuilder.Load(path), objects);

        var blackout = Assert.Single(markers, marker => marker.Kind == ScriptMarkerKind.Blackout);
        Assert.Equal(new Vector3(2004, 2573, 0), blackout.Position);
        Assert.Equal(80, blackout.Radius);
        Assert.Contains(markers, marker => marker.Kind == ScriptMarkerKind.Spawn && marker.Radius > 0 && marker.Source != marker.Position);
    }
}
