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
    private const int PileSpotTries = 12;
    private const float PileSpotStart = 0.05f;
    private const float PileSpotSpread = 0.9f;
    private const float PileClearance = 0.15f;
    private const float PileStep = 15;
    private const float CashReach = 60;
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
    private ILookup<Point, Vector2> _solids = Enumerable.Empty<Vector2>().ToLookup(GetBucket);

    private static Point GetBucket(Vector2 point) => new((int)MathF.Floor(point.X / CashReach), (int)MathF.Floor(point.Y / CashReach));

    private static bool IsCloset(Room room) => (room.Role & (RoomRole.Closet | RoomRole.Secret)) != 0;

    private void PlacePickups()
    {
        _solids = _structure.Writer.Sprites
            .Where(sprite => sprite.Position.Z <= 0 && sprite.Id.PickupCategory is null && !KnownObject.Floors.Contains(sprite.Id) && _objects.Contains(sprite.Id) && _objects[sprite.Id].IsSolid)
            .Select(sprite => sprite.Position.AsVector2())
            .ToLookup(GetBucket);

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

        var quotas = items
            .Concat(_brief.Weapons)
            .CountBy(item => item.PickupCategory!.Value)
            .ToDictionary(pair => pair.Key, pair => (int)MathF.Round(pair.Value * _model.Economy.CrateShares[pair.Key]));

        foreach (var weapon in _brief.Weapons)
        {
            if (!_brief.NewWeapons.Contains(weapon) || !HideWeapon(weapon, items))
            {
                items.Add(weapon);
            }
        }

        var closets = _level.Rooms.Where(room => (room.Role.HasFlag(RoomRole.Secret) || room.Role.HasFlag(RoomRole.Closet) && _rng.NextSingle() < _model.Economy.StockedSpawnClosets) && _roomCells.ContainsKey(room.Id));
        foreach (var closet in closets.ToArray())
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
                LayPile(heap.AsSpan(taken, size).ToArray(), _pickupRooms, _pickupWeights);
                taken += size;
            }
        }
    }

    private bool PlaceIn(KnownObject id, IEnumerable<Point> cells, bool shouldTake = true) => _placer.TryPlace(id, _placer.GetSpots(cells), out _, default(Angle), shouldTake: shouldTake);

    private bool HideWeapon(KnownObject weapon, List<KnownObject> items)
    {
        var hiding = _level.Rooms.Where(room => _roomCells.ContainsKey(room.Id) && (room.Role.HasFlag(RoomRole.Secret) || !room.Role.HasFlag(RoomRole.Closet) && !_onTour.Contains(room.Id))).ToArray();
        var others = _pickupRooms.Where(room => room.Id != _flow.Start && !hiding.Contains(room)).ToArray();
        _rng.Shuffle(hiding);
        _rng.Shuffle(others);
        int ammo = items.IndexOf(weapon.WeaponAmmo!.Value);
        foreach (var room in hiding.Concat(others))
        {
            var cells = GetFree(room);
            var walk = cells.Length == 0 ? [] : _occupancy.TraceWalk(cells.MinBy(cell => _occupancy.Distance.GetValueOrDefault(cell, int.MaxValue))).ToArray();
            int branch = GetBranchOrder(room, walk);
            var before = walk.Where(cell => IsOnTourBefore(cell, branch) && _occupancy.IsFree(cell)).ToArray();
            before = before.Length > 0 ? before : _onTour.Where(id => _flow.Order.GetValueOrDefault(id, int.MaxValue) < branch && _roomCells.ContainsKey(id)).SelectMany(id => _roomCells[id]).Where(_occupancy.IsFree).ToArray();
            var earlier = before.Skip(before.Length / 2).ToArray();
            var open = cells.Where(cell => IsOpenFor(weapon, cell)).ToArray();
            if (open.Length == 0 || ammo >= 0 && before.Length == 0)
            {
                continue;
            }

            if (ammo >= 0)
            {
                if (!PlaceIn(items[ammo], earlier) && !PlaceIn(items[ammo], before))
                {
                    continue;
                }

                items.RemoveAt(ammo);
                ammo = -1;
            }

            if (PlaceIn(weapon, open))
            {
                return true;
            }
        }

        return false;
    }

    private int GetBranchOrder(Room room, Point[] walk)
    {
        if (_onTour.Contains(room.Id))
        {
            return _flow.Order.GetValueOrDefault(room.Id);
        }

        int branch = walk.Select(cell => _structure.Cells.GetValueOrDefault(cell, -1)).FirstOrDefault(id => id >= 0 && _onTour.Contains(id), -1);
        return branch < 0 ? 0 : _flow.Order.GetValueOrDefault(branch);
    }

    private bool IsOnTourBefore(Point cell, int order)
    {
        int room = _structure.Cells.GetValueOrDefault(cell, -1);
        return room >= 0 && _onTour.Contains(room) && _flow.Order.GetValueOrDefault(room, int.MaxValue) < order;
    }

    private bool IsOpenFor(KnownObject id, Point cell)
    {
        var spot = _occupancy.FindSpot(cell, _rng);
        return spot is not null && _occupancy.CanPlace(id, spot.Value, _occupancy.GetRestingHeight(id));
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
            else if (!PlaceIn(items[chosen], cells, false))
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
                if (!_placer.TryPlace(cash, _placer.GetSpots(cells).Where(IsBySolid).ToArray(), out _, default(Angle), shouldTake: false))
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

    private bool LayPile(KnownObject[] heap, Room[] rooms, float[] weights)
    {
        var spot = DrawRandom(_model.Economy.PileSpots[heap[0].PickupCategory!.Value]);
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
        bool isCash = heap[0].PickupCategory == ItemCategory.Money;
        bool isCloset = IsCloset(room);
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
            var point = FindPileSpot(cell);
            if (point is null || !CanPileAt(point.Value, isCloset, isCash) || !CanPlaceAll(heap, point.Value))
            {
                continue;
            }

            _laid.Clear();
            foreach (var id in heap)
            {
                var at = FindPileOffset(id, point.Value, scale, spot, _laid, isCloset, isCash);
                if (at is null)
                {
                    break;
                }

                _laid.Add(at.Value);
            }

            if (_laid.Count < heap.Length)
            {
                continue;
            }

            for (int i = 0; i < heap.Length; i++)
            {
                _placer.CommitObject(heap[i], _laid[i], _occupancy.GetRestingHeight(heap[i]), default(Angle), default, null);
            }

            _occupancy.Taken.Add(cell);
            return true;
        }

        return false;
    }

    private bool CanPileAt(Vector2 at, bool isCloset, bool isCash) => (isCloset || _occupancy.IsVisible(at)) && (!isCash || IsBySolid(at));

    private bool CanPlaceAll(ReadOnlySpan<KnownObject> heap, Vector2 point)
    {
        foreach (var id in heap)
        {
            if (!_occupancy.CanPlace(id, point, 0))
            {
                return false;
            }
        }

        return true;
    }

    private Vector2? FindPileOffset(KnownObject id, Vector2 origin, float scale, PartSpot? spot, List<Vector2> laid, bool isCloset, bool isCash)
    {
        Vector2? fallback = null;
        foreach (var offset in PileOffsets)
        {
            var candidate = origin + offset * scale;
            bool isPreferred = spot is null or PartSpot.Center || GetSpot(_structure.Grid.GetCell(candidate)) == spot;
            if (!isPreferred && fallback is not null)
            {
                continue;
            }

            if (_occupancy.GetClearance(candidate) < PileClearance || !CanPileAt(candidate, isCloset, isCash)
                || !_occupancy.CanPlace(id, candidate, 0) || Occupancy.IsNearAny(laid, candidate, Occupancy.PickupGap))
            {
                continue;
            }

            if (isPreferred)
            {
                return candidate;
            }

            fallback = candidate;
        }

        return fallback;
    }

    private Vector2? FindPileSpot(Point cell)
    {
        for (int i = 0; i < PileSpotTries; i++)
        {
            var point = _structure.Grid.ToWorld(new Vector2(cell.X + PileSpotStart + PileSpotSpread * _rng.NextSingle(), cell.Y + PileSpotStart + PileSpotSpread * _rng.NextSingle()));
            if (_occupancy.GetClearance(point) >= PileClearance)
            {
                return point;
            }
        }

        return null;
    }

    private bool IsBySolid(Vector2 point)
    {
        var bucket = GetBucket(point);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (_solids[new Point(bucket.X + dx, bucket.Y + dy)].Any(solid => Vector2.Distance(solid, point) <= CashReach))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private PartSpot GetSpot(Point cell)
    {
        bool isRightBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 0));
        bool isLeftBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 1));
        bool isLowerBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 2));
        bool isUpperBlocked = _occupancy.IsBlocking(GridEdge.Of(cell, 3));
        bool isCorner = (isRightBlocked || isLeftBlocked) && (isLowerBlocked || isUpperBlocked);
        return isCorner ? PartSpot.Corner : isRightBlocked || isLeftBlocked || isLowerBlocked || isUpperBlocked ? PartSpot.Wall : PartSpot.Center;
    }

    private T DrawRandom<T>(IReadOnlyList<T> sample) => sample[_rng.Next(sample.Count)];

    private float DrawScale(int count) => count < 2 ? 1 : _rng.NextWeighted(PileGaps) / PileStep;

}
