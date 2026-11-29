using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Analysis.Survey;

/// <summary>
/// Represents the survey of a level from its map and route.
/// </summary>
public sealed class LevelSurvey
{
    private const int SearchCells = 10;

    private readonly Lazy<Dictionary<Cell, int>> _placeOf;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelSurvey"/> class.
    /// </summary>
    public LevelSurvey()
    {
        _placeOf = new Lazy<Dictionary<Cell, int>>(IndexPlaces);
    }

    /// <summary>
    /// Gets the level of the game the map belongs to.
    /// </summary>
    public required GameLevel? Level { get; init; }

    /// <summary>
    /// Gets the wall set the walls of the level belong to.
    /// </summary>
    public required WallSet WallSet { get; init; }

    /// <summary>
    /// Gets the wall set the floor of the level belongs to, which is the concrete set for basement walls on the military base floor.
    /// </summary>
    public required WallSet FloorSet { get; init; }

    /// <summary>
    /// Gets the gate style of the level.
    /// </summary>
    public required LevelStyle Style { get; init; }

    /// <summary>
    /// Gets the route grid that the place cells and connection edges lie on.
    /// </summary>
    public required Lattice Lattice { get; init; }

    /// <summary>
    /// Gets the places in route order.
    /// </summary>
    public required IReadOnlyList<LevelPlace> Places { get; init; }

    /// <summary>
    /// Gets the connections between the places.
    /// </summary>
    public required IReadOnlyList<PlaceConnection> Connections { get; init; }

    /// <summary>
    /// Gets the numbers that compare the level with others.
    /// </summary>
    public required LevelSignature Signature { get; init; }

    /// <summary>
    /// Gets the stays of the route in each place, in route order.
    /// </summary>
    public required IReadOnlyList<RouteVisit> Route { get; init; }

    /// <summary>
    /// Gets the gates.
    /// </summary>
    public required IReadOnlyList<LevelGate> Gates { get; init; }

    /// <summary>
    /// Gets the landmarks in route order.
    /// </summary>
    public required IReadOnlyList<LevelLandmark> Landmarks { get; init; }

    /// <summary>
    /// Gets the fights in route order.
    /// </summary>
    public required IReadOnlyList<LevelEncounter> Encounters { get; init; }

    /// <summary>
    /// Gets the items in route order.
    /// </summary>
    public required IReadOnlyList<LevelItem> Items { get; init; }

    /// <summary>
    /// Gets the groups of places off the route.
    /// </summary>
    public required IReadOnlyList<LevelBranch> Branches { get; init; }

    /// <summary>
    /// Gets the units the level's scripts build when the player enters their trigger areas.
    /// </summary>
    public required IReadOnlyList<LevelBuild> Builds { get; init; }

    /// <summary>
    /// Returns the openings of the connections as segments on the map.
    /// </summary>
    /// <returns>The doorways of the connections.</returns>
    public Doorway[] GetDoorways() => Connections
        .SelectMany(connection => connection.Edges.Select(run => new Doorway(run.Axis == 'v'
            ? new MapSegment(Lattice.ToWorld(run.From, run.Line), Lattice.ToWorld(run.To + 1, run.Line))
            : new MapSegment(Lattice.ToWorld(run.Line, run.From), Lattice.ToWorld(run.Line, run.To + 1)), connection.Kind)))
        .ToArray();

    /// <summary>
    /// Finds the place at a map point, or the nearest place within 10 cells.
    /// </summary>
    /// <param name="x">The map x.</param>
    /// <param name="y">The map y.</param>
    /// <returns>The place number, or 0 if there is no place near the point.</returns>
    public int FindPlace(float x, float y)
    {
        var at = Lattice.GetCell(x, y);
        if (_placeOf.Value.TryGetValue(at, out int found))
        {
            return found;
        }

        for (int radius = 1; radius < SearchCells; radius++)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int du = -radius; du <= radius; du++)
            {
                for (int dv = -radius; dv <= radius; dv++)
                {
                    var cell = new Cell(at.U + du, at.V + dv);
                    if (!_placeOf.Value.TryGetValue(cell, out int place))
                    {
                        continue;
                    }

                    var center = Lattice.GetCenter(cell);
                    float distance = MathF.Sqrt((center.X - x) * (center.X - x) + (center.Y - y) * (center.Y - y));
                    if (!(distance < bestDistance))
                        continue;
                    
                    bestDistance = distance;
                    best = place;
                }
            }

            if (best != 0)
            {
                return best;
            }
        }

        return 0;
    }

    private Dictionary<Cell, int> IndexPlaces() => Places.SelectMany(place => place.Cells.Select(cell => (Cell: cell, place.Id))).ToDictionary(entry => entry.Cell, entry => entry.Id);
}
