using System.Collections.Concurrent;
using Xunit;

namespace ASToolkit.Tests.Generation;

[Trait("Category", "Integration")]
public class GeneratedDecorTests
{
    [Fact]
    public void Generate_CampaignSeeds_PlaceDecorAsTheOriginals()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.Campaign.Cases.Values.Where(generated => generated.IsInterior), generated => LevelPipelineIntegrationTests.FindDecorFaults(generated, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }

    [Fact]
    public void GenerateAddOn_Seeds_PlaceDecorAsTheOriginals()
    {
        var broken = new ConcurrentBag<string>();
        Parallel.ForEach(GeneratedLevels.AddOn.Cases.Values.Where(generated => generated.IsInterior), generated => LevelPipelineIntegrationTests.FindDecorFaults(generated, broken));

        Assert.True(broken.IsEmpty, string.Join(Environment.NewLine, broken.Order()));
    }
}
