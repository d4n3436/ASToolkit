using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Stages;

internal sealed partial class ContentStage
{
    private const int PileRoomTries = 4;
    private const int ClosetTries = 3;
    private const float PileStep = 15;
    private static readonly ItemCategory[] Categories = [ItemCategory.Weapon, ItemCategory.Ammo, ItemCategory.Armor, ItemCategory.Health, ItemCategory.Money, ItemCategory.Implant, ItemCategory.Bonus];
    private static readonly Dictionary<int, float> PooledPileSizes = new() { [1] = 82, [2] = 62, [3] = 6, [4] = 6, [5] = 1, [6] = 1, [7] = 1, [12] = 1 };
    private static readonly Dictionary<ItemCategory, Dictionary<int, float>> PileSizes = new()
    {
        [ItemCategory.Health] = new() { [1] = 43, [2] = 17, [3] = 4, [4] = 1 },
        [ItemCategory.Armor] = new() { [1] = 10 },
        [ItemCategory.Ammo] = new() { [1] = 20, [2] = 40, [3] = 2, [4] = 2, [5] = 1, [7] = 1 },
        [ItemCategory.Money] = new() { [1] = 7, [2] = 4, [4] = 1, [6] = 1 }
    };

    private static readonly Dictionary<int, float> PileGaps = new() { [17] = 2, [19] = 6, [21] = 7, [22] = 10, [23] = 3, [24] = 21, [25] = 17, [26] = 25, [27] = 12, [28] = 17, [29] = 8, [30] = 4, [31] = 17, [32] = 2, [33] = 9, [34] = 10, [36] = 9, [37] = 8, [38] = 2, [39] = 3, [40] = 4 };

    private static readonly Vector2[] PileOffsets =
    [
        new(0, 0), new(15, 0), new(-15, 0), new(-8, -13), new(8, -13), new(8, 13), new(-8, 13),
        new(-22, -13), new(22, -13), new(22, 13), new(-22, 13), new(0, -26), new(0, 26), new(30, 0), new(-30, 0), new(-15, -26), new(15, -26), new(15, 26), new(-15, 26)
    ];

    private HashSet<int> _onTour = [];
    private Room[] _pickupRooms = [];
    private float[] _pickupWeights = [];

    private static bool IsCloset(Room room) => (room.Role & (RoomRole.Closet | RoomRole.Secret)) != 0;

