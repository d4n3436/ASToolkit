using ASToolkit.Analysis.Design;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Survey;
using ASToolkit.Generation;
using ASToolkit.Generation.Campaign;
using ASToolkit.Tests.Generation;
using Xunit;

namespace ASToolkit.Tests.Design;

[Trait("Category", "Integration")]
public class GeneratedDesignIntegrationTests
{
    private static readonly Lazy<DesignMeasures[]> Originals = new(() =>
    {
        var references = TestGameFolder.References;
        return ReferenceLevelSet.CampaignLevels
            .Select(level => references.GetLevel(ReferenceLevelSet.GetCampaignName(level)))
            .Select(level => DesignMeasurer.Measure(level.Model, level.Analysis, level.Survey, TestGameFolder.Objects))
            .ToArray();
    });

    private static readonly Lazy<IReadOnlyDictionary<(int Seed, int Level), LevelSurvey>> Surveys = new(() => RequireSurveys(GeneratedLevels.CampaignSurveys));

    private static readonly Lazy<DesignMeasures[]> GeneratedMeasures = new(() => Measure(GeneratedLevels.CampaignLevels, Surveys.Value));

    public static TheoryData<DesignGroup> Groups => new(Enum.GetValues<DesignGroup>());

    [Theory]
    [MemberData(nameof(Groups))]
    public void Generate_CampaignSeeds_StayInTheOriginalsRange(DesignGroup group)
    {
        string[] outside = DesignRow.GetRows(Originals.Value)
            .Where(row => row.Group == group)
            .Select(row => FindOutside(row, Originals.Value, GeneratedMeasures.Value))
            .OfType<string>()
            .ToArray();

        Assert.True(outside.Length == 0, string.Join(Environment.NewLine, outside));
    }

    [Fact]
    public void Generate_CampaignSeeds_RepeatTheOriginalsNoMoreThanTheyRepeatEachOther()
    {
        var references = TestGameFolder.References;
        var originals = references.LevelNames
            .Where(name => !name.EndsWith(ReferenceLevelSet.GetCampaignName(1), StringComparison.Ordinal))
            .Select(name => (name, references.GetLevel(name).Model, references.GetLevel(name).Survey))
            .ToArray();

        var novelty = new NoveltyMeasurer(originals);
        var campaign = originals.Where(original => !original.name.Contains('/')).ToArray();
        var generated = Surveys.Value.Select(pair => (Name: GeneratedLevels.GetName(pair.Key), GeneratedLevels.CampaignLevels[pair.Key].Analysis!.Model, Survey: pair.Value)).ToArray();

        var originalCopies = campaign.AsParallel().Select(original => novelty.CountCopiedPieces(original.name, original.Model)).Aggregate(default(MeasureShare), (sum, share) => sum + share);
        var generatedCopies = generated.AsParallel().Select(level => novelty.CountCopiedPieces(level.Name, level.Model)).Aggregate(default(MeasureShare), (sum, share) => sum + share);
        float originalGraphs = campaign.AsParallel().Count(original => novelty.FindEqualDoorGraph(original.name, original.Survey) is not null) / (float)campaign.Length;
        string[] equalGraphs = generated
            .AsParallel()
            .Select(level => (level.Name, Match: novelty.FindEqualDoorGraph(level.Name, level.Survey)))
            .Where(level => level.Match is not null)
            .Select(level => $"{level.Name} as {level.Match}")
            .ToArray();

        Assert.InRange(generatedCopies.Value!.Value, 0, originalCopies.Value!.Value);
        Assert.True(equalGraphs.Length / (float)generated.Length <= originalGraphs, string.Join(Environment.NewLine, equalGraphs));
    }

