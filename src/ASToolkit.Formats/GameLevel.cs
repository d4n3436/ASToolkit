namespace ASToolkit.Formats;

/// <summary>
/// Represents a level of the game, identified by its game type and level number.
/// </summary>
/// <param name="Type">The game the level belongs to.</param>
/// <param name="Number">The number of the level in its game, from 1.</param>
public readonly record struct GameLevel(GameType Type, int Number)
{
    /// <summary>
    /// Gets the path of the level's map, relative to the game folder.
    /// </summary>
    public string MapPath => $"Maps/{GetFolder(Type)}Level_{Number:00}.map";

    /// <summary>
    /// Gets the path of the level's briefing, relative to the game folder.
    /// </summary>
    public string BriefingPath => Type switch
    {
        GameType.Campaign => $"Text/level_{Number:00}.txt",
        GameType.AddOn => $"Text/addon_level_{Number:00}.txt",
        GameType.AddOn2 => $"Text/addon2level_{Number:00}.txt",
        _ => $"Text/random_level_{Number:00}.txt"
    };

    /// <summary>
    /// Attempts to identify the level whose map a path leads to.
    /// </summary>
    /// <param name="path">The path of the map, relative to the <c>Maps</c> folder or ending in one.</param>
    /// <param name="level">The level, or the default value if the path doesn't lead to a level's map.</param>
    /// <returns><see langword="true"/> if the path leads to a level's map; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse(string path, out GameLevel level)
    {
        level = default;
        string[] parts = path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;

        string file = parts[^1];
        if (!file.StartsWith("Level_", StringComparison.OrdinalIgnoreCase) || !file.EndsWith(".map", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(file.AsSpan(6, file.Length - 10), out int number) || number < 1)
            return false;

        string folder = parts.Length > 1 ? parts[^2] : "";
        GameType? type = folder.ToUpperInvariant() switch
        {
            "ADDON" => GameType.AddOn,
            "ADDON2" => GameType.AddOn2,
            "RANDOM" => GameType.Random,
            _ when parts.Length == 1 || folder.Equals("Maps", StringComparison.OrdinalIgnoreCase) => GameType.Campaign,
            _ => null
        };

        if (type is null)
            return false;

        level = new GameLevel(type.Value, number);
        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => MapPath;

    private static string GetFolder(GameType type) => type switch
    {
        GameType.AddOn => "ADDON/",
        GameType.AddOn2 => "ADDON2/",
        GameType.Random => "RANDOM/",
        _ => ""
    };
}
