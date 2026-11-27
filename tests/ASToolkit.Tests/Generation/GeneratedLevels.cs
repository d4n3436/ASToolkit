using System.Collections.Concurrent;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Survey;
using ASToolkit.Formats;
using ASToolkit.Generation;

namespace ASToolkit.Tests.Generation;

internal static class GeneratedLevels
{
    public const int Seeds = 10;

    private static readonly Lazy<(LevelGenerator Generator, ObjectTable Objects, ReferenceLevelSet References, StyleModel Model)> LoadedCampaignSources = new(() => CreateSources(GenerationStyle.Campaign));
    private static readonly Lazy<(LevelGenerator Generator, ObjectTable Objects, ReferenceLevelSet References, StyleModel Model)> LoadedAddOnSources = new(() => CreateSources(GenerationStyle.AddOn));
    private static readonly Lazy<(IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> Levels, IReadOnlyDictionary<(int Seed, int Level), LevelSurvey?> Surveys)> LoadedCampaign =
        new(() => GenerateAndSurvey(CampaignSources.Generator));
    private static readonly Lazy<IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel>> LoadedAddOnLevels = new(() => GenerateAll(AddOnSources.Generator, GenerationStyle.AddOn.LevelCount));

    public static (LevelGenerator Generator, ObjectTable Objects, ReferenceLevelSet References, StyleModel Model) CampaignSources => LoadedCampaignSources.Value;

    public static (LevelGenerator Generator, ObjectTable Objects, ReferenceLevelSet References, StyleModel Model) AddOnSources => LoadedAddOnSources.Value;

    public static IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> CampaignLevels => LoadedCampaign.Value.Levels;

    public static IReadOnlyDictionary<(int Seed, int Level), LevelSurvey?> CampaignSurveys => LoadedCampaign.Value.Surveys;

    public static IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> AddOnLevels => LoadedAddOnLevels.Value;

    public static ConcurrentDictionary<(int Seed, int Level), GeneratedLevel> GenerateAll(LevelGenerator generator, int levels)
    {
        var jobs = Enumerable.Range(1, Seeds).SelectMany(seed => Enumerable.Range(1, levels).Select(level => (Seed: seed, Level: level))).ToArray();
        var generated = new ConcurrentDictionary<(int Seed, int Level), GeneratedLevel>();
        Parallel.ForEach(jobs, job => generated[job] = generator.Generate(job.Seed, job.Level));
        return generated;
    }

    public static (IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> Levels, IReadOnlyDictionary<(int Seed, int Level), LevelSurvey?> Surveys) GenerateAndSurvey(LevelGenerator generator)
    {
        var jobs = Enumerable.Range(1, Seeds).SelectMany(seed => Enumerable.Range(1, GenerationStyle.Campaign.LevelCount).Select(level => (Seed: seed, Level: level))).ToArray();
        var generated = new ConcurrentDictionary<(int Seed, int Level), GeneratedLevel>();
        var surveys = new ConcurrentDictionary<(int Seed, int Level), LevelSurvey?>();
        Parallel.ForEach(jobs, job =>
        {
            var level = generator.Generate(job.Seed, job.Level);
            generated[job] = level;
            if (ReferenceLevelSet.CampaignLevels.Contains(job.Level))
            {
                surveys[job] = generator.Survey(level);
            }
        });

        return (generated, surveys);
    }

    public static string GetName((int Seed, int Level) key) => $"seed_{key.Seed}/{ReferenceLevelSet.GetCampaignName(key.Level)}";

    private static (LevelGenerator Generator, ObjectTable Objects, ReferenceLevelSet References, StyleModel Model) CreateSources(GenerationStyle style)
    {
        string game = TestGameFolder.RequireFolder();
        var objects = TestGameFolder.Objects;
        var references = TestGameFolder.References;
        var model = new StyleFitter(objects, TestGameFolder.Table).Fit(references, style);
        return (new LevelGenerator(game, objects, references, model), objects, references, model);
    }
}
