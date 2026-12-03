using System.Diagnostics.CodeAnalysis;
using ASToolkit.Engine.IO;
using ASToolkit.Engine.Scripts;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Represents a read-only collection of the integer arrays declared by a game script, keyed by array name.
/// </summary>
public sealed class GameTable
{
    /// <summary>
    /// Represents the file name of the script in the maps folder that declares the prices and the level money.
    /// </summary>
    public const string CommonFileName = "common_table.lgc";

    private const string TableName = "table.lgc";
    private const string IncludingName = "main.lgc";

    private readonly Dictionary<string, IReadOnlyList<int>> _arrays;

    private GameTable(Dictionary<string, IReadOnlyList<int>> arrays) => _arrays = arrays;

    private static ReadOnlySpan<byte> IncludingScript => "#include \"table.lgc\"\nmain()\n{\n}\n"u8;

    /// <summary>
    /// Gets the path of the common table script, relative to the game folder.
    /// </summary>
    public static string CommonPath { get; } = Path.Combine("Maps", CommonFileName);

    /// <summary>
    /// Gets the names of the arrays declared by the script.
    /// </summary>
    public IReadOnlyCollection<string> Names => _arrays.Keys;

    /// <summary>
    /// Reads the arrays of the game script at a path.
    /// </summary>
    /// <param name="path">The path of the game script.</param>
    /// <returns>The table of the arrays declared by the script.</returns>
    public static GameTable Load(string path) => ReadTable(File.ReadAllBytes(path));

    /// <summary>
    /// Reads the arrays of the common table script of a game.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <returns>The table of the arrays declared by the common table script.</returns>
    public static GameTable LoadCommon(string gameFolder) => Load(Path.Combine(gameFolder, CommonPath));

    /// <summary>
    /// Returns the name of the array that has the money paid at the end of each level of a game.
    /// </summary>
    /// <param name="type">The game.</param>
    /// <returns>The name of the level money array.</returns>
    public static string GetLevelMoneyName(GameType type) => type switch
    {
        GameType.AddOn => "LevelMoneyAddon",
        GameType.AddOn2 => "LevelMoneyAddon2",
        GameType.Random => "LevelMoneyRandom",
        _ => "LevelMoney"
    };

    /// <summary>
    /// Reads the arrays of a game script from its text.
    /// </summary>
    /// <param name="text">The text of the game script.</param>
    /// <returns>The table of the arrays declared by the script.</returns>
    public static GameTable Parse(string text) => ReadTable(GameTextEncoding.Cyrillic.GetBytes(text));

    /// <summary>
    /// Reads the arrays of a game script from its bytes.
    /// </summary>
    /// <param name="text">The bytes of the game script.</param>
    /// <returns>The table of the arrays declared by the script.</returns>
    public static GameTable Parse(ReadOnlyMemory<byte> text) => ReadTable(text);

    /// <summary>
    /// Gets an array with the given name.
    /// </summary>
    /// <param name="name">The name of the array.</param>
    /// <returns>The array.</returns>
    /// <exception cref="KeyNotFoundException">The script doesn't declare an array with the given name.</exception>
    public IReadOnlyList<int> GetArray(string name) => _arrays[name];

    /// <summary>
    /// Attempts to find an array with the given name.
    /// </summary>
    /// <param name="name">The name of the array.</param>
    /// <param name="values">The array when it is found; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the script declares an array with the given name; otherwise, <see langword="false"/>.</returns>
    public bool TryGetArray(string name, [MaybeNullWhen(false)] out IReadOnlyList<int> values) => _arrays.TryGetValue(name, out values);

    private static GameTable ReadTable(ReadOnlyMemory<byte> text)
    {
        var files = new MemoryWriteOverlay();
        files.Set(TableName, text);
        files.Set(IncludingName, IncludingScript.ToArray());
        var script = new Script(files);
        script.Load(IncludingName);
        var arrays = new Dictionary<string, IReadOnlyList<int>>();
        foreach (var (entryName, entry) in script.Objects.Items)
        {
            if (entry.Kind != ScriptObjectKind.Variable || (script.GetSlot(entry.Address).Flags & (ScriptStackFlags.ArrayElement | ScriptStackFlags.Text)) !=
                ScriptStackFlags.ArrayElement)
                continue;

            int[] values = new int[entry.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = script.GetSlot(entry.Address + i).Value;
            }

            arrays[GameTextEncoding.Cyrillic.GetString(entryName.Span)] = values;
        }

        return new GameTable(arrays);
    }
}
