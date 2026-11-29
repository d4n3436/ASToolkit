using System.Collections.Frozen;
using ASToolkit.Analysis;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Tests;

public sealed class OriginalLevels
{
    private static readonly FrozenDictionary<GameLevel, Building> Buildings = new Dictionary<GameLevel, Building>
    {
        [new(GameType.Campaign, 1)] = Building.Grounds,
        [new(GameType.Campaign, 2)] = Building.UndergroundLab,
        [new(GameType.Campaign, 3)] = Building.UndergroundLab,
        [new(GameType.Campaign, 4)] = Building.UndergroundLab,
        [new(GameType.Campaign, 5)] = Building.UndergroundLab,
        [new(GameType.Campaign, 6)] = Building.Warehouse,
        [new(GameType.Campaign, 7)] = Building.Warehouse,
        [new(GameType.Campaign, 8)] = Building.Warehouse,
        [new(GameType.Campaign, 9)] = Building.Warehouse,
        [new(GameType.Campaign, 10)] = Building.Prison,
        [new(GameType.AddOn, 1)] = Building.Grounds,
        [new(GameType.AddOn, 2)] = Building.OfficeBlock,
        [new(GameType.AddOn, 3)] = Building.ConferenceBuilding,
        [new(GameType.AddOn, 4)] = Building.Warehouse,
        [new(GameType.AddOn, 5)] = Building.Warehouse,
        [new(GameType.AddOn2, 1)] = Building.Grounds,
        [new(GameType.AddOn2, 2)] = Building.School,
        [new(GameType.AddOn2, 3)] = Building.TrainingComplex,
        [new(GameType.AddOn2, 4)] = Building.Warehouse,
        [new(GameType.AddOn2, 5)] = Building.Warehouse
    }.ToFrozenDictionary();

    private readonly Dictionary<GameLevel, LoadedLevel> _levels;

    private OriginalLevels(Dictionary<GameLevel, LoadedLevel> levels) => _levels = levels;

    public static IReadOnlyList<int> CampaignLevels { get; } = [2, 3, 4, 5, 6, 7, 8, 9, 10];

    public static IReadOnlyList<GameLevel> FirstLevels { get; } = GameType.Originals.Select(type => new GameLevel(type, 1)).ToArray();

    public static IReadOnlyList<GameLevel> AddOnLevels { get; } = GameType.Originals.Skip(1).SelectMany(type => type.Levels.Skip(1)).ToArray();

    public IReadOnlyCollection<GameLevel> Levels => _levels.Keys;

    public static Building GetBuilding(GameLevel level) => Buildings[level];

    public static OriginalLevels Load(string gameFolder, ObjectTable objects)
    {
        var loader = new LevelLoader(objects);
        GameLevel[] levels = CampaignLevels
            .Select(number => new GameLevel(GameType.Campaign, number))
            .Concat(FirstLevels)
            .Concat(AddOnLevels)
            .ToArray();

        var loaded = new LoadedLevel[levels.Length];
        Parallel.For(0, levels.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            loaded[i] = loader.Load(gameFolder, levels[i]) ?? throw new InvalidDataException($"Could not find a route in level '{levels[i]}'.");
        });

        return new OriginalLevels(levels.Zip(loaded).ToDictionary(pair => pair.First, pair => pair.Second));
    }

    public LoadedLevel GetLevel(GameLevel level) => _levels[level];

    public LevelSurvey GetSurvey(GameLevel level) => _levels[level].Survey;

    public RoomAtlas GetAtlas(GameLevel level) => _levels[level].Atlas;
}
