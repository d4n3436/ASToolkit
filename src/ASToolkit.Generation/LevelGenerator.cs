using System.Collections.Concurrent;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Indoor;
using ASToolkit.Generation.Outdoor;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation;

/// <summary>
/// Provides the generation of campaign levels 2 to 10.
/// </summary>
public sealed class LevelGenerator
{
    private const int MaxLayouts = 8;
    private const int SeedPrime = 7919;
    private const int BudgetSalt = 17;
    private const int ContentSalt = 101;
    private const int RoofSalt = 211;
    private const int CampaignSalt = 307;
    private const int FightSalt = 401;
    private const int MaxBreakerRetries = 20;

    private static readonly string[] AddOnLevels =
    [
        "ADDON/Level_01.map", "ADDON/Level_02.map", "ADDON/Level_03.map", "ADDON/Level_04.map", "ADDON/Level_05.map",
        "ADDON2/Level_01.map", "ADDON2/Level_02.map", "ADDON2/Level_03.map", "ADDON2/Level_04.map", "ADDON2/Level_05.map"
    ];

    private readonly StyleModel _model;
    private readonly CampaignPlanner _planner;
    private readonly string _gameFolder;
    private readonly ObjectTable _objects;
    private readonly ReferenceLevelSet _references;
    private readonly ArmyTable _armies;
    private readonly ConcurrentDictionary<string, Lazy<OriginalLevel>> _originals = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelGenerator"/> class.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The game objects.</param>
    /// <param name="references">The original levels the generator takes its reference data from.</param>
    /// <param name="model">The style model the generator follows.</param>
    public LevelGenerator(string gameFolder, ObjectTable objects, ReferenceLevelSet references, StyleModel model)
    {
        _model = model;
        _planner = new CampaignPlanner(model.Campaign);
        _gameFolder = gameFolder;
        _objects = objects;
        _references = references;
        _armies = ArmyTable.Load(references, ReferenceLevelSet.CampaignLevels.Select(ReferenceLevelSet.GetCampaignName).Concat(AddOnLevels));
    }

