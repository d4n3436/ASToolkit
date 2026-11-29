using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Analysis.Rooms;

/// <summary>
/// Represents the rooms of an original level with their roles and types, the types read by eye where the contents mislead.
/// </summary>
public sealed class RoomAtlas
{
    private const int MinPieces = 3;
    private const float ChairReach = 70;
    private const float ComputerReach = 40;
    private const int DeskWeight = 4;
    private const float MinGroundShare = 0.5f;

    private static readonly HashSet<KnownObject> Ground = [KnownObject.Earth, KnownObject.Grass, KnownObject.VolumetricGrass, KnownObject.FlatGrass];

    private static readonly HashSet<KnownObject> Stock = [KnownObject.Crate, KnownObject.Barrel, KnownObject.RadioactiveBarrel];

    private static readonly (RoomType Type, int Weight, int Min, KnownObject[] Ids)[] Groups =
    [
        (RoomType.Lab, 1, 2, [KnownObject.TestTubes, KnownObject.LabEquipment, KnownObject.ExperimentFlasks, KnownObject.RadioactiveFlask]),
        (RoomType.ComputerRoom, 2, 2, [KnownObject.BigComputer, KnownObject.BioContainer]),
        (RoomType.MachineRoom, 2, 2, [KnownObject.Transformer, KnownObject.ElectricPanel]),
        (RoomType.Depot, 2, 2, [KnownObject.Container, KnownObject.Container2, KnownObject.Container2Alt, KnownObject.Truck, KnownObject.Missile]),
        (RoomType.Storage, 1, 3, [KnownObject.Shelves, KnownObject.Cabinet, KnownObject.Boxes, KnownObject.Cylinder, KnownObject.PetrolGenerator]),
        (RoomType.Lounge, 1, 2, [KnownObject.Plant, KnownObject.WaterCylinder]),
        (RoomType.Quarters, 1, 2, [KnownObject.Books, KnownObject.GymEquipment, KnownObject.Toilet, KnownObject.RecordPlayer, KnownObject.Television, KnownObject.TrashCan])
    ];

    private static readonly HashSet<KnownObject> NotPieces =
        [KnownObject.Generator, KnownObject.GeneratorDead, KnownObject.BreakerOff, KnownObject.KeypadOn, KnownObject.KeypadOff, KnownObject.BrokenKeypad, KnownObject.WoodenDoor];

    private static readonly (GameLevel Map, int X, int Y, RoomType Type, RoomType? Side)[] Corrections =
    [
        (new(GameType.Campaign, 2), 2600, 1540, RoomType.Depot, null),
        (new(GameType.Campaign, 3), 1120, 2716, RoomType.Hall, null),
        (new(GameType.Campaign, 5), 3600, 1876, RoomType.Hall, null),
        (new(GameType.Campaign, 6), 2587, 1664, RoomType.Storage, null),
        (new(GameType.Campaign, 8), 2272, 1920, RoomType.Hall, null),
        (new(GameType.Campaign, 8), 2295, 1360, RoomType.MachineRoom, null),
        (new(GameType.Campaign, 8), 2272, 4256, RoomType.ComputerRoom, null),
        (new(GameType.Campaign, 10), 3960, 3504, RoomType.Hall, null),
        (new(GameType.Campaign, 10), 3397, 2272, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 4005, 5072, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 2250, 3120, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 3915, 1904, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 1687, 3488, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 6165, 3536, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 6457, 2208, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 5760, 1680, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 2160, 5296, RoomType.Arena, null),
        (new(GameType.Campaign, 10), 1395, 4784, RoomType.Arena, null),
        (new(GameType.AddOn, 2), 2600, 4536, RoomType.Hall, RoomType.Office),
        (new(GameType.AddOn, 2), 2000, 4424, RoomType.Hall, RoomType.Office),
        (new(GameType.AddOn, 2), 4260, 3738, RoomType.Hall, RoomType.Office),
        (new(GameType.AddOn, 2), 3680, 4732, RoomType.Lab, null),
        (new(GameType.AddOn, 2), 1800, 3556, RoomType.Lab, RoomType.Depot),
        (new(GameType.AddOn, 2), 4640, 4032, RoomType.Storage, null),
        (new(GameType.AddOn, 3), 3120, 672, RoomType.Hall, RoomType.Office),
        (new(GameType.AddOn, 3), 2900, 882, RoomType.Office, null),
        (new(GameType.AddOn, 4), 1900, 462, RoomType.Depot, null),
        (new(GameType.AddOn2, 3), 2520, 1820, RoomType.Yard, null),
        (new(GameType.AddOn2, 3), 1480, 560, RoomType.Lab, null),
        (new(GameType.AddOn2, 3), 3180, 602, RoomType.Quarters, null),
        (new(GameType.AddOn2, 3), 800, 2240, RoomType.Quarters, null),
        (new(GameType.AddOn2, 4), 3487, 352, RoomType.Office, null),
        (new(GameType.AddOn2, 5), 4400, 1345, RoomType.Depot, null),
        (new(GameType.AddOn2, 5), 5040, 1793, RoomType.Depot, null),
        (new(GameType.AddOn2, 5), 5480, 2101, RoomType.Depot, null),
        (new(GameType.AddOn2, 5), 5920, 2409, RoomType.Depot, null)
    ];

