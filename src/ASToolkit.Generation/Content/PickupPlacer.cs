using System.Drawing;
using ASToolkit.Generation.Geometry;
using ASToolkit.Formats;
using ASToolkit.Generation.Layout;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Rooms;
using ASToolkit.Core;

namespace ASToolkit.Generation.Content;

internal sealed class PickupPlacer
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
    private static readonly (int Item, float Weight)[] PooledPileSizes = [(1, 82), (2, 62), (3, 6), (4, 6), (5, 1), (6, 1), (7, 1), (12, 1)];
    private static readonly Dictionary<ItemCategory, (int Item, float Weight)[]> PileSizes = new()
    {
        [ItemCategory.Health] = [(1, 43), (2, 17), (3, 4), (4, 1)],
        [ItemCategory.Armor] = [(1, 10)],
        [ItemCategory.Ammo] = [(1, 20), (2, 40), (3, 2), (4, 2), (5, 1), (7, 1)],
        [ItemCategory.Money] = [(1, 7), (2, 4), (4, 1), (6, 1)]
    };

    private static readonly (int Item, float Weight)[] PileGaps =
    [
        (17, 2), (19, 6), (21, 7), (22, 10), (23, 3), (24, 21), (25, 17), (26, 25), (27, 12), (28, 17), (29, 8), (30, 4), (31, 17), (32, 2), (33, 9), (34, 10), (36, 9),
        (37, 8), (38, 2), (39, 3), (40, 4)
    ];

    private static readonly PointF[] PileOffsets =
    [
        new(0, 0), new(15, 0), new(-15, 0), new(-8, -13), new(8, -13), new(8, 13), new(-8, 13),
        new(-22, -13), new(22, -13), new(22, 13), new(-22, 13), new(0, -26), new(0, 26), new(30, 0), new(-30, 0), new(-15, -26), new(15, -26), new(15, 26), new(-15, 26)
    ];

    private readonly PlacementContext _ctx;
    private readonly EconomyModel _model;
    private readonly HashSet<int> _onTour;
    private readonly PlanRegion[] _rooms;
    private readonly float[] _weights;
    private readonly ILookup<Point, PointF> _solids;

    public PickupPlacer(PlacementContext ctx, EconomyModel model)
    {
        _ctx = ctx;
        _model = model;
        _solids = ctx.Map.Sprites
            .Where(sprite => sprite.Position.Z <= 0 && sprite.Id.PickupCategory is null && !KnownObject.Floors.Contains(sprite.Id) && ctx.Objects.GetBlocking(sprite.Id) == BlockingClass.Solid)
            .Select(sprite => new PointF(sprite.Position.X, sprite.Position.Y))
            .ToLookup(GetBucket);
        _onTour = ctx.Plan.Stations
            .Select(station => ctx.GetRegionCells(station).Where(ctx.Distance.ContainsKey).DefaultIfEmpty().MinBy(cell => ctx.Distance.GetValueOrDefault(cell)))
            .SelectMany(ctx.TraceWalk)
            .Where(ctx.Layout.Cells.ContainsKey)
            .Select(cell => ctx.Layout.Cells[cell])
            .Concat(ctx.Plan.Stations.Select(station => station.Id))
            .ToHashSet();

        _rooms = ctx.Plan.Regions
            .Where(region => region.Kind is not (RegionKind.SecretCloset or RegionKind.SpawnCloset) && ctx.GetRegionCells(region).Any(ctx.Distance.ContainsKey))
            .ToArray();

        _weights = _rooms.Select(room => ctx.GetRegionCells(room).Count * (_onTour.Contains(room.Id) ? 1 : model.OffTourWeight.Value)).ToArray();
    }

    public void Place(LevelBudget budget)
    {
        var items = budget.Items
            .Where(pair => pair.Key != KnownObject.Dynamite)
            .OrderBy(pair => pair.Key)
            .SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value))
            .ToList();

        var quotas = items
            .Concat(budget.Weapons)
            .CountBy(item => item.PickupCategory!.Value)
            .ToDictionary(pair => pair.Key, pair => (int)MathF.Round(pair.Value * _model.CrateShares[pair.Key].Value));

        foreach (var weapon in budget.Weapons)
        {
            if (!_ctx.Brief.NewWeapons.Contains(weapon) || !HideWeapon(weapon, items))
            {
                items.Add(weapon);
            }
        }

        var closets = _ctx.Plan.Regions.Where(region => region.Kind == RegionKind.SecretCloset
            || region.Kind == RegionKind.SpawnCloset && _ctx.Rng.NextSingle() < _model.StockedSpawnClosets.Value).ToArray();
        foreach (var closet in closets)
        {
            StockCloset(closet, items);
        }

        FillCrates(items, quotas);
        foreach (var category in Categories)
        {
            var heap = items.Where(item => item.PickupCategory == category).ToArray();
            _ctx.Rng.Shuffle(heap);
            for (int taken = 0; taken < heap.Length;)
            {
                int size = Math.Min(heap.Length - taken, DrawWeighted(PileSizes.GetValueOrDefault(category, PooledPileSizes)));
                LayPile(heap.AsSpan(taken, size).ToArray(), _rooms, _weights);
                taken += size;
            }
        }
    }

    private static Point GetBucket(PointF point) => new((int)MathF.Floor(point.X / CashReach), (int)MathF.Floor(point.Y / CashReach));

    // Lays a new weapon off the walks to the objectives or in a secret closet, and otherwise past the start
    private bool HideWeapon(KnownObject weapon, List<KnownObject> items)
    {
        var hiding = _ctx.Plan.Regions
            .Where(region => region.Kind == RegionKind.SecretCloset || region.Kind != RegionKind.SpawnCloset && !_onTour.Contains(region.Id))
            .ToArray();

        var others = _rooms.Where(room => room != _ctx.Plan.Stations[0] && !hiding.Contains(room)).ToArray();
        _ctx.Rng.Shuffle(hiding);
        _ctx.Rng.Shuffle(others);
        int ammo = items.IndexOf(weapon.WeaponAmmo!.Value);
        foreach (var region in hiding.Concat(others))
        {
            var cells = _ctx.GetFreeCells(region);
            var walk = cells.Length == 0 ? [] : _ctx.TraceWalk(cells.MinBy(cell => _ctx.Distance[cell])).ToArray();
            var earlier = walk
                .Skip(walk.Length / 2)
                .Where(cell => _ctx.Layout.Cells.GetValueOrDefault(cell, -1) != region.Id && _ctx.IsFree(cell))
                .ToArray();

            var open = cells.Where(cell => IsOpenFor(weapon, cell)).ToArray();
            if (open.Length == 0 || ammo >= 0 && earlier.Length == 0)
            {
                continue;
            }

            var before = walk
                .Where(cell => _ctx.Layout.Cells.GetValueOrDefault(cell, -1) != region.Id && _ctx.IsFree(cell))
                .ToArray();

            if (ammo >= 0)
            {
                if ((_ctx.Place(earlier, items[ammo], dir: 0) ?? _ctx.Place(before, items[ammo], dir: 0)) is null)
                {
                    continue;
                }

                items.RemoveAt(ammo);
                ammo = -1;
            }

            if (_ctx.Place(open, weapon, dir: 0) is not null)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOpenFor(KnownObject id, Cell cell)
    {
        var spot = _ctx.FindSpot(cell);
        return spot is not null && _ctx.Occupancy.Fits(id, spot.Value, _ctx.GetRestingHeight(id));
    }

    private void StockCloset(PlanRegion closet, List<KnownObject> items)
    {
        var cells = _ctx.GetRegionCells(closet);
        int size = Draw(_model.ClosetSizes.Value);
        var stash = new List<KnownObject>();
        for (int placed = 0, tries = 0; placed < size && tries < size * ClosetTries; tries++)
        {
            var category = Draw(_model.ClosetItems.Value);
            int[] matching = Enumerable.Range(0, items.Count).Where(index => items[index].PickupCategory == category).ToArray();
            if (matching.Length == 0)
            {
                matching = Enumerable.Range(0, items.Count).Where(index => items[index] == KnownObject.Money).ToArray();
            }

            if (matching.Length == 0)
            {
                matching = Enumerable.Range(0, items.Count).Where(index => !items[index].IsWeapon).ToArray();
            }

            if (matching.Length == 0)
            {
                return;
            }

            int chosen = matching[_ctx.Rng.Next(matching.Length)];
            if (items[chosen] == KnownObject.Money)
            {
                stash.Add(items[chosen]);
            }
            else if (_ctx.Place(cells, items[chosen], dir: 0, take: false) is null)
            {
                continue;
            }

            items.RemoveAt(chosen);
            placed++;
        }

        if (stash.Count > 0 && !PlacePile(closet, stash.ToArray(), null, DrawScale(stash.Count)))
        {
            items.AddRange(stash.Where(cash => _ctx.Place(cells, cash, dir: 0, take: false, accepts: IsBySolid) is null));
        }
    }

    private void FillCrates(List<KnownObject> items, Dictionary<ItemCategory, int> quotas)
    {
        int[] crates = Enumerable.Range(0, _ctx.Map.Sprites.Count)
            .Where(index => _ctx.Map.Sprites[index].Id == KnownObject.Crate && KnownObject.GetCrateItem(_ctx.Map.Sprites[index].Payload) == 0)
            .ToArray();

        _ctx.Rng.Shuffle(crates);
        var loot = new List<int>();
        foreach (var category in Categories)
        {
            int[] ofCategory = Enumerable.Range(0, items.Count).Where(index => items[index].PickupCategory == category).ToArray();
            _ctx.Rng.Shuffle(ofCategory);
            loot.AddRange(ofCategory.Take(quotas.GetValueOrDefault(category)));
        }

        int[] chosen = loot.ToArray();
        _ctx.Rng.Shuffle(chosen);
        chosen = chosen.Take(crates.Length).OrderDescending().ToArray();
        for (int next = 0; next < chosen.Length; next++)
        {
            _ctx.Map.Sprites[crates[next]] = _ctx.Map.Sprites[crates[next]] with { Payload = KnownObject.CreateCratePayload(items[chosen[next]]) };
            items.RemoveAt(chosen[next]);
        }
    }

    private bool LayPile(KnownObject[] heap, PlanRegion[] rooms, float[] weights)
    {
        var spots = _model.PileSpots[heap[0].PickupCategory!.Value].Value;
        var spot = Draw(spots);
        float scale = DrawScale(heap.Length);
        for (int tries = 0; tries < PileRoomTries; tries++)
        {
            if (PlacePile(rooms[_ctx.Rng.NextWeighted(weights)], heap, spot, scale))
            {
                return true;
            }
        }

        int[] byWeight = Enumerable.Range(0, rooms.Length).OrderByDescending(index => weights[index]).ToArray();
        return byWeight.Any(index => PlacePile(rooms[index], heap, spot, scale)) || byWeight.Any(index => PlacePile(rooms[index], heap, null, scale));
    }

    private bool PlacePile(PlanRegion room, KnownObject[] heap, PartSpot? spot, float scale)
    {
        bool isCash = heap[0].PickupCategory == ItemCategory.Money;
        bool isCloset = room.Kind is RegionKind.SecretCloset or RegionKind.SpawnCloset;
        var cells = _ctx.GetRegionCells(room)
            .Where(c => !_ctx.Taken.Contains(c) && (isCloset || _ctx.Distance.ContainsKey(c)) && (spot is null || GetSpot(c) == spot))
            .Select(c => (Cell: c, Point: FindPileSpot(c)))
            .Where(p => p.Point is not null && Allows(p.Point.Value) && heap.All(id => _ctx.Occupancy.Fits(id, p.Point.Value, 0)))
            .ToArray();

        _ctx.Rng.Shuffle(cells);
        foreach (var (cell, point) in cells)
        {
            var origin = point!.Value;
            var laid = new List<PointF>();
            foreach (var id in heap)
            {
                var at = PileOffsets
                    .Select(offset => new PointF(origin.X + offset.X * scale, origin.Y + offset.Y * scale))
                    .Where(at => IsClearOfWalls(at.X, at.Y) && Allows(at) && _ctx.Occupancy.Fits(id, at, 0) && laid.All(other => other.DistanceTo(at) >= LevelOccupancy.PickupGap))
                    .OrderBy(at => spot is null or PartSpot.Center || GetSpot(_ctx.Layout.Lattice.GetCell(at)) == spot ? 0 : 1)
                    .Cast<PointF?>()
                    .FirstOrDefault();

                if (at is null)
                {
                    break;
                }

                laid.Add(at.Value);
            }

            if (laid.Count < heap.Length)
            {
                continue;
            }

            for (int i = 0; i < heap.Length; i++)
            {
                _ctx.Map.Add(heap[i], laid[i].X, laid[i].Y, _ctx.GetRestingHeight(heap[i]), 0, unique: false);
                _ctx.Occupancy.Add(heap[i], laid[i], _ctx.GetRestingHeight(heap[i]));
            }

            _ctx.Taken.Add(cell);
            return true;
        }

        return false;

        bool Allows(PointF at) => (isCloset || _ctx.IsVisible(at)) && (!isCash || IsBySolid(at));
    }

    private PointF? FindPileSpot(Cell cell)
    {
        for (int i = 0; i < PileSpotTries; i++)
        {
            var point = _ctx.Layout.Lattice.ToWorld(cell.U + PileSpotStart + PileSpotSpread * _ctx.Rng.NextSingle(), cell.V + PileSpotStart + PileSpotSpread * _ctx.Rng.NextSingle());
            if (IsClearOfWalls(point.X, point.Y))
            {
                return point;
            }
        }

        return null;
    }

    private bool IsBySolid(PointF point)
    {
        var bucket = GetBucket(point);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (_solids[new Point(bucket.X + dx, bucket.Y + dy)].Any(solid => solid.DistanceTo(point) <= CashReach))
                    return true;
            }
        }

        return false;
    }

    private bool IsClearOfWalls(float x, float y)
    {
        (float u, float v) = _ctx.Layout.Lattice.ToLattice(x, y);
        return _ctx.Layout.Edges.MeasureClearance(u, v) >= PileClearance;
    }

    private PartSpot GetSpot(Cell cell)
    {
        var sides = _ctx.Layout.Edges.GetWalledSides(cell, _ctx.Layout.Cells.ContainsKey, static kind => kind.IsClosed);
        return sides.IsCorner ? PartSpot.Corner : sides != WallSides.None ? PartSpot.Wall : PartSpot.Center;
    }

    private T Draw<T>(IReadOnlyList<T> sample) => sample[_ctx.Rng.Next(sample.Count)];

    private float DrawScale(int count) => count < 2 ? 1 : DrawWeighted(PileGaps) / PileStep;

    private T DrawWeighted<T>((T Item, float Weight)[] table) => table[_ctx.Rng.NextWeighted(table.Select(entry => entry.Weight).ToArray())].Item;

}
