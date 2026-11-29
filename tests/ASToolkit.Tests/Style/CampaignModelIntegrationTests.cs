using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Analysis.Levels;
using ASToolkit.Generation.Style;
using ASToolkit.Analysis.Survey;
using Xunit;

namespace ASToolkit.Tests.Style;

[Trait("Category", "Integration")]
public class CampaignModelIntegrationTests
{
    private const int Seeds = 100;

    [Fact]
    public void Create_Campaign_TakesOnlyCampaignLevels()
    {
        var model = Create(GenerationStyle.Campaign);

        Assert.Equal(10, model.LevelCount);
        Assert.Equal(9, model.HitPoints.Samples);
        Assert.Equal(["Level_01.map"], model.FirstLevels.Select(level => level.Name));
        Assert.All(model.Donors, donor => Assert.StartsWith("Level_", donor.Name));
        Assert.Equal([LevelStyle.Fenced], model.Gates[WallSet.Concrete].Value.Select(gate => gate.GateStyle));
        Assert.Equal([LevelStyle.LockedDoors, LevelStyle.Blackout, LevelStyle.Ungated], model.Gates[WallSet.Basement].Value.Select(gate => gate.GateStyle));
    }

    [Fact]
    public void Create_Campaign_KeepsAddOnOnlyMonstersOutAndBossesApart()
    {
        var campaign = Create(GenerationStyle.Campaign);

        Assert.DoesNotContain(campaign.Monsters, kind => kind.Id is KnownObject.Flyer or KnownObject.TankMonster);
        Assert.Empty(campaign.Monsters.Select(kind => kind.Id).Intersect(campaign.Bosses.Select(kind => kind.Id)));
        Assert.True(campaign.MonsterHitPoints.Value.Slope > 0);
    }

    [Fact]
    public void FloorSet_Originals_MatchesTheFloorSetOfEveryOriginalOfTheBuilding()
    {
        var originals = TestGameFolder.Originals;

        Assert.All(originals.LevelNames, name => Assert.Equal(originals.GetSurvey(name).FloorSet, OriginalLevels.GetBuilding(name).FloorSet));
    }

    [Fact]
    public void Create_Campaign_DrawsOnlyLabsAndWarehouses()
    {
        var campaign = Create(GenerationStyle.Campaign).Buildings.Value;

        Assert.Equal([Building.UndergroundLab, Building.Warehouse], campaign.Select(share => share.Building));
        Assert.All(campaign, share => Assert.True(share.IsRequired));
    }

    [Fact]
    public void PlanAddOn_Seeds_OpenWithAnAddOnLevelOneAndPlayEverySecondCampaignLevel()
    {
        var campaign = new CampaignPlanner(Create(GenerationStyle.Campaign));
        var firstLevels = StyleModel.Create(GenerationStyle.AddOn, TestGameFolder.Objects).FirstLevels;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var levels = campaign.PlanAddOn(new Random(seed), CampaignPlanner.PlanFirstLevel(new Random(seed), firstLevels), GenerationStyle.AddOn.LevelCount).Levels;
            var played = campaign.Plan(new Random(seed)).Levels;

            Assert.Equal(5, levels.Count);
            Assert.StartsWith("ADDON", levels[0].DonorLevel, StringComparison.Ordinal);
            Assert.Equal([3, 5, 7, 9], levels.Skip(1).Select(brief => brief.Level));
            Assert.Equal([Building.UndergroundLab, Building.UndergroundLab, Building.Warehouse, Building.Warehouse], levels.Skip(1).Select(brief => brief.Building));
            int skippedCash = played.Where(brief => brief.Level is 2 or 4 or 6 or 8).Sum(brief => brief.Pickups.GetValueOrDefault(KnownObject.Money)) * 50;
            Assert.Equal(played.Take(8).Sum(brief => brief.EndMoney) + skippedCash, levels.Sum(brief => brief.EndMoney));
            Assert.Equal(played.Take(9).SelectMany(brief => brief.NewWeapons).Order(), levels.SelectMany(brief => brief.NewWeapons).Order());
        }
    }

    private static List<IReadOnlyList<LevelBrief>> Plan(CampaignModel model)
    {
        var planner = new CampaignPlanner(model);
        return Enumerable.Range(1, Seeds).Select(seed => planner.Plan(new Random(seed)).Levels).ToList();
    }

    private static CampaignModel Create(GenerationStyle style) => StyleModel.Create(style, TestGameFolder.Objects).Campaign;
}
