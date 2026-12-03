using System.Collections.Concurrent;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Bot;
using ASToolkit.Engine;
using ASToolkit.Formats;
using ASToolkit.Generation.Output;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Style;

namespace ASToolkit.Tests.Generation;

internal static class GeneratedLevels
{
    public const int Seeds = 10;

    public const int WalkedSeeds = 5;

    private static readonly Lazy<GeneratedSet[]> LoadedSets = new(GenerateBothStyles);

    public static GeneratedSet Campaign => LoadedSets.Value[0];

    public static GeneratedSet AddOn => LoadedSets.Value[1];

    public static IEnumerable<GeneratedCase> GetInteriorCases() =>
        Campaign.Cases.Values.Concat(AddOn.Cases.Values).Where(generated => generated.IsInterior).OrderBy(generated => generated.Style).ThenBy(generated => generated.Seed).ThenBy(generated => generated.Number);

    public static RouteAnalysis? Analyze(string game, ObjectTable objects, PipelineLevel level, WalkGrid grid)
    {
        var map = MapResourceBuilder.Parse(level.Map.ToBytes());
        var summary = LevelScriptReader.Parse(LevelScriptWriter.Format(level.Script), game, objects.ScriptVersion);

        return RouteAnalysis.TryCreate(grid, new PathSearch(grid), map, summary, level.GameLevel, out var analysis) ? analysis : null;
    }

    private static GeneratedSet[] GenerateBothStyles()
    {
        string game = TestGameFolder.RequireFolder();
        var objects = TestGameFolder.Objects;
        GenerationStyle[] styles = [GenerationStyle.Campaign, GenerationStyle.AddOn];
        string[] names = ["campaign", "add-on"];
        var models = styles.Select(style => StyleModel.Create(style, objects)).ToArray();
        var pipelines = models.Select(model => new LevelPipeline(model, objects)).ToArray();
        var cases = styles.Select(_ => new ConcurrentDictionary<CaseKey, GeneratedCase>()).ToArray();
        var jobs = Enumerable.Range(0, styles.Length)
            .SelectMany(index => Enumerable.Range(1, Seeds).SelectMany(seed => Enumerable.Range(1, styles[index].LevelCount).Select(level => new GenerationJob(index, new CaseKey(seed, level)))))
            .OrderByDescending(job => job.Key.Level)
            .ToArray();

        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 24 }, job =>
        {
            var pipeline = pipelines[job.Style];
            var level = pipeline.Generate(job.Key.Seed, job.Key.Level);
            bool isWalked = job.Key.Seed <= WalkedSeeds;
            var loader = isWalked ? GeneratedMapLoader.Rent() : null;
            var grid = loader?.OpenGrid(objects, level);
            var generated = new GeneratedCase
            {
                Style = names[job.Style],
                Seed = job.Key.Seed,
                Number = job.Key.Level,
                Brief = pipeline.PlanCampaign(job.Key.Seed).Levels[job.Key.Level - 1],
                Level = level,
                Analysis = grid is null ? null : Analyze(game, objects, level, grid),
                Model = models[job.Style],
                Objects = objects
            };
            if (grid is not null)
            {
                generated.WalkFaults = GeneratedWalkTests.FindWalkFaults(generated, grid);
            }

            loader?.Return();
            cases[job.Style][job.Key] = generated;
        });

        return styles.Select((_, index) => new GeneratedSet(pipelines[index], models[index], objects, cases[index])).ToArray();
    }
}
