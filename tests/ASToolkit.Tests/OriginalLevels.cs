using ASToolkit.Formats;

namespace ASToolkit.Tests;

public sealed class OriginalLevels
{
    private readonly Dictionary<GameLevel, MapResourceBuilder> _maps;

    private OriginalLevels(Dictionary<GameLevel, MapResourceBuilder> maps) => _maps = maps;

    public static IReadOnlyList<int> CampaignLevels { get; } = [2, 3, 4, 5, 6, 7, 8, 9, 10];

    public static OriginalLevels Load(string gameFolder) => new(CampaignLevels
        .Select(number => new GameLevel(GameType.Campaign, number))
        .ToDictionary(level => level, level => MapResourceBuilder.Load(Path.Combine(gameFolder, level.MapPath))));

    public MapResourceBuilder GetMap(GameLevel level) => _maps[level];
}