    private void PlacePickups()
    {
        _placer.IndexSolids(_structure.Writer.Sprites
            .Where(sprite => sprite.Position.Z <= 0 && sprite.Id.PickupCategory is null && !KnownObject.Floors.Contains(sprite.Id) && _objects.Contains(sprite.Id) && _objects[sprite.Id].IsSolid)
            .Select(sprite => sprite.Position.AsVector2()));

        int[] targets = _level.Rooms
            .Where(room => (room.Role & (RoomRole.Key | RoomRole.GateRoom | RoomRole.Trigger | RoomRole.End)) != 0 && _roomCells.ContainsKey(room.Id))
            .Select(room => room.Id)
            .Concat(_sites.Select(site => site.Room.Id))
            .ToArray();

        _onTour = targets
            .SelectMany(room => _occupancy.TraceWalk(_roomCells[room].Where(_occupancy.Distance.ContainsKey).DefaultIfEmpty(_start).MaxBy(cell => _occupancy.Distance.GetValueOrDefault(cell))))
            .Select(cell => _structure.Cells.GetValueOrDefault(cell, -1))
            .Concat(targets)
            .Append(_flow.Start)
            .ToHashSet();

        _pickupRooms = _level.Rooms.Where(room => !IsCloset(room) && _roomCells.TryGetValue(room.Id, out var cells) && cells.Any(_occupancy.Distance.ContainsKey)).ToArray();
        _pickupWeights = _pickupRooms.Select(room => _roomCells[room.Id].Length * (_onTour.Contains(room.Id) ? 1 : _model.Economy.OffTourWeight)).ToArray();
        var items = Budget.Items
            .Where(pair => pair.Key != KnownObject.Dynamite)
            .OrderBy(pair => pair.Key)
            .SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value))
            .ToList();

        var stocked = items.Concat(_brief.Weapons).ToArray();
        var quotas = Categories
            .Where(category => stocked.Any(item => item.PickupCategory == category))
            .ToDictionary(category => category, category => (int)MathF.Round(stocked.Count(item => item.PickupCategory == category) * _model.Economy.CrateShares[category]));

        foreach (var weapon in _brief.Weapons)
        {
            if (!_brief.NewWeapons.Contains(weapon) || !HideWeapon(weapon))
            {
                items.Add(weapon);
            }
        }

        foreach (var closet in _level.Rooms.Where(room => (room.Role.HasFlag(RoomRole.Secret) || room.Role.HasFlag(RoomRole.Closet) && _rng.NextSingle() < _model.Economy.StockedSpawnClosets) && _roomCells.ContainsKey(room.Id)).ToArray())
        {
            StockCloset(closet, items);
        }

        FillCrates(items, quotas);
        foreach (var category in Categories)
        {
            var heap = items.Where(item => item.PickupCategory == category).ToArray();
            _rng.Shuffle(heap);
            for (int taken = 0; taken < heap.Length;)
            {
                int size = Math.Min(heap.Length - taken, _rng.NextWeighted(PileSizes.GetValueOrDefault(category, PooledPileSizes)));
                LayPile(category, heap.AsSpan(taken, size).ToArray(), _pickupRooms, _pickupWeights);
                taken += size;
            }
        }
    }

    private bool HideWeapon(KnownObject weapon)
    {
        var hiding = _level.Rooms.Where(room => _roomCells.ContainsKey(room.Id) && (room.Role.HasFlag(RoomRole.Secret) || !room.Role.HasFlag(RoomRole.Closet) && !_onTour.Contains(room.Id))).ToArray();
        var others = _pickupRooms.Where(room => room.Id != _flow.Start && !hiding.Contains(room)).ToArray();
        _rng.Shuffle(hiding);
        _rng.Shuffle(others);
        foreach (var room in hiding.Concat(others))
        {
            if (_placer.PlaceInAnyCell(weapon, GetFree(room).Where(cell => _placer.CanPlaceIn(weapon, cell)), PlacementOptions.TakeCell))
                return true;
        }

        return false;
    }

    private void StockCloset(Room closet, List<KnownObject> items)
    {
        var cells = _roomCells[closet.Id];
        int size = DrawRandom(_model.Economy.ClosetSizes);
        var stash = new List<KnownObject>();
        for (int placed = 0, tries = 0; placed < size && tries < size * ClosetTries; tries++)
        {
            var category = DrawRandom(_model.Economy.ClosetItems);
            int[] matching = Enumerable.Range(0, items.Count)
                .Where(index => items[index].PickupCategory == category)
                .ToArray();

            matching = matching.Length > 0 ? matching : Enumerable.Range(0, items.Count).Where(index => items[index] == KnownObject.Money).ToArray();
            matching = matching.Length > 0 ? matching : Enumerable.Range(0, items.Count).Where(index => !items[index].IsWeapon).ToArray();
            if (matching.Length == 0)
            {
                return;
            }

            int chosen = matching[_rng.Next(matching.Length)];
            if (items[chosen] == KnownObject.Money)
            {
                stash.Add(items[chosen]);
            }
            else if (!_placer.PlaceInAnyCell(items[chosen], cells, PlacementOptions.None))
            {
                continue;
            }

            items.RemoveAt(chosen);
            placed++;
        }

        if (stash.Count > 0 && !PlacePile(closet, stash.ToArray(), null, DrawScale(stash.Count)))
        {
            foreach (var cash in stash)
            {
                if (!_placer.PlaceInAnyCell(cash, cells, PlacementOptions.BySolid))
                {
                    items.Add(cash);
                }
            }
        }
    }

    private void FillCrates(List<KnownObject> items, Dictionary<ItemCategory, int> quotas)
    {
        var sprites = _structure.Writer.Sprites;
        int[] crates = Enumerable.Range(0, sprites.Count)
            .Where(index => sprites[index].Id == KnownObject.Crate && CratePayload.GetItem(sprites[index].Payload.Span) == 0)
            .ToArray();

        _rng.Shuffle(crates);
        var loot = new List<int>();
        foreach (var category in Categories)
        {
            int[] ofCategory = Enumerable.Range(0, items.Count)
                .Where(index => items[index].PickupCategory == category)
                .ToArray();

            _rng.Shuffle(ofCategory);
            loot.AddRange(ofCategory.Take(quotas.GetValueOrDefault(category)));
        }

        int[] chosen = loot.ToArray();
        _rng.Shuffle(chosen);
        chosen = chosen
            .Take(crates.Length)
            .OrderDescending()
            .ToArray();

        for (int next = 0; next < chosen.Length; next++)
        {
            sprites[crates[next]] = sprites[crates[next]] with { Payload = CratePayload.Create(items[chosen[next]]) };
            items.RemoveAt(chosen[next]);
        }
    }

    private bool LayPile(ItemCategory category, KnownObject[] heap, Room[] rooms, float[] weights)
    {
        var spot = DrawRandom(_model.Economy.PileSpots[category]);
        float scale = DrawScale(heap.Length);
        for (int tries = 0; tries < PileRoomTries; tries++)
        {
            if (PlacePile(rooms[_rng.NextWeighted(weights)], heap, spot, scale))
            {
                return true;
            }
        }

        int[] byWeight = Enumerable.Range(0, rooms.Length)
            .OrderByDescending(index => weights[index])
            .ToArray();

        return byWeight.Any(index => PlacePile(rooms[index], heap, spot, scale)) || byWeight.Any(index => PlacePile(rooms[index], heap, null, scale));
    }

    private bool PlacePile(Room room, KnownObject[] heap, PartSpot? spot, float scale)
    {
        bool isCloset = IsCloset(room);
        var options = PlacementOptions.Clear | (isCloset ? PlacementOptions.None : PlacementOptions.Seen) | (heap[0].PickupCategory == ItemCategory.Money ? PlacementOptions.BySolid : PlacementOptions.None);
        _pileCells.Clear();
        foreach (var cell in _roomCells[room.Id])
        {
            if (!_occupancy.Taken.Contains(cell) && (isCloset || _occupancy.Distance.ContainsKey(cell)) && (spot is null || GetSpot(cell) == spot))
            {
                _pileCells.Add(cell);
            }
        }

        var order = CollectionsMarshal.AsSpan(_pileCells);
        _rng.Shuffle(order);
        foreach (var cell in order)
        {
            var origin = _placer.FindSpot(cell, PlacementOptions.Clear);
            if (origin is null || !_placer.IsAccepted(origin.Value, options) || !heap.All(id => _occupancy.CanPlace(id, origin.Value, 0)))
            {
                continue;
            }

            var points = PileOffsets
                .Select(offset => origin.Value + offset * scale)
                .OrderBy(point => spot is null or PartSpot.Center || GetSpot(_structure.Grid.GetCell(point)) == spot ? 0 : 1)
                .ToArray();

            if (_placer.PlaceWholeGroup(heap, points, options))
            {
                _occupancy.Taken.Add(cell);
                return true;
            }
        }

        return false;
    }

    private PartSpot GetSpot(Point cell)
    {
        bool isXBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 0)) || _occupancy.IsBlocking(GridEdge.Of(cell, 1));
        bool isYBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 2)) || _occupancy.IsBlocking(GridEdge.Of(cell, 3));
        return isXBlocked && isYBlocked ? PartSpot.Corner : isXBlocked || isYBlocked ? PartSpot.Wall : PartSpot.Center;
    }

    private T DrawRandom<T>(IReadOnlyList<T> sample) => sample[_rng.Next(sample.Count)];

    private float DrawScale(int count) => count < 2 ? 1 : _rng.NextWeighted(PileGaps) / PileStep;

}
