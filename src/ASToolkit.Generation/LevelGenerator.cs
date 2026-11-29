using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Indoor;
using ASToolkit.Generation.Outdoor;
using ASToolkit.Generation.Output;
using ASToolkit.Analysis.Levels;
using ASToolkit.Generation.Style;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Generation;

/// <summary>
/// Provides the generation of campaign and add-on levels.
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

    private readonly StyleModel _model;
    private readonly CampaignPlanner _planner;
    private readonly string _gameFolder;
    private readonly ObjectTable _objects;
    private readonly ArmyTable _armies = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelGenerator"/> class.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The game objects.</param>
    /// <param name="style">The generation style.</param>
    public LevelGenerator(string gameFolder, ObjectTable objects, GenerationStyle style)
        : this(gameFolder, objects, StyleModel.Create(style, objects))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelGenerator"/> class that follows a given style model.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The game objects.</param>
    /// <param name="model">The style model the generator follows.</param>
    public LevelGenerator(string gameFolder, ObjectTable objects, StyleModel model)
    {
        _model = model;
        _planner = new CampaignPlanner(model.Campaign);
        _gameFolder = gameFolder;
        _objects = objects;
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
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, _model.Style.LevelCount);
        var generated = Generate(seed, Plan(seed).Levels[level - 1]);
        generated.AddOnNumber = _model.Style == GenerationStyle.AddOn ? level : null;
        return generated;
    }

    /// <summary>
    /// Draws the briefs of the campaign a seed generates.
    /// </summary>
    /// <param name="seed">The seed of the campaign.</param>
    /// <returns>The plan of the campaign.</returns>
    public CampaignPlan Plan(int seed)
    {
        int planSeed = unchecked(seed * SeedPrime + CampaignSalt);
        return _model.Style == GenerationStyle.Campaign
            ? _planner.Plan(new Random(planSeed))
            : _planner.PlanAddOn(new Random(planSeed), CampaignPlanner.PlanFirstLevel(new Random(planSeed), _model.FirstLevels), _model.Style.LevelCount);
    }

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

    private static MapResourceBuilder ReadMap(GeneratedLevel level) => MapResourceBuilder.Parse(level.Map.ToBytes());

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

    private GeneratedLevel Analyze(GeneratedLevel level)
    {
        var map = ReadMap(level);
        level.ScriptSummary = LevelScriptReader.Parse(LevelScriptWriter.Format(level.Script), _gameFolder, _objects.ScriptVersion);
        level.Analysis = RouteAnalyzer.Analyze(level.DonorLevel, map, level.ScriptSummary, _objects);
        return level;
    }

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

        for (int retries = 0; ; retries++)
        {
            IndoorLevelBuilder builder = brief.WallSet == WallSet.Basement
                ? new LabLevelBuilder(_armies, _model, _objects, brief, layoutRng, budgetRng, contentRng, roofRng, fightRng)
                : new WarehouseLevelBuilder(_armies, _model, _objects, brief, layoutRng, budgetRng, contentRng, roofRng, fightRng);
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
                    DonorLevel = brief.DonorLevel,
                    Building = brief.Building,
                    WallSet = brief.WallSet
                };
            }
        }
    }

    private GeneratedLevel BuildOutdoor(Random rng, LevelBrief brief)
    {
        string name = brief.DonorLevel;
        var level = name.StartsWith("ADDON2/", StringComparison.Ordinal)
            ? new CityBuilder(rng, CityBuilder.CityTemplate, _armies, _objects, _model).Build()
            : new OutdoorTemplateBuilder(rng, name.StartsWith("ADDON/", StringComparison.Ordinal) ? OutdoorTemplateBuilder.CompoundTemplate : OutdoorTemplateBuilder.CampaignTemplate, _armies, _objects, _model)
                .Build();
        return new GeneratedLevel
        {
            Level = 1,
            Map = level.Map,
            DonorLevel = name,
            Building = Building.Grounds,
            WallSet = WallSet.Outdoor,
            Script = level.Script
        };
    }
}