    [Fact]
    public void Generate_CampaignSeeds_FollowTheFittedCampaignCurves()
    {
        var model = GeneratedLevels.CampaignSources.Model.Campaign;
        var measurer = new CampaignMeasurer([]);
        var measured = Enumerable.Range(1, GeneratedLevels.Seeds)
            .SelectMany(seed =>
            {
                var surveys = ReferenceLevelSet.CampaignLevels.Select(level => Surveys.Value[(seed, level)]).ToArray();
                return measurer.Measure(surveys).Select((measurement, index) => (Level: ReferenceLevelSet.CampaignLevels[index], Measurement: measurement));
            })
            .ToLookup(pair => pair.Level, pair => pair.Measurement);

        var outside = new List<string>();
        foreach (int level in ReferenceLevelSet.CampaignLevels)
        {
            var measurements = measured[level].ToArray();
            Check("ln hit points per px²", model.HitPoints.Value.Spread,
                measurements.Select(measurement => MathF.Log(Math.Max(1, measurement.HitPoints) / (float)measurement.FloorPixels) - (level == model.LevelCount ? model.LastHitPointDensity.Value : model.HitPoints.Value.Evaluate(level))));
            Check("log-odds of the spawned share", model.SpawnedShare.Value.Spread,
                measurements.Select(measurement => CampaignFitter.GetLogOdds(measurement.SpawnedShare) - model.SpawnedShare.Value.Evaluate(level)));
            Check("ln floor (px²)", model.FloorPixels.Value.Spread,
                measurements.Select(measurement => MathF.Log(measurement.FloorPixels) - model.FloorPixels.Value.Evaluate(level, measurement.FloorSet == WallSet.Concrete)));

            void Check(string name, float spread, IEnumerable<float> offsets)
            {
                float offset = Median(offsets);
                if (Math.Abs(offset) > CampaignPlanner.MaxDeviations * spread)
                {
                    outside.Add($"level {level} {name}: median {offset:0.###} off the line, spread {spread:0.###}");
                }
            }
        }

        Assert.True(outside.Count == 0, string.Join(Environment.NewLine, outside));
    }

    [Fact(Explicit = true)]
    [Trait("Category", "Slow")]
    public void Generate_EachOriginalLeftOut_KeepsTheRowsTheFullFitKeepsInRange()
    {
        var (_, objects, references, _) = GeneratedLevels.CampaignSources;
        var fitter = new StyleFitter(objects, TestGameFolder.Table);
        var rows = DesignRow.GetRows(Originals.Value);
        var broken = new List<string>();
        foreach (string excluded in StyleFitter.GetFittingLevels(GenerationStyle.Campaign))
        {
            var generator = new LevelGenerator(TestGameFolder.RequireFolder(), objects, references, fitter.Fit(references, GenerationStyle.Campaign, [excluded]));
            var (levels, surveys) = GeneratedLevels.GenerateAndSurvey(generator);
            var measures = Measure(levels, RequireSurveys(surveys));
            foreach (var row in rows.Where(row => FindOutside(row, Originals.Value, GeneratedMeasures.Value) is null))
            {
                string? outside = FindOutside(row, Originals.Value, measures);
                if (outside is not null)
                {
                    broken.Add($"{excluded} left out: {outside}");
                }
            }
        }

        Assert.True(broken.Count == 0, string.Join(Environment.NewLine, broken));
    }

    private static string? FindOutside(DesignRow row, DesignMeasures[] originals, DesignMeasures[] generated)
    {
        float? value = row.Measure(generated);
        if (value is null || !row.TryGetBand(originals, out var band) || band.Contains(value.Value))
            return null;

        return $"{row.Name}: {value:0.###}, originals {band.Min:0.###} to {band.Max:0.###} over {originals.Count(original => row.Measure([original]) is not null)} levels";
    }

    private static DesignMeasures[] Measure(IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> levels, IReadOnlyDictionary<(int Seed, int Level), LevelSurvey> surveys)
    {
        var keys = surveys.Keys.ToArray();
        var measures = new DesignMeasures[keys.Length];
        Parallel.For(0, keys.Length, index =>
        {
            var analysis = levels[keys[index]].Analysis!;
            measures[index] = DesignMeasurer.Measure(analysis.Model, analysis, surveys[keys[index]], TestGameFolder.Objects);
        });

        return measures;
    }

    private static IReadOnlyDictionary<(int Seed, int Level), LevelSurvey> RequireSurveys(IReadOnlyDictionary<(int Seed, int Level), LevelSurvey?> surveys)
    {
        Assert.Empty(surveys.Where(pair => pair.Value is null).Select(pair => GeneratedLevels.GetName(pair.Key)));
        return surveys.ToDictionary(pair => pair.Key, pair => pair.Value!);
    }

    private static float Median(IEnumerable<float> values)
    {
        float[] sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
