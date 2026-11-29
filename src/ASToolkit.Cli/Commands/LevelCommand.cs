using ASToolkit.Formats;


namespace ASToolkit.Cli.Commands;

internal abstract class LevelCommand<TSettings> : Command<TSettings>
    where TSettings : GameSettings
{
    private const int MaxLevelsAtOnce = 3;

    protected static ParallelOptions CreateParallelOptions(CancellationToken cancellationToken, int maxLevelsAtOnce = MaxLevelsAtOnce) =>
        new() { MaxDegreeOfParallelism = maxLevelsAtOnce, CancellationToken = cancellationToken };

    protected static string[] GetMaps(string[] maps, string? levels)
    {
        if (maps.Length > 0)
        {
            return maps;
        }

        return levels is null
            ? GameType.Originals.SelectMany(type => type.Levels.Skip(1)).Select(GetMapsPath).ToArray()
            : GameType.Campaign.Levels.Skip(1).Select(GetMapsPath).Where(map => File.Exists(Path.Combine(levels, map))).ToArray();
    }

    protected static GameLevel? IdentifyLevel(string map, string? levels) => levels is null && GameLevel.TryParse(map, out var level) ? level : null;

    private static string GetMapsPath(GameLevel level) => Path.GetRelativePath("Maps", level.MapPath);
}
