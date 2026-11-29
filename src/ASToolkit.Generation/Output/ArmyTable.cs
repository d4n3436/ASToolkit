using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Output;

/// <summary>
/// Represents a table that maps object IDs to the army they are placed in.
/// </summary>
public sealed partial class ArmyTable
{
    private readonly Dictionary<KnownObject, Army> _armies;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArmyTable"/> class.
    /// </summary>
    public ArmyTable()
        : this(CreateArmies())
    {
    }

    private ArmyTable(Dictionary<KnownObject, Army> armies)
    {
        _armies = armies;
    }

    /// <summary>
    /// Returns the army for an object ID.
    /// </summary>
    /// <param name="id">The object ID.</param>
    /// <returns>The army of the object.</returns>
    public Army GetArmy(KnownObject id) => _armies.TryGetValue(id, out var army) ? army : KnownObject.Monsters.Contains(id) || KnownObject.Bosses.Contains(id) ? Army.Monsters : Army.Player;
}
