using System.Collections.Concurrent;
using ASToolkit.Generation.Style;
using ASToolkit.Formats;
using ASToolkit.Generation;

namespace ASToolkit.Tests.Generation;

internal static class GeneratedLevels
{
    public const int Seeds = 10;

    private static readonly Lazy<(LevelGenerator Generator, ObjectTable Objects, OriginalLevels References, StyleModel Model)> LoadedCampaignSources = new(() => CreateSources(GenerationStyle.Campaign));
    private static readonly Lazy<(LevelGenerator Generator, ObjectTable Objects, OriginalLevels References, StyleModel Model)> LoadedAddOnSources = new(() => CreateSources(GenerationStyle.AddOn));
    private static readonly Lazy<IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel>> LoadedCampaignLevels =
        new(() => GenerateAll(CampaignSources.Generator, GenerationStyle.Campaign.LevelCount));
    private static readonly Lazy<IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel>> LoadedAddOnLevels = new(() => GenerateAll(AddOnSources.Generator, GenerationStyle.AddOn.LevelCount));

    public static (LevelGenerator Generator, ObjectTable Objects, OriginalLevels References, StyleModel Model) CampaignSources => LoadedCampaignSources.Value;

    public static (LevelGenerator Generator, ObjectTable Objects, OriginalLevels References, StyleModel Model) AddOnSources => LoadedAddOnSources.Value;

    public static IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> CampaignLevels => LoadedCampaignLevels.Value;

    public static IReadOnlyDictionary<(int Seed, int Level), GeneratedLevel> AddOnLevels => LoadedAddOnLevels.Value;

    public static ConcurrentDictionary<(int Seed, int Level), GeneratedLevel> GenerateAll(LevelGenerator generator, int levels)
    {
        var jobs = Enumerable.Range(1, Seeds).SelectMany(seed => Enumerable.Range(1, levels).Select(level => (Seed: seed, Level: level))).ToArray();

        var generated = new ConcurrentDictionary<(int Seed, int Level), GeneratedLevel>();
        Parallel.ForEach(jobs, job => generated[job] = generator.Generate(job.Seed, job.Level));
        return generated;
    }

    private static (LevelGenerator Generator, ObjectTable Objects, OriginalLevels References, StyleModel Model) CreateSources(GenerationStyle style)
    {
        string game = TestGameFolder.RequireFolder();
        var objects = TestGameFolder.Objects;
        var references = TestGameFolder.Originals;
        var model = StyleModel.Create(style, objects);
        return (new LevelGenerator(game, objects, model), objects, references, model);
    }
}