    /// <summary>
    /// Generates a level in one pass, drawing its layout again when the tour cannot reach every objective.
    /// </summary>
    /// <param name="seed">The seed of the campaign.</param>
    /// <param name="level">The level number, starting at 1.</param>
    /// <returns>The generated level.</returns>
    public GeneratedLevel Generate(int seed, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, _model.Campaign.LevelCount);
        var generated = Generate(seed, Plan(seed).Levels[level - 1]);
        generated.AddOnNumber = _model.Style == GenerationStyle.AddOn ? level : null;
        return generated;
    }

    /// <summary>
    /// Draws the briefs of the campaign a seed generates.
    /// </summary>
    /// <param name="seed">The seed of the campaign.</param>
    /// <returns>The plan of the campaign.</returns>
    public CampaignPlan Plan(int seed) => _planner.Plan(new Random(unchecked(seed * SeedPrime + CampaignSalt)));

    /// <summary>
    /// Returns the original map a generated level takes its other chunks from.
    /// </summary>
    /// <param name="level">The generated level.</param>
    /// <returns>The path of the template map.</returns>
    public string GetTemplatePath(GeneratedLevel level) => Path.Combine(_gameFolder, "Maps", level.Template);

    /// <summary>
    /// Surveys a generated level as it is written.
    /// </summary>
    /// <param name="level">The generated level.</param>
    /// <returns>The survey, or null if the level's tour wasn't analyzed.</returns>
    public LevelSurvey? Survey(GeneratedLevel level)
    {
        if (level.Analysis is null || level.ScriptSummary is null)
            return null;

        var map = ReadMap(level);
        return LevelSurveyor.Survey(map, level.ScriptSummary, level.Analysis, _objects, LevelMeasurer.Measure(map, level.ScriptSummary, level.Analysis, _objects));
    }

    private static (int Unreached, int ForcedGates, int SecretWalls) GetFallbackRank(GeneratedLevel level)
    {
        var usage = level.Analysis?.FallbackUsage;
        return usage is null ? (int.MaxValue, 1, 1) : (usage.Unreached, usage.ForcedGates ? 1 : 0, usage.UsedSecretWalls ? 1 : 0);
    }

    private static int GetLayoutSeed(int seed, int level, int layoutIndex) => seed * 100_000 + level * 100 + layoutIndex;

    // Builds the level on the first layout whose objectives the tour reaches without secret walls or forced gates, and otherwise on the layout that misses the fewest
    private GeneratedLevel Generate(int seed, LevelBrief brief)
    {
        GeneratedLevel? best = null;
        for (int layoutIndex = 0; layoutIndex < MaxLayouts; layoutIndex++)
        {
            var level = Analyze(Build(GetLayoutSeed(seed, brief.Level, layoutIndex), brief));
            if (level.WallSet == WallSet.Outdoor || level.Analysis?.FallbackUsage is { UsedSecretWalls: false, ForcedGates: false, Unreached: 0 })
            {
                return level;
            }

            if (best is null || GetFallbackRank(level).CompareTo(GetFallbackRank(best)) < 0)
            {
                best = level;
            }
        }

        return best!;
    }

    // Write a level over its donor, or in add-on style over add-on 1's level of its number
    private string GetTemplateName(LevelBrief brief) => _model.Style == GenerationStyle.AddOn ? $"ADDON/{ReferenceLevelSet.GetCampaignName(brief.Level)}" : brief.DonorLevel;

    private OriginalLevel GetOriginal(string name) => _originals.GetOrAdd(name, key => new Lazy<OriginalLevel>(() => LoadOriginal(key))).Value;

    private OriginalLevel LoadOriginal(string name)
    {
        return new OriginalLevel(File.ReadAllBytes(Path.Combine(_gameFolder, "Maps", name)),
            LevelScriptWriter.ReadMusicLines(Path.Combine(_gameFolder, "Maps", Path.ChangeExtension(name, ".lgc"))));
    }

    private GeneratedLevel Analyze(GeneratedLevel level)
    {
        var map = ReadMap(level);
        level.ScriptSummary = LevelScriptReader.Parse(LevelScriptWriter.Format(level.Script), _gameFolder, _objects.ScriptVersion);
        level.Analysis = RouteAnalyzer.Analyze(level.Template, map, level.ScriptSummary, _objects);
        return level;
    }

    private MapResourceBuilder ReadMap(GeneratedLevel level) => MapResourceBuilder.Parse(level.Map.ToBytes(GetOriginal(level.Template).Template));

    // Draw the layout and structure from the layout seed, and the budget, the decor and content and the roof from streams of their own
    private GeneratedLevel Build(int layoutSeed, LevelBrief brief) =>
        Build(new Random(layoutSeed), new Random(unchecked(layoutSeed * SeedPrime + BudgetSalt)), new Random(unchecked(layoutSeed * SeedPrime + ContentSalt)),
            new Random(unchecked(layoutSeed * SeedPrime + RoofSalt)), new Random(unchecked(layoutSeed * SeedPrime + FightSalt)), brief);

    private GeneratedLevel Build(Random layoutRng, Random budgetRng, Random contentRng, Random roofRng, Random fightRng, LevelBrief brief)
    {
        if (brief.Level == 1)
        {
            return BuildOutdoor(layoutRng, brief);
        }

        string template = GetTemplateName(brief);
        var musicLines = GetOriginal(template).MusicLines;
        for (int retries = 0; ; retries++)
        {
            IndoorLevelBuilder builder = brief.WallSet == WallSet.Basement
                ? new LabLevelBuilder(_armies, _model, _objects, brief, template, musicLines, layoutRng, budgetRng, contentRng, roofRng, fightRng)
                : new WarehouseLevelBuilder(_armies, _model, _objects, brief, template, musicLines, layoutRng, budgetRng, contentRng, roofRng, fightRng);
            var level = builder.Build(retries < MaxBreakerRetries);
            if (level is not null)
            {
                return new GeneratedLevel
                {
                    Level = brief.Level,
                    Map = level.Map,
                    Script = level.Script,
                    Plan = level.Plan,
                    Layout = level.Layout,
                    Budget = level.Budget,
                    Fights = level.Fights,
                    Template = template,
                    Building = brief.Building,
                    WallSet = brief.WallSet,
                    Provenance = level.Provenance,
                    LayoutCounts = level.LayoutCounts
                };
            }
        }
    }

    private GeneratedLevel BuildOutdoor(Random rng, LevelBrief brief)
    {
        string name = brief.DonorLevel;
        var music = LevelScriptWriter.ReadMusicLines(Path.Combine(_gameFolder, "Maps", Path.ChangeExtension(name, ".lgc")));
        var level = name.StartsWith("ADDON2/", StringComparison.Ordinal)
            ? new CityBuilder(rng, CityBuilder.CityTemplate, _armies, _objects, _model).Build(music)
            : new OutdoorTemplateBuilder(rng, name.StartsWith("ADDON/", StringComparison.Ordinal) ? OutdoorTemplateBuilder.CompoundTemplate : OutdoorTemplateBuilder.CampaignTemplate, _armies, _objects, _model)
                .Build(music);
        return new GeneratedLevel
        {
            Level = 1,
            Map = level.Map,
            Template = name,
            Building = Building.Grounds,
            WallSet = WallSet.Outdoor,
            Script = level.Script,
            Provenance = level.Provenance,
            LayoutCounts = new Dictionary<string, int>()
        };
    }

    private sealed record OriginalLevel(byte[] Template, IReadOnlyList<string> MusicLines);
}