    private static readonly (GameLevel Map, AreaKind Kind, int[] Places)[] Readings =
    [
        (new(GameType.Campaign, 2), AreaKind.HallWithRooms, [2, 1, 3, 7, 8, 10, 11]),
        (new(GameType.Campaign, 2), AreaKind.Suite, [4, 5, 6, 9]),
        (new(GameType.Campaign, 3), AreaKind.HallWithRooms, [2, 1, 28]),
        (new(GameType.Campaign, 3), AreaKind.Row, [25, 30, 32, 33, 23]),
        (new(GameType.Campaign, 3), AreaKind.Suite, [3, 4, 5, 6]),
        (new(GameType.Campaign, 3), AreaKind.Suite, [26, 29, 31, 35, 36]),
        (new(GameType.Campaign, 3), AreaKind.HallWithRooms, [27, 34, 39]),
        (new(GameType.Campaign, 3), AreaKind.Ring, [7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 22, 24]),
        (new(GameType.Campaign, 3), AreaKind.Suite, [18, 19, 20, 21]),
        (new(GameType.Campaign, 4), AreaKind.HallWithRooms, [2, 1, 17, 19, 20, 21, 23, 24, 25, 26, 27, 28]),
        (new(GameType.Campaign, 4), AreaKind.DenseBlock, [3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 22]),
        (new(GameType.Campaign, 5), AreaKind.HallWithRooms, [3, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 20]),
        (new(GameType.Campaign, 5), AreaKind.HallWithRooms, [17, 12, 13, 14, 15, 16, 18, 19, 21, 22]),
        (new(GameType.Campaign, 6), AreaKind.HallWithRooms, [2, 1, 11]),
        (new(GameType.Campaign, 6), AreaKind.BigRoom, [6, 3, 4, 5, 7, 8]),
        (new(GameType.Campaign, 6), AreaKind.Suite, [9, 10, 12]),
        (new(GameType.Campaign, 7), AreaKind.HallWithRooms, [2, 1, 13, 14, 16, 17]),
        (new(GameType.Campaign, 7), AreaKind.Suite, [3, 4, 5]),
        (new(GameType.Campaign, 7), AreaKind.DenseBlock, [6, 7, 8, 9, 15]),
        (new(GameType.Campaign, 7), AreaKind.Suite, [11, 12]),
        (new(GameType.Campaign, 7), AreaKind.BigRoom, [10]),
        (new(GameType.Campaign, 8), AreaKind.HallWithRooms, [1, 2, 3, 4]),
        (new(GameType.Campaign, 8), AreaKind.BigRoom, [7]),
        (new(GameType.Campaign, 8), AreaKind.BigRoom, [5, 6]),
        (new(GameType.Campaign, 9), AreaKind.BigRoom, [2, 1]),
        (new(GameType.Campaign, 9), AreaKind.BigRoom, [4, 3]),
        (new(GameType.Campaign, 9), AreaKind.BigRoom, [5]),
        (new(GameType.Campaign, 9), AreaKind.BigRoom, [7, 6]),
        (new(GameType.Campaign, 10), AreaKind.HallWithRooms, [3, 1, 2, 4]),
        (new(GameType.Campaign, 10), AreaKind.Suite, [16, 26, 29]),
        (new(GameType.Campaign, 10), AreaKind.HallWithRooms, [5]),
        (new(GameType.Campaign, 10), AreaKind.Yard, [6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 17, 18, 19, 20, 21, 22, 23, 24, 25, 27, 28]),
        (new(GameType.AddOn, 2), AreaKind.HallWithRooms, [1, 25, 26]),
        (new(GameType.AddOn, 2), AreaKind.HallWithRooms, [5, 6, 7, 8, 21, 22, 24]),
        (new(GameType.AddOn, 2), AreaKind.BigRoom, [3, 4, 23]),
        (new(GameType.AddOn, 2), AreaKind.HallWithRooms, [11, 2, 9, 10, 12]),
        (new(GameType.AddOn, 2), AreaKind.Suite, [13, 14, 15, 16, 17, 18, 19]),
        (new(GameType.AddOn, 2), AreaKind.BigRoom, [20]),
        (new(GameType.AddOn, 3), AreaKind.HallWithRooms, [1]),
        (new(GameType.AddOn, 3), AreaKind.HallWithRooms, [2, 3, 8]),
        (new(GameType.AddOn, 3), AreaKind.BigRoom, [4]),
        (new(GameType.AddOn, 3), AreaKind.Suite, [5, 6]),
        (new(GameType.AddOn, 3), AreaKind.BigRoom, [7]),
        (new(GameType.AddOn, 4), AreaKind.BigRoom, [11]),
        (new(GameType.AddOn, 4), AreaKind.Ring, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12]),
        (new(GameType.AddOn, 5), AreaKind.Suite, [1, 2, 3]),
        (new(GameType.AddOn, 5), AreaKind.BigRoom, [4]),
        (new(GameType.AddOn, 5), AreaKind.BigRoom, [5]),
        (new(GameType.AddOn2, 2), AreaKind.BigRoom, [2, 1, 7, 8, 9, 11]),
        (new(GameType.AddOn2, 2), AreaKind.BigRoom, [3, 10]),
        (new(GameType.AddOn2, 2), AreaKind.HallWithRooms, [4, 5]),
        (new(GameType.AddOn2, 2), AreaKind.BigRoom, [6]),
        (new(GameType.AddOn2, 3), AreaKind.Yard, [1, 2, 3, 4, 5, 6]),
        (new(GameType.AddOn2, 3), AreaKind.Suite, [7, 8, 9, 10, 13, 14, 16, 17, 19]),
        (new(GameType.AddOn2, 3), AreaKind.BigRoom, [12, 11]),
        (new(GameType.AddOn2, 3), AreaKind.BigRoom, [18, 15]),
        (new(GameType.AddOn2, 4), AreaKind.BigRoom, [2, 1]),
        (new(GameType.AddOn2, 4), AreaKind.BigRoom, [3, 4, 8]),
        (new(GameType.AddOn2, 4), AreaKind.Suite, [5, 6, 7]),
        (new(GameType.AddOn2, 5), AreaKind.BigRoom, [2, 1, 21]),
        (new(GameType.AddOn2, 5), AreaKind.Row, [3, 4, 5, 6, 23]),
        (new(GameType.AddOn2, 5), AreaKind.Row, [7, 8, 9, 10, 11, 12, 13, 22]),
        (new(GameType.AddOn2, 5), AreaKind.Yard, [14, 15, 16, 17, 25]),
        (new(GameType.AddOn2, 5), AreaKind.Suite, [18, 19, 20])
    ];

    private RoomAtlas()
    {
    }

    /// <summary>
    /// Gets the rooms in place order.
    /// </summary>
    public required IReadOnlyList<AtlasRoom> Rooms { get; init; }

    /// <summary>
    /// Gets the areas of the level read by eye, or an empty list when the level wasn't read by eye.
    /// </summary>
    public required IReadOnlyList<LevelArea> Areas { get; init; }

    /// <summary>
    /// Reads the rooms of a surveyed level.
    /// </summary>
    /// <param name="survey">The survey of the level.</param>
    /// <param name="edges">The edges of the level's routing grid.</param>
    /// <param name="sprites">The sprites of the level.</param>
    /// <param name="objects">The game objects.</param>
    /// <returns>The atlas of the level.</returns>
    public static RoomAtlas Read(LevelSurvey survey, IReadOnlyDictionary<EdgeKey, EdgeKind> edges, IReadOnlyList<MergedMapSprite> sprites, ObjectTable objects)
    {
        var roles = RoomRoleMap.Measure(survey);
        var finder = new PartFinder(survey.Lattice, edges, objects);
        var pieces = sprites
            .Where(sprite => IsPiece(sprite.Id))
            .Select(sprite => (Sprite: sprite, Place: survey.FindPlace(sprite.Position.X, sprite.Position.Y)))
            .Where(piece => piece.Place != 0)
            .ToLookup(piece => piece.Place, piece => piece.Sprite);
        
        var map = survey.Level;
        var owners = survey.Places
            .SelectMany(place => place.Cells.Select(cell => (Cell: cell, place.Id)))
            .ToDictionary(entry => entry.Cell, entry => entry.Id);
        
        var floors = sprites.Where(sprite => sprite.Id is >= KnownObject.BasementFloor and <= KnownObject.FlatGrass)
            .Select(sprite => (sprite.Id, Place: owners.GetValueOrDefault(survey.Lattice.GetCell(sprite.Position))))
            .Where(floor => floor.Place != 0)
            .ToLookup(floor => floor.Place, floor => floor.Id);
        
        var corrections = new Dictionary<int, (RoomType Type, RoomType? Side)>();
        foreach (var correction in Corrections.Where(correction => correction.Map == map))
        {
            int place = owners.GetValueOrDefault(survey.Lattice.GetCell(correction.X, correction.Y));
            if (place == 0 || roles.GetRole(survey.Places[place - 1]) is RoomRole.Closet or RoomRole.Secret)
            {
                throw new InvalidDataException($"The room type read by eye at {correction.X}, {correction.Y} of {map} lands on no room.");
            }

            corrections[place] = (correction.Type, correction.Side);
        }

        var rooms = new List<AtlasRoom>();
        foreach (var place in survey.Places)
        {
            var held = pieces[place.Id].ToArray();
            var here = held.Select(sprite => (sprite.Id, sprite.Position)).ToArray();
            var (parts, scatter) = finder.Find((map, place.Id), place.Cells, held);
            int desks = CountDesks(here);
            int doors = roles.CountDoors(place.Id);
            var proposed = Propose(place, here, desks, doors);
            bool corrected = corrections.TryGetValue(place.Id, out var correction);
            rooms.Add(new AtlasRoom
            {
                Level = map,
                Place = place,
                Role = GetRole(roles, place, floors[place.Id]),
                Type = corrected ? correction.Type : proposed,
                Side = correction.Side,
                ProposedType = proposed,
                Doors = doors,
                Fill = place.Cells.Count / (float)((place.Cells.Max(cell => cell.U) - place.Cells.Min(cell => cell.U) + 1)
                                                  * (place.Cells.Max(cell => cell.V) - place.Cells.Min(cell => cell.V) + 1)),
                Pieces = here.GroupBy(piece => piece.Id)
                    .OrderBy(group => group.Key)
                    .ToDictionary(group => group.Key, group => group.Count()),
                Desks = desks,
                Parts = parts,
                Scatter = scatter
            });
        }

        var areas = Readings
            .Where(area => area.Map == map)
            .Select(area => new LevelArea(area.Kind, area.Places))
            .ToArray();

        foreach (int place in areas.SelectMany(area => area.Places).Where(place => place < 1 || place > survey.Places.Count || survey.Places[place - 1].Kind is PlaceKind.SecretCloset or PlaceKind.SpawnCloset))
        {
            throw new InvalidDataException($"The area read by eye at place {place} of {map} lands on no room.");
        }

        return new RoomAtlas { Rooms = rooms, Areas = areas };
    }

    /// <summary>
    /// Counts the regular rooms of the atlas, places of kind room that are not passages, closets or secret rooms.
    /// </summary>
    /// <returns>The number of regular rooms.</returns>
    public int CountRegularRooms() => Rooms.Count(room => room is { IsRoom: true, Place.Kind: PlaceKind.Room } && room.Type != RoomType.Passage);

    private static RoomRole GetRole(RoomRoleMap roles, LevelPlace place, IEnumerable<KnownObject> floors)
    {
        var role = roles.GetRole(place);
        if (role is RoomRole.Closet or RoomRole.Secret || place.Kind == PlaceKind.Yard)
        {
            return role;
        }

        var tiles = floors.ToArray();
        return tiles.Length > 0 && tiles.Count(Ground.Contains) >= MinGroundShare * tiles.Length ? RoomRole.Outside : role;
    }

    private static bool IsPiece(KnownObject id) =>
        !NotPieces.Contains(id) && (id is KnownObject.BigComputer or KnownObject.ElectricPanel || (int)id is >= 400 and < 446 || (int)id is >= 663 and <= 678);

    private static int CountDesks((KnownObject Id, Vector3 Position)[] pieces)
    {
        var chairs = pieces
            .Where(piece => piece.Id is KnownObject.Chair or KnownObject.NewChair)
            .Select(piece => piece.Position)
            .ToArray();
        
        var tops = pieces
            .Where(piece => piece.Id.Family == PieceFamily.Computer)
            .Select(piece => piece.Position)
            .ToArray();
        
        return pieces.Count(piece => piece.Id == KnownObject.Table
                                     && (chairs.Any(chair => IsNear(chair, piece.Position, ChairReach)) || tops.Any(top => IsNear(top, piece.Position, ComputerReach))));
    }

    private static bool IsNear(Vector3 one, Vector3 other, float reach) => Vector2.Distance(one.AsVector2(), other.AsVector2()) <= reach;

    private static RoomType Propose(LevelPlace place, (KnownObject Id, Vector3 Position)[] pieces, int desks, int doors)
    {
        if (place.Kind is PlaceKind.SecretCloset or PlaceKind.SpawnCloset)
        {
            return RoomType.Closet;
        }

        if (place.Kind is PlaceKind.Hall or PlaceKind.Corridor)
        {
            return RoomType.Hall;
        }

        int stock = pieces.Count(piece => Stock.Contains(piece.Id));
        var containers = Groups.First(group => group.Type == RoomType.Depot).Ids;
        var stockType = pieces.Any(piece => containers.Contains(piece.Id)) ? RoomType.Depot : RoomType.Storage;
        int cabinets = desks > 0 ? pieces.Count(piece => piece.Id == KnownObject.Cabinet) : 0;
        var best = (Type: RoomType.Office, Score: desks > 0 ? DeskWeight * desks + cabinets : 0);
        foreach ((var type, int weight, int least, var ids) in Groups)
        {
            int count = pieces.Count(piece => ids.Contains(piece.Id) && (piece.Id != KnownObject.Cabinet || desks == 0));
            int stacked = type == stockType ? stock : 0;
            if (count + stacked >= least && count * weight + stacked > best.Score)
            {
                best = (type, count * weight + stacked);
            }
        }

        return best.Score > 0 && pieces.Length >= MinPieces ? best.Type : doors >= 2 ? RoomType.Passage : RoomType.Bare;
    }
}
