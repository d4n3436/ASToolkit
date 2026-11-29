using System.Collections.Frozen;
using ASToolkit.Analysis;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Tests;

public sealed class OriginalLevels
{
    private static readonly string[] AddOn1 = ["ADDON/Level_02.map", "ADDON/Level_03.map", "ADDON/Level_04.map", "ADDON/Level_05.map"];
    private static readonly string[] AddOn2 = ["ADDON2/Level_02.map", "ADDON2/Level_03.map", "ADDON2/Level_04.map", "ADDON2/Level_05.map"];
    private static readonly string[] FirstLevels = ["Level_01.map", "ADDON/Level_01.map", "ADDON2/Level_01.map"];

    private static readonly FrozenDictionary<string, Building> Buildings = new Dictionary<string, Building>
    {
        ["Level_01.map"] = Building.Grounds,
        ["Level_02.map"] = Building.UndergroundLab,
        ["Level_03.map"] = Building.UndergroundLab,
        ["Level_04.map"] = Building.UndergroundLab,
        ["Level_05.map"] = Building.UndergroundLab,
        ["Level_06.map"] = Building.Warehouse,
        ["Level_07.map"] = Building.Warehouse,
        ["Level_08.map"] = Building.Warehouse,
        ["Level_09.map"] = Building.Warehouse,
        ["Level_10.map"] = Building.Prison,
        ["ADDON/Level_01.map"] = Building.Grounds,
        ["ADDON/Level_02.map"] = Building.OfficeBlock,
        ["ADDON/Level_03.map"] = Building.ConferenceBuilding,
        ["ADDON/Level_04.map"] = Building.Warehouse,
        ["ADDON/Level_05.map"] = Building.Warehouse,
        ["ADDON2/Level_01.map"] = Building.Grounds,
        ["ADDON2/Level_02.map"] = Building.School,
        ["ADDON2/Level_03.map"] = Building.TrainingComplex,
        ["ADDON2/Level_04.map"] = Building.Warehouse,
        ["ADDON2/Level_05.map"] = Building.Warehouse
    }.ToFrozenDictionary();

    private readonly Dictionary<string, LoadedLevel> _levels;

    private OriginalLevels(Dictionary<string, LoadedLevel> levels) => _levels = levels;

    public static IReadOnlyList<int> CampaignLevels { get; } = [2, 3, 4, 5, 6, 7, 8, 9, 10];

    public static Building GetBuilding(string name) => Buildings[name];

    public static string GetCampaignName(int level) => $"Level_{level:00}.map";

    public static OriginalLevels Load(string gameFolder, ObjectTable objects)
    {
        var levels = new Dictionary<string, LoadedLevel>();
        var campaign = CampaignLevels.Select(GetCampaignName).ToHashSet();
        
        string[] names = campaign
            .Concat(FirstLevels)
            .Concat(AddOn1)
            .Concat(AddOn2)
            .ToArray();

        var loader = new LevelLoader(objects);
        var loaded = new LoadedLevel[names.Length];
        Parallel.For(0, names.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            string name = names[i];
            loaded[i] = loader.Load(name, Path.Combine(gameFolder, "Maps", name)) ?? throw new InvalidDataException($"Could not find a route in level '{name}'.");
        });

        foreach (var level in loaded)
        {
            levels[level.Name] = level;
        }

        return new OriginalLevels(levels);
    }

    public LoadedLevel GetLevel(string name) => _levels[name];

    public IReadOnlyCollection<string> LevelNames => _levels.Keys;

    public LevelSurvey GetSurvey(string name) => _levels[name].Survey;

    public RoomAtlas GetAtlas(string name) => _levels[name].Atlas;

}
