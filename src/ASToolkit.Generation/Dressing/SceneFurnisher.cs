using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Geometry;
using ASToolkit.Generation.Layout;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Rooms;
using static ASToolkit.Generation.Dressing.FurnitureGrammar;
using static ASToolkit.Generation.Dressing.RoomGeometry;
using ASToolkit.Core;

namespace ASToolkit.Generation.Dressing;

internal sealed class SceneFurnisher
{
    private const float MinStep = 0.5f;
    private const int Tries = 12;
    private const int GridTries = 60;
    private const int HeapTries = 3;
    private const int LongRow = 5;
    private const float TierGap = 3;
    private const float SpotGap = 0.1f;
    private const int GrowTries = 40;
    private const int SceneTries = 48;
    private const int WallSteps = 8;
    private const float OpeningReach = 3;
    private const float SquareRatio = 1.25f;
    private const float MiddleSlack = 1.5f;
    private const float SeatSlack = 0.3f;
    private const float SeatReach = 0.7f;
    private const float FrontSpan = 60;
    private static readonly RoomProgram EmptyProgram = new([[0, 0], [0, 0], [0, 0], [0, 0]], false, 0, [], []);

    private readonly FurnitureGrammar _grammar;
    private readonly ObjectTable _objects;
    private readonly bool _campaign;
    private readonly Random _rng;
    private readonly FineLayout _layout;
    private readonly LevelOccupancy _occupancy;
    private readonly IReadOnlySet<Cell> _reserved;
    private readonly WallClearanceTable _clearance;
    private readonly float _sizeShare;
    private readonly bool _rubble;
    private readonly WallSet _wallSet;
    private readonly List<DecorObject> _placed = [];

    private RoomGeometry _room = null!;
    private RoomProgram _program = null!;
    private HashSet<Cell> _blocked = [];
    private HashSet<Cell>? _reachable;
    private List<(PointF Point, KnownObject Id, Angle Direction, RectangleF Box)> _floor = [];
    private RoomType? _type;
    private Dictionary<PieceFamily, (KnownObject? Main, KnownObject? Second, float Share)> _palette = [];
    private Dictionary<Arrangement, int> _placedCounts = [];
    private int _anchors;
    private bool _force;
    private bool _inScene;

    public SceneFurnisher(FurnitureGrammar grammar, ObjectTable objects, GenerationStyle style, Random rng, FineLayout layout, LevelOccupancy occupancy,
        IReadOnlySet<Cell> reserved, WallSet wallSet, WallClearanceTable clearance, bool rubble)
    {
        _wallSet = wallSet;
        _rubble = rubble;
        _grammar = grammar;
        _objects = objects;
        _campaign = style == GenerationStyle.Campaign;
        _rng = rng;
        _layout = layout;
        _occupancy = occupancy;
        _reserved = reserved;
        _clearance = clearance;

        // Read unmeasured footprints off the object's size, scaled by the median share the measured families take
        _sizeShare = grammar.Families.Values
            .Where(family => family.Extent > 0)
            .Select(family => family.Extent / GetSizeSteps(family.Pieces[0]))
            .Order()
            .ElementAt(grammar.Families.Values.Count(family => family.Extent > 0) / 2);
    }

    public List<DecorObject> Furnish(LayoutPlan plan, IReadOnlyList<SceneRequest> scenes)
    {
        var held = scenes.ToList();
        var done = new HashSet<int>();
        foreach (var region in plan.Regions.OrderBy(region => scenes.Any(scene => scene.Region == region.Id) ? 0 : 1))
        {
            var type = region.IsHall ? RoomType.Hall : region.Type ?? RoomType.Passage;
            type = _grammar.Aliases.GetValueOrDefault(type, type);
            var own = held.Where(scene => scene.Region == region.Id).ToArray();
            bool dressed = region.Kind is RegionKind.Station or RegionKind.SideRoom or RegionKind.SecretRoom;
            done.Add(region.Id);
            if (!dressed && own.Length == 0)
                continue;

            var room = new RoomGeometry(_layout, _layout.GetRegionCells(region.Id), _reserved);
            var program = dressed ? _grammar.Types.GetValueOrDefault(type, EmptyProgram) : EmptyProgram;
            if (region.IsLong)
            {
                program = program with { Arrangements = program.Arrangements.Where(arrangement => arrangement.Family != PieceFamily.Table).ToArray() };
            }

            foreach (var scene in FurnishRoom(room, program, own, dressed ? type : null))
            {
                int[] next = scene.Fallbacks.SkipWhile(done.Contains).ToArray();
                if (next.Length > 0)
                {
                    held.Add(scene with { Region = next[0], Fallbacks = next[1..] });
                }
            }
        }

        AddGibs();
        return _placed;
    }

    private List<SceneRequest> FurnishRoom(RoomGeometry room, RoomProgram program, SceneRequest[] scenes, RoomType? type)
    {
        _room = room;
        _type = type;
        _program = program;
        _blocked = [];
        _reachable = null;
        _floor = [];
        _palette = [];
        _placedCounts = [];
        _anchors = 0;
        _inScene = true;
        var lined = scenes.Where(scene => scene.At is null && _grammar.Scenes[scene.Anchor].Kind == ArrangementKind.Lined).ToArray();
        var missed = scenes.Except(lined).Where(scene => !StandScene(scene))
            .Concat(lined.GroupBy(scene => scene.Anchor).SelectMany(group => group.Skip(PlaceLined(group.Key, _grammar.Scenes[group.Key].Lining!, group.Count()))))
            .ToList();

        _inScene = false;

        int units = program.ByWall ? room.WallHalfCells : room.HalfCells;
        float target = Draw(program.PiecesPerHundredCells[GetBand(DensityBands)]) * units / 100;
        bool big = room.HalfCells >= BigRoomCells;
        var fitting = program.Arrangements.Where(IsRoomLargeEnough).ToArray();
        var lead = fitting.FirstOrDefault(arrangement => arrangement.Signature);
        var held = fitting.Where(arrangement => _rng.NextSingle() < (arrangement == lead ? program.SignatureShare : big ? arrangement.BigShare : arrangement.Share)).ToList();
        var extra = type == RoomType.Hall ? [] : fitting.Except(held).ToList();

        // Stand the signature first with its full module
        for (int attempt = 0; lead is not null && held.Contains(lead) && attempt < Tries; attempt++)
        {
            if (!Place(lead, true))
                continue;

            _placedCounts[lead] = 1;
            break;
        }

        // Round the counts at random to keep their expectation in rooms too small for one
        var left = held.ToDictionary(arrangement => arrangement, arrangement =>
            Math.Min((int)MathF.Floor(Draw(arrangement.PerHundredCells) * units / 100 + _rng.NextSingle()), arrangement.MaxPerRoom) - (arrangement == lead ? 1 : 0));
        while (_anchors < target && left.Values.Any(count => count > 0))
        {
            foreach (var arrangement in held.Where(arrangement => left[arrangement] > 0).OrderBy(_ => _rng.Next()).TakeWhile(_ => _anchors < target))
            {
                left[arrangement]--;
                _placedCounts[arrangement] = _placedCounts.GetValueOrDefault(arrangement) + (Place(arrangement, false) ? 1 : 0);
            }
        }

        var rates = held.Select(GetRate).ToList();
        var misses = new List<int>(new int[held.Count]);
        while (_anchors < target && (rates.Any(rate => rate > 0) || extra.Count > 0))
        {
            if (rates.All(rate => rate <= 0))
            {
                var added = extra[_rng.NextWeighted(extra.Select(GetRate).ToArray())];
                extra.Remove(added);
                held.Add(added);
                rates.Add(GetRate(added));
                misses.Add(0);
                continue;
            }

            int i = _rng.NextWeighted(rates.ToArray());
            var arrangement = held[i];
            bool landed = Place(arrangement, false);
            _placedCounts[arrangement] = _placedCounts.GetValueOrDefault(arrangement) + (landed ? 1 : 0);
            misses[i] = landed ? 0 : misses[i] + 1;
            bool full = _placedCounts[arrangement] >= MathF.Min(MathF.Ceiling(arrangement.MaxPerHundredCells * units / 100), arrangement.MaxPerRoom);
            rates[i] = misses[i] < GrowTries && !full ? rates[i] : 0;
        }

        var cover = lead?.Kind is ArrangementKind.Far or ArrangementKind.Heap
            ? lead
            : program.Arrangements.FirstOrDefault(arrangement => arrangement.Kind == ArrangementKind.Far);

        if (program.CoverFarWalls && room.HalfCells < program.CoverBelowCells && cover is not null)
        {
            CoverFarWalls(cover);
        }

        if (type is not null)
        {
            Dress(type.Value);
        }

        return missed;
    }

    private void Dress(RoomType type)
    {
        var farCells = _room.Walls
            .Where(wall => (wall.Face & FarFaces) != 0)
            .SelectMany(wall => wall.Cells.Where(cell => !_room.Openings.Contains(cell)).Select(cell => (Cell: cell, wall.Face)))
            .ToArray();

        foreach (var fixture in _grammar.Fixtures)
        {
            int count = (int)MathF.Floor(fixture.Shares.GetValueOrDefault(type) * farCells.Length + _rng.NextSingle());
            _rng.Shuffle(farCells);
            for (int i = 0; i < farCells.Length && count > 0; i++)
            {
                count -= Hang(fixture, farCells[i].Cell, farCells[i].Face, Along(farCells[i].Cell, farCells[i].Face) + 0.5f) ? 1 : 0;
            }
        }

        var victims = _grammar.Victims.GetValueOrDefault(type);
        if (victims is not null)
        {
            PlaceVictims(victims);
        }

        var rubble = _grammar.Rubble;
        var cells = _room.Cells.ToArray();
        for (int pile = _rubble ? (int)MathF.Floor(rubble.PerHundredCells.GetValueOrDefault(type) * _room.HalfCells / 100 + _rng.NextSingle()) : 0; pile > 0; pile--)
        {
            bool heap = _rng.NextSingle() < rubble.BigShare;
            var cell = cells[_rng.Next(cells.Length)];
            Splash(KnownObject.LyingRockDebris, new PointF(cell.U + _rng.NextSingle(), cell.V + _rng.NextSingle()), heap ? rubble.Big : rubble.Small, heap ? rubble.BigRadius : rubble.SmallRadius,
                rubble.Z);
        }
    }

    private void CoverFarWalls(Arrangement cover)
    {
        foreach ((int face, var cells) in _room.Walls.Where(wall => (wall.Face & FarFaces) != 0).ToArray())
        {
            for (int i = 0, bare = 0; i < cells.Length; i++)
            {
                var center = new PointF(cells[i].U + 0.5f, cells[i].V + 0.5f);
                bare = _floor.Any(piece => MathF.Abs(piece.Point.X - center.X) <= 1.5f && MathF.Abs(piece.Point.Y - center.Y) <= 1.5f) ? 0 : bare + 1;
                if (bare != BareWallCells)
                    continue;

                var stretch = cells[(i + 1 - BareWallCells)..(i + 1)];
                if (cover.Kind == ArrangementKind.Heap)
                {
                    PlaceHeap(0, 0, (face, stretch[BareWallCells / 2]));
                }
                else
                {
                    PlaceRun(face, stretch, Along(stretch[0], face) + 0.5f, cover.Family!.Value, cover.Members, DrawModules(cover));
                }

                bare = 0;
            }
        }
    }

    private static float GetRate(Arrangement arrangement) => arrangement.Share * arrangement.PerHundredCells.Sum();

    private int DrawModules(Arrangement arrangement)
    {
        float[]? weights = arrangement.Family is null ? null : _grammar.Families.GetValueOrDefault(arrangement.Family.Value)?.RunWeights;
        return weights is not null && arrangement.Kind is ArrangementKind.Far or ArrangementKind.Near
            ? 1 + _rng.NextWeighted(weights)
            : _rng.Next(arrangement.Modules[0], arrangement.Modules[1] + 1);
    }

    private bool IsRoomLargeEnough(Arrangement arrangement)
    {
        var family = arrangement.Family is null ? null : _grammar.Families.GetValueOrDefault(arrangement.Family.Value);
        return family is null || _room.HalfCells >= (_campaign ? family.CampaignMinCells : family.MinCells);
    }

    private bool Place(Arrangement arrangement, bool force)
    {
        if (arrangement.Family is not null && _grammar.Families.GetValueOrDefault(arrangement.Family.Value)?.IsSymmetricGroup == true
            && _placedCounts.GetValueOrDefault(arrangement) > 0)
        {
            return false;
        }

        int before = _anchors;
        int modules = DrawModules(arrangement);
        var id = Pick(arrangement.Family);

        _force = force;
        switch (arrangement.Kind)
        {
            case ArrangementKind.Grid or ArrangementKind.Open when id is not null && _room.Interior.Length > 0:
                PlaceGrid(arrangement.Family!.Value, arrangement.Kind == ArrangementKind.Open ? 1 : modules);
                break;
            case ArrangementKind.Far or ArrangementKind.Near or ArrangementKind.Grid or ArrangementKind.Open:
                bool far = arrangement.Kind != ArrangementKind.Near;
                var runs = _room.Walls.Where(wall => (wall.Face & FarFaces) != 0 == far).ToArray();
                for (int attempt = 0; runs.Length > 0 && _anchors == before && attempt < Tries; attempt++)
                {
                    (int face, var cells) = runs[_rng.NextWeighted(runs.Select(run => (float)run.Cells.Length).ToArray())];
                    PlaceRun(face, cells, Along(cells[0], face) + 0.5f + _rng.NextSingle() * (cells.Length - 1), arrangement.Family!.Value, arrangement.Members,
                        arrangement.Kind == ArrangementKind.Open ? 1 : modules);
                }

                break;
            case ArrangementKind.Heap:
                PlaceHeap(arrangement.OpenShare, arrangement.NearShare, null);
                break;
        }

        _force = false;
        return _anchors > before;
    }

    private void PlaceAlongEveryWall(Arrangement arrangement)
    {
        bool far = arrangement.Kind == ArrangementKind.Far;
        var spots = _room.Walls
            .Where(wall => (wall.Face & FarFaces) != 0 == far)
            .SelectMany(wall => Enumerable.Range(0, WallSteps * (wall.Cells.Length - 1) + 1).Select(step => (wall.Face, wall.Cells, Along: Along(wall.Cells[0], wall.Face) + 0.5f + step / (float)WallSteps)))
            .ToArray();

        _rng.Shuffle(spots);
        int before = _anchors;
        _force = true;
        for (int i = 0; i < spots.Length && _anchors == before; i++)
        {
            PlaceRun(spots[i].Face, spots[i].Cells, spots[i].Along, arrangement.Family!.Value, arrangement.Members, arrangement.Modules[0]);
        }

        _force = false;
    }

    private void PlaceRun(int face, Cell[] cells, float along, PieceFamily lead, Dictionary<PieceFamily, float> members, int modules)
    {
        var sequences = _grammar.Families[lead].Sequences?.GetValueOrDefault(face);
        var sequence = sequences is null ? null : sequences[_rng.NextWeighted(sequences.Select(entry => entry.Weight).ToArray())];
        int count = sequence?.Directions.Length ?? modules;
        Angle? runDirection = null;
        int before = _floor.Count;
        for (int placed = 0; placed < count && along < Along(cells[^1], face) + 1;)
        {
            var family = sequence is not null || placed == 0 || members.Count == 0 ? lead : _rng.NextWeighted(members);
            var id = Pick(family);
            if (id is null)
            {
                break;
            }

            var wall = cells[Math.Min(cells.Length - 1, (int)(along - Along(cells[0], face)))];
            float gap = _grammar.Families[lead].RunGap;
            var start = FromWall(wall, face, _grammar.Families[family].WallDistance, along);
            if (gap > 0 && _floor.Take(before).Any(piece => piece.Id.Family == lead && piece.Point.DistanceTo(start) < gap))
                break;

            var byFace = _grammar.Directions.GetValueOrDefault(id.Value);
            var directions = byFace?.GetValueOrDefault(face) ?? byFace?.GetValueOrDefault(Open) ?? [];
            var direction = sequence?.Directions[placed] ?? (family == lead ? runDirection : null) ?? DrawDirection(id.Value, directions);
            if (family == lead && _grammar.Families[lead].RunWeights is not null)
            {
                runDirection = direction;
            }

            placed += PlaceModule(id.Value, start, direction, face) ? 1 : 0;
            along += sequence?.Step ?? MathF.Max(MinStep, _grammar.Families[family].Step);
        }
    }

    private int PlaceLined(KnownObject id, Lining lining, int count)
    {
        var placed = new List<LinedSpot>();
        while (placed.Count < count)
        {
            var stood = GetTiers().Select(Stand).FirstOrDefault(spots => spots.Length > 0, []);
            if (stood.Length == 0)
                break;

            placed.AddRange(stood);
        }

        return placed.Count;

        IEnumerable<LinedPair[]> GetTiers()
        {
            var spots = GetLinedSpots(id, lining, true);
            var free = count - placed.Count < 2 ? [] : spots.Where(spot => IsFree(GetBox(id, spot.Point))).ToArray();
            yield return free
                .SelectMany(first => free.Where(second => IsPair(first, second) && IsMatching(first, second)).Select(second => new LinedPair(first, second, first.Weight * second.Weight)))
                .ToArray();

            yield return spots.Select(spot => new LinedPair(spot, null, spot.Weight)).ToArray();
            yield return GetLinedSpots(id, lining, false)
                .Where(spot => placed.All(other => GetSharedSide(other, spot) == 0))
                .Select(spot => new LinedPair(spot, null, spot.Weight))
                .ToArray();
        }

        LinedSpot[] Stand(LinedPair[] tier)
        {
            var left = tier.ToList();
            while (left.Count > 0)
            {
                var chosen = left[_rng.NextWeighted(left.Select(pair => pair.Weight).ToArray())];
                if (PlaceModule(id, chosen.First.Point, chosen.First.Direction))
                {
                    var second = chosen.Second;
                    return second is not null && PlaceModule(id, second.Value.Point, second.Value.Direction) ? [chosen.First, second.Value] : [chosen.First];
                }

                left.Remove(chosen);
            }

            return [];
        }

        bool IsMatching(LinedSpot first, LinedSpot second) =>
            GetModules(id)[first.Direction].Length == GetModules(id)[second.Direction].Length && !GetBox(id, first.Point).IntersectsWith(GetBox(id, second.Point));
    }

    private static int GetSharedSide(LinedSpot first, LinedSpot second) =>
        new[] { PlusU, MinusV, MinusU, PlusV }.FirstOrDefault(face => (first.Faces & second.Faces & face) != 0 && Across(first.Cell, face) == Across(second.Cell, face));

    private static bool IsPair(LinedSpot first, LinedSpot second)
    {
        int shared = GetSharedSide(first, second);
        return shared != 0 && (first.Faces ^ second.Faces) == (shared is PlusU or MinusU ? MinusV | PlusV : PlusU | MinusU)
            || (first.Faces | second.Faces) is (PlusU | MinusU) or (MinusV | PlusV) && MathF.Abs(first.Along - second.Along) < MiddleSlack;
    }

    private LinedSpot[] GetLinedSpots(KnownObject id, Lining lining, bool includeMiddles)
    {
        var sides = new[] { PlusU, MinusV, MinusU, PlusV }
            .SelectMany(face => _room.Cells
                .Where(cell => (_room.Faces[cell] & face) != 0 && !_room.Pillars.Contains(GetBeyond(cell, face)))
                .GroupBy(cell => Across(cell, face))
                .Select(side => new WallLine(face, side.OrderBy(cell => Along(cell, face)).ToArray())))
            .ToArray();

        if (sides.Length == 0)
        {
            return [];
        }

        int shortest = sides.Min(GetSpan);
        var spots = new List<LinedSpot>();
        foreach ((int mask, var dirs) in _grammar.Directions.GetValueOrDefault(id) ?? [])
        {
            int[] walls = new[] { mask & (PlusU | MinusU), mask & (MinusV | PlusV) }.Where(wall => wall != 0).ToArray();
            var places = walls.Length == 2
                ? _room.Cells.Where(cell => (_room.Faces[cell] & mask) == mask && walls.All(wall => !_room.Pillars.Contains(GetBeyond(cell, wall))) && walls.All(wall => IsEnd(wall, cell)) == includeMiddles)
                    .Select(cell => (Cell: cell, Along: 0f))
                : sides.Where(side => side.Face == mask && IsEnd(mask, side.Cells[0])).SelectMany(side => GetPlaces(side, includeMiddles));

            foreach ((var cell, float along) in places)
            {
                var at = walls.Aggregate(new PointF(along, along), (point, wall) => wall is PlusU or MinusU
                    ? point with { X = FromWall(cell, wall, GetLiningDistance(lining, wall), 0).X }
                    : point with { Y = FromWall(cell, wall, GetLiningDistance(lining, wall), 0).Y });

                float weight = walls.Min(wall => MathF.Pow((float)shortest / GetSideSpan(wall, cell), 4));
                spots.AddRange(dirs
                    .Select(pair => (Direction: pair.Key, Share: pair.Value, First: GetModules(id).GetValueOrDefault(pair.Key, []).FirstOrDefault(piece => piece.Id == lining.Id && piece.Slot == 0)))
                    .Where(entry => entry.First is not null)
                    .Select(entry => new LinedSpot(new PointF(at.X - entry.First!.U, at.Y - entry.First.V), entry.Direction, entry.Share * weight, cell, mask, along)));
            }
        }

        return spots.Where(spot => IsClearLined(id, lining, spot)).ToArray();

        bool IsEnd(int face, Cell cell) => GetSideSpan(face, cell) <= SquareRatio * (_room.Cells.Max(other => Across(other, face)) - _room.Cells.Min(other => Across(other, face)) + 1);
        int GetSideSpan(int face, Cell cell) => GetSpan(sides.First(side => side.Face == face && Across(side.Cells[0], face) == Across(cell, face)));

        IEnumerable<(Cell Cell, float Along)> GetPlaces(WallLine side, bool middle)
        {
            // Shift the middle toward the far end, low on v and high on u, to center it on screen
            float shift = (lining.NearDistance - lining.FarDistance) / 2;
            float center = (Along(side.Cells[0], side.Face) + Along(side.Cells[^1], side.Face) + 1) / 2f + (side.Face is PlusU or MinusU ? -shift : shift);
            return middle
                ? [(side.Cells.MinBy(cell => MathF.Abs(Along(cell, side.Face) + 0.5f - center)), center)]
                : side.Cells.Select(cell => (cell, Along(cell, side.Face) + 0.5f));
        }
    }

    private bool IsClearLined(KnownObject id, Lining lining, LinedSpot spot)
    {
        var pads = GetModules(id)[spot.Direction].Where(piece => piece.Id == lining.Id).ToArray();
        var first = pads.First(piece => piece.Slot == 0);
        var points = pads.Select(pad => new PointF(spot.Point.X + pad.U, spot.Point.Y + pad.V)).Append(spot.Point);
        return !points.Any(point => _room.Openings.Any(cell => point.DistanceTo(new PointF(cell.U + 0.5f, cell.V + 0.5f)) < OpeningReach))
            && pads.All(pad => new[] { PlusU, MinusV, MinusU, PlusV }.Where(wall => (spot.Faces & wall) != 0).All(wall =>
            {
                var normal = GetNormal(wall);
                float reach = GetLiningDistance(lining, wall) - 0.5f;
                var probe = new PointF(spot.Point.X + pad.U + normal.X * reach, spot.Point.Y + pad.V + normal.Y * reach);
                return MathF.Abs((pad.U - first.U) * normal.X + (pad.V - first.V) * normal.Y) > 0.01f || (_room.Faces.GetValueOrDefault(_room.GetCell(probe)) & wall) != 0;
            }));
    }

    private static int GetSpan(WallLine side) => Along(side.Cells[^1], side.Face) - Along(side.Cells[0], side.Face) + 1;

    private static float GetLiningDistance(Lining lining, int face) => (face & FarFaces) != 0 ? lining.FarDistance : lining.NearDistance;

    private void PlaceGrid(PieceFamily family, int modules)
    {
        var id = Pick(family);
        if (id is null)
        {
            return;
        }

        var rule = _grammar.Families[family];
        var cells = _room.Cells;
        int rows = rule.IsSymmetricGroup ? (modules >= 4 && modules % 2 == 0 ? 2 : 1) : modules >= 4 ? 2 : 1;
        float extent = GetExtent(id.Value);
        float step = rule.IsSymmetricGroup && rows == 1 && modules >= LongRow ? extent : MathF.Max(extent, rule.GridStep), across = MathF.Max(extent, rule.GridAcross);
        bool alongU = cells.Max(cell => cell.U) - cells.Min(cell => cell.U) >= cells.Max(cell => cell.V) - cells.Min(cell => cell.V);
        var seeds = modules == 1 ? GetOpenCells() : _room.Interior;
        var order = seeds.ToArray();
        _rng.Shuffle(order);
        foreach (var seed in order.Take(GridTries))
        {
            var points = GetGridPoints(seed);
            if (points.All(point => _room.Interior.Contains(_room.GetCell(point)) && CanPlaceModule(id.Value, point, GetDirection(id.Value, point))))
            {
                foreach (var point in points)
                {
                    PlaceModule(id.Value, point, GetDirection(id.Value, point));
                }

                return;
            }
        }

        for (int attempt = 0, placed = 0; attempt < Tries && placed == 0; attempt++)
        {
            foreach (var point in GetGridPoints(seeds[_rng.Next(seeds.Length)]))
            {
                placed += _room.Interior.Contains(_room.GetCell(point)) && PlaceModule(id.Value, point, GetDirection(id.Value, point)) ? 1 : 0;
            }
        }

        PointF[] GetGridPoints(Cell seed) => Enumerable.Range(0, modules)
            .Select(i => (Along: i / rows * step, Across: i % rows * across))
            .Select(offset => alongU ? new PointF(seed.U + 0.5f + offset.Along, seed.V + 0.5f + offset.Across) : new PointF(seed.U + 0.5f + offset.Across, seed.V + 0.5f + offset.Along))
            .ToArray();
    }

    private bool CanPlaceModule(KnownObject id, PointF point, Angle dir) =>
        IsInside(id, point, dir, 0) && IsFree(GetBox(id, point)) && IsWhole(id, point, dir) && CanCommit(id, point, 0, dir, 0, out _);

    private Cell[] GetOpenCells()
    {
        float[]? steps = _program.OpenSteps;
        if (steps is null)
        {
            return _room.Interior;
        }

        int step = _rng.NextWeighted(steps) + 1;
        var cells = _room.Interior.Where(cell => step == steps.Length ? _room.WallSteps.GetValueOrDefault(cell) >= step : _room.WallSteps.GetValueOrDefault(cell) == step).ToArray();
        return cells.Length > 0 ? cells : _room.Interior;
    }

    private void PlaceHeap(float openShare, float nearShare, (int Face, Cell Wall)? at)
    {
        var heap = _grammar.Heap;
        var coreFamily = _rng.NextWeighted(heap.Core);
        var core = Pick(coreFamily);
        var members = new List<(PointF Point, KnownObject Id)>();
        for (int attempt = 0; core is not null && members.Count == 0 && attempt < Tries; attempt++)
        {
            var point = GetHeapSpot(core.Value, openShare, nearShare, at);
            if (point is not null && PlaceModule(core.Value, point.Value, GetDirection(core.Value, point.Value)))
            {
                members.Add((point.Value, core.Value));
            }
        }

        bool isOpen = members.Count > 0 && _room.WallSteps.GetValueOrDefault(_room.GetCell(members[0].Point)) > 0;
        for (int i = 1, size = _rng.Next(heap.Size[0], heap.Size[1] + 1); members.Count > 0 && members.Count < size && i < HeapTries * size; i++)
        {
            var id = Pick(_rng.NextWeighted(heap.Mix.GetValueOrDefault(coreFamily, heap.Core)));
            if (id is null)
            {
                continue;
            }

            var piece = id.Value;
            bool byWall = !isOpen && _rng.NextSingle() < GetWallShare(piece);

            var origin = members[0].Point;
            float distance = GetRule(piece)?.WallDistance ?? MinStep;

            // Fall back on the nearest free wall spots when none beside the heap stands at a wall
            var along = !byWall ? [] : _room.Walls
                .SelectMany(wall => wall.Cells.Select(cell => FromWall(cell, wall.Face, distance, Along(cell, wall.Face) + 0.5f)))
                .Where(spot => MathF.Abs(spot.X - origin.X) + MathF.Abs(spot.Y - origin.Y) <= HeapReach)
                .OrderBy(spot => MathF.Abs(spot.X - origin.X) + MathF.Abs(spot.Y - origin.Y))
                .ToArray();

            // Order members at random, weighted by how often their families neighbor the piece's
            var landed = members
                .OrderByDescending(member => MathF.Pow(_rng.NextSingle(), 1 / MathF.Max(1, GetPairValue(heap.Pairs, member.Id, piece, 0))))
                .SelectMany(member => GetHeapOffsets(member.Id, piece).OrderBy(_ => _rng.Next()).Select(offset => new PointF(member.Point.X + offset.X, member.Point.Y + offset.Y)))
                .Where(spot => _room.WallSteps.GetValueOrDefault(_room.GetCell(spot)) == 0 == byWall)
                .Concat(along)
                .Cast<PointF?>()
                .FirstOrDefault(spot => PlaceModule(piece, spot!.Value, GetDirection(piece, spot.Value)));

            if (landed is not null)
            {
                members.Add((landed.Value, piece));
            }
        }

        foreach (var member in members)
        {
            StackOn(member.Id, member.Point);
        }

        var truck = members.Count > 0 && _rng.NextSingle() < heap.ParkedShare ? Pick(PieceFamily.Truck) : null;
        if (truck is null)
        {
            return;
        }

        foreach (var spot in members.SelectMany(member => heap.ParkedOffsets.Select(offset => new PointF(member.Point.X + offset.X, member.Point.Y + offset.Y))).OrderBy(_ => _rng.Next()))
        {
            if (PlaceModule(truck.Value, spot, GetDirection(truck.Value, spot)))
                break;
        }
    }

    private void StackOn(KnownObject id, PointF point)
    {
        var family = id.Family;
        if (family is null || !_grammar.Heap.Stacks.TryGetValue(family.Value, out var stack) || !(_rng.NextSingle() < stack.Share))
        {
            return;
        }

        var top = Pick(_rng.NextWeighted(stack.On));
        var offset = stack.Offsets[_rng.Next(stack.Offsets.Length)];
        if (top is not null)
        {
            var spot = new PointF(point.X + offset.X, point.Y + offset.Y);
            Commit(top.Value, spot, stack.Z, GetDirection(top.Value, spot));
        }
    }

    private PointF? GetHeapSpot(KnownObject id, float openShare, float nearShare, (int Face, Cell Wall)? at)
    {
        float distance = GetRule(id)?.WallDistance ?? 0;
        if (at is null && _room.Walls.Count == 0)
        {
            return null;
        }

        if (at is not null)
        {
            return FromWall(at.Value.Wall, at.Value.Face, distance, Along(at.Value.Wall, at.Value.Face) + 0.5f);
        }

        if (_rng.NextSingle() < openShare && _room.Interior.Length > 0)
        {
            var cell = _room.Interior[_rng.Next(_room.Interior.Length)];
            return new PointF(cell.U + 0.5f, cell.V + 0.5f);
        }

        bool near = _rng.NextSingle() < nearShare;
        var sides = _room.Walls.Where(wall => (wall.Face & FarFaces) == 0 == near).DefaultIfEmpty(_room.Walls[0]).ToArray();
        (int face, var cells) = sides[_rng.Next(sides.Length)];
        var wall = cells[_rng.Next(cells.Length)];
        return FromWall(wall, face, distance, Along(wall, face) + 0.5f);
    }

    private bool StandScene(SceneRequest scene)
    {
        if (scene.At is null)
        {
            var arrangement = _grammar.Scenes[scene.Anchor];
            int before = _anchors;
            bool first = _floor.All(piece => piece.Id != scene.Anchor);
            for (int attempt = 0; attempt < SceneTries && _anchors == before; attempt++)
            {
                Place(arrangement, true);
            }

            if (_anchors == before && arrangement.Kind is ArrangementKind.Far or ArrangementKind.Near)
            {
                PlaceAlongEveryWall(arrangement);
            }

            if (_anchors != before || !first || _room.Interior.Length <= 0)
                return _anchors > before;

            _force = true;
            PlaceGrid(arrangement.Family!.Value, 1);
            _force = false;

            return _anchors > before;
        }

        (float u, float v) = _layout.Lattice.ToLattice(scene.At.Value);
        var point = new PointF(u, v);
        _floor.Add((point, scene.Anchor, scene.Direction, RectangleF.Empty));
        _force = true;
        StandCompanions(scene.Anchor, point, scene.Direction);
        _force = false;
        return true;
    }

    private bool PlaceModule(KnownObject id, PointF point, Angle dir, int lining = 0)
    {
        var box = GetBox(id, point, lining);
        if (!IsInside(id, point, dir, lining) || !IsFree(box) || !IsWhole(id, point, dir) || !Commit(id, point, 0, dir, lining))
        {
            return false;
        }

        _floor[^1] = (point, id, dir, box);
        _anchors++;
        StandCompanions(id, point, dir);

        _force = false;
        return true;
    }

    private bool IsWhole(KnownObject id, PointF point, Angle dir) => GetModules(id).GetValueOrDefault(dir, [])
        .Where(companion => companion.Id == id && companion.Share >= 1)
        .All(companion => CanCommit(id, new PointF(point.X + companion.U, point.Y + companion.V), companion.Z, companion.Direction, -1, out _));

    private RectangleF GetBox(KnownObject id, PointF point, int lining = 0)
    {
        float extent = GetExtent(id), depth = lining == 0 ? extent : MathF.Min(extent, 2 * (GetRule(id)?.WallDistance ?? MinStep));
        float spanU = lining is PlusU or MinusU ? depth : extent, spanV = lining is PlusU or MinusU ? extent : depth;
        return new RectangleF(point.X - spanU / 2, point.Y - spanV / 2, spanU, spanV);
    }

    private bool IsHidden(PointF point) => _floor.Any(piece => IsInFront(piece.Point, point));

    private bool IsInFront(PointF front, PointF behind)
    {
        var near = _layout.Lattice.ToWorld(front.X, front.Y);
        var far = _layout.Lattice.ToWorld(behind.X, behind.Y);
        return near.Y > far.Y && MathF.Abs(near.X - far.X) < FrontSpan && front.DistanceTo(behind) < _grammar.Splatter.FrontReach;
    }

    private float GetWallReach(PointF point, WallSides side)
    {
        var hit = _layout.Edges.CastRay(point.X, point.Y, side, _layout.Cells.ContainsKey, 3);
        return hit is not null && hit.Value.Kind.HasWall ? hit.Value.Distance : float.PositiveInfinity;
    }

    private bool IsFree(RectangleF box) => _floor.All(piece => !Overlaps(piece.Box, box));

    private static bool Overlaps(RectangleF first, RectangleF second) => RectangleF.Intersect(first, second) is { Width: > 0.02f, Height: > 0.02f };

    private void StandCompanions(KnownObject id, PointF point, Angle dir)
    {
        var slots = GetModules(id).GetValueOrDefault(dir, []).GroupBy(companion => (companion.Id.Family, companion.Slot)).ToArray();
        var shifts = new Dictionary<(PieceFamily? Family, int Slot), PointF>();
        var spots = new List<PointF>();
        foreach (var slot in slots)
        {
            var options = slot.ToArray();
            var below = slots.FirstOrDefault(other => other.Key == (slot.Key.Family, slot.Key.Slot - 1));
            if (below is not null && !shifts.ContainsKey(below.Key))
            {
                continue;
            }

            float share = options.Sum(option => option.Share) / (below?.Sum(option => option.Share) ?? 1);
            if ((!_force || slot.Key.Slot != 0) && !(_rng.NextSingle() < share))
                continue;

            var companion = options[_rng.NextWeighted(options.Select(option => option.Share).ToArray())];
            var shift = PointF.Empty;
            if (below is not null && below.Max(option => option.Z) < companion.Z - TierGap)
            {
                shift = shifts[below.Key];
                companion = companion with { U = companion.U + shift.X, V = companion.V + shift.Y };
            }
            else if (!_inScene && TryDrawSpot(new CompanionKey(id, dir, companion.Id), companion.Z, spots, out var spot))
            {
                shift = new PointF(spot.U - companion.U, spot.V - companion.V);
                companion = companion with { U = spot.U, V = spot.V, Z = spot.Z, Direction = spot.Direction };
            }

            if (Commit(companion.Id, new PointF(point.X + companion.U, point.Y + companion.V), companion.Z, companion.Direction))
            {
                shifts[slot.Key] = shift;
                spots.Add(new PointF(companion.U, companion.V));
            }
        }
    }

    private bool TryDrawSpot(CompanionKey key, float z, List<PointF> taken, out CompanionSpot spot)
    {
        var free = _grammar.Spots.GetValueOrDefault(key, [])
            .Where(found => MathF.Abs(found.Z - z) <= TierGap && taken.All(other => other.DistanceTo(new PointF(found.U, found.V)) >= SpotGap))
            .ToArray();
        spot = free.Length > 0 ? free[_rng.Next(free.Length)] : default;
        return free.Length > 0;
    }

    private bool CanCommit(KnownObject id, PointF point, float z, Angle dir, int lining, out HashSet<Cell> footprint)
    {
        var world = _layout.Lattice.ToWorld(point.X, point.Y);
        var cell = _room.GetCell(point);
        footprint = z > 0 ? [] : CollisionBox.GetFootprint(_layout.Lattice, _objects, id, world.X, world.Y);
        footprint.IntersectWith(_room.Cells);
        bool standing = IsStanding(id, z);
        return !(_campaign && _grammar.AddOnOnly.Contains(id) || !_room.Cells.Contains(cell) || standing && lining < 0 && !IsInside(id, point, dir, 0) || _reserved.Contains(cell) && (standing || !_inScene)
            || footprint.Overlaps(_room.Openings) || standing && _floor.Any(other => IsTooClose(other, id, point, dir, lining >= 0)) || !IsJoinedWithout(footprint)
            || standing && _placed.Any(piece => piece.Id.IsCorpse && IsInFront(point, new PointF(piece.U, piece.V)))
            || !_occupancy.Fits(id, world, z, _inScene));
    }

    // Keep pieces walked over or through out of the spacing and the floor list
    private bool IsStanding(KnownObject id, float z) => z <= 0 && !id.IsAttached && (id.Family is not null || _objects.GetBlocking(id) == BlockingClass.Solid);

    private bool Commit(KnownObject id, PointF point, float z, Angle dir, int lining = -1)
    {
        if (!CanCommit(id, point, z, dir, lining, out var footprint))
        {
            return false;
        }

        var world = _layout.Lattice.ToWorld(point.X, point.Y);
        var cell = _room.GetCell(point);
        _blocked.UnionWith(footprint);
        if (footprint.Count > 0)
        {
            _reachable = null;
        }

        if (IsStanding(id, z))
        {
            _floor.Add((point, id, dir, RectangleF.Empty));
        }

        _occupancy.Add(id, world, z);

        // Keep the floor around a set piece's walked-over pieces clear of the furniture after it
        if (_inScene && _objects.GetBlocking(id) != BlockingClass.Solid)
        {
            _occupancy.Reserve(Enumerable.Range(-1, 3).SelectMany(du => Enumerable.Range(-1, 3).Select(dv => new Cell(cell.U + du, cell.V + dv))));
        }

        byte[] payload = id switch
        {
            KnownObject.Crate => KnownObject.CreateEmptyCratePayload(),
            KnownObject.TeleportPad => [0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0],
            _ => []
        };

        // Keep corpses clear of near walls and of pieces in front of them on screen, and lay a corpse with nothing behind its seated picture flat
        if (id.IsCorpse && (new[] { WallSides.LowerBack, WallSides.LowerSlash }.Any(side => GetWallReach(point, side) < _grammar.Splatter.NearWallReach) || IsHidden(point)))
        {
            return false;
        }

        var pose = _grammar.Poses.GetValueOrDefault(id);
        var seat = pose is not null && _objects.TryFind(id, out var corpse)
            ? pose.Seats.GetValueOrDefault(dir.GetFrameDirection(corpse.Directions).Value)
            : null;
        if (pose is not null && seat is not null && !IsSeated(pose, seat, point))
        {
            dir = pose.DrawLying(_rng);
        }

        Add(id, point, z, dir, payload);
        if (id.IsCorpse)
        {
            Add(KnownObject.BloodPool, point, 0, _rng.NextAngle());
            Splash(KnownObject.SmallBloodPool, point, _grammar.Splatter.CorpseBlood, _grammar.Splatter.CorpseRadius);
        }

        foreach (var attached in _grammar.Attached.GetValueOrDefault(id) ?? [])
        {
            if (attached.WallSet is not null && attached.WallSet != _wallSet || attached.ExceptIn is not null && attached.ExceptIn == _type)
                continue;

            var at = new PointF(point.X + attached.U, point.Y + attached.V);
            if (_rng.NextSingle() < attached.Share)
            {
                Commit(attached.Id, at, 0, GetAttachedDir(id, dir, attached.Id, at));
            }
        }

        return true;
    }

    private Angle GetAttachedDir(KnownObject owner, Angle dir, KnownObject id, PointF point)
    {
        if (_grammar.DummyDirs.TryGetValue(owner, out var dirs) && id == KnownObject.ZDummy && _objects.TryFind(owner, out var obj))
            return dirs[dir.GetDirectionIndex(obj.Directions) % dirs.Length];

        return _grammar.Directions.ContainsKey(id) ? GetDirection(id, point) : dir;
    }

    private void Add(KnownObject id, PointF point, float z, Angle dir, byte[]? payload = null) =>
        _placed.Add(new DecorObject(id, point.X, point.Y, z, dir, payload ?? [], null));

    private bool Hang(Fixture fixture, Cell wall, int face, float along)
    {
        var id = Draw(fixture.Ids);
        return id is not null && Commit(id.Value, FromWall(wall, face, fixture.WallDistance, along), fixture.Z, fixture.Dirs[face]);
    }

    private void PlaceVictims(VictimRule rule)
    {
        var splatter = _grammar.Splatter;
        var beside = _floor
            .Where(piece => rule.Beside.Length == 0 || rule.Beside.Any(family => piece.Id.Family == family))
            .Select(piece => piece.Point)
            .ToArray();

        var cells = _room.Cells.ToArray();
        int count = (int)MathF.Floor(rule.PerHundredCells * _room.HalfCells / 100 + _rng.NextSingle())
                    - _placed.Count(piece => piece.Id.IsCorpse && _room.Cells.Contains(_room.GetCell(new PointF(piece.U, piece.V))));
        for (int unit = 0; unit < count; unit++)
        {
            bool corpse = _rng.NextSingle() < splatter.CorpseShare;
            var id = _rng.NextSingle() < rule.ScientistShare ? KnownObject.ScientistCorpse : KnownObject.SoldierCorpse;
            var pose = _grammar.Poses[id];
            var dir = _rng.NextWeighted(pose.Pictures);
            var seat = pose.Seats.GetValueOrDefault(dir);
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                float angle = _rng.NextSingle() * 2 * MathF.PI, reach = Draw(splatter.Reach);
                var cell = cells[_rng.Next(cells.Length)];
                var basis = beside.Length > 0 ? beside[_rng.Next(beside.Length)] : new PointF(cell.U + 0.5f, cell.V + 0.5f);
                var point = beside.Length > 0 ? new PointF(basis.X + MathF.Cos(angle) * reach, basis.Y + MathF.Sin(angle) * reach) : basis;
                int partner = -1;
                if (corpse && seat is not null)
                {
                    var seated = GetSeat(pose, seat);
                    if (seated is null || !IsSeated(pose, seat, seated.Value.Point))
                        continue;

                    (point, partner) = (seated.Value.Point, seated.Value.Partner);
                }

                // Let a seated corpse touch only the piece it leans on, and keep every corpse off the others' footprints
                var box = GetBox(id, point);
                bool free = _floor
                    .Select((piece, index) => index == partner ? !piece.Box.Contains(point) : !Overlaps(piece.Box, box) && piece.Point.DistanceTo(point) >= GetExtent(piece.Id) / 2)
                    .All(clear => clear);
                if (corpse && (!free || _placed.Any(piece => piece.Id.IsCorpse && new PointF(piece.U, piece.V).DistanceTo(point) < splatter.Gap)))
                    continue;

                if (corpse ? Commit(id, point, 0, dir) : IsFloor(point) && Splash(KnownObject.SmallBloodPool, point, splatter.Blood, splatter.Radius) > 0)
                    break;
            }
        }
    }

    private SeatSpot? GetSeat(CorpsePose pose, Seat seat)
    {
        int[] pieces = Enumerable.Range(0, _floor.Count)
            .Where(index => GetFaceOffsets(pose, seat, _floor[index].Id, _floor[index].Direction).Length > 0)
            .ToArray();

        if (pieces.Length > 0 && _rng.NextSingle() < pose.PieceShare)
        {
            int i = pieces[_rng.Next(pieces.Length)];
            var piece = _floor[i];
            var offsets = GetFaceOffsets(pose, seat, piece.Id, piece.Direction);
            return new SeatSpot(FromPartner(piece.Point, seat, offsets[_rng.Next(offsets.Length)]), i);
        }

        var walls = _room.Walls.Where(wall => wall.Face == seat.Face).ToArray();
        if (walls.Length == 0)
        {
            return null;
        }

        var cells = walls[_rng.Next(walls.Length)].Cells;
        var cell = cells[_rng.Next(cells.Length)];
        return new SeatSpot(FromWall(cell, seat.Face, seat.WallDistance[_wallSet], Along(cell, seat.Face) + _rng.NextSingle()), -1);
    }

    // Take the offsets for the face the partner turns to the seat and keep those in front of it, never past its corner
    private PointF[] GetFaceOffsets(CorpsePose pose, Seat seat, KnownObject id, Angle dir)
    {
        var offsets = pose.Partners.FirstOrDefault(pair => id.Family == pair.Key).Value;
        if (offsets is null || !_objects.TryFind(id, out var partner))
        {
            return [];
        }

        int picture = dir.GetDirectionIndex(partner.Directions);
        var face = !offsets.Pictures.Contains(picture) ? [] : picture == seat.Picture ? offsets.Same : offsets.Turned;
        return face.Where(offset => MathF.Abs(offset.Y) < GetExtent(id) / 2).ToArray();
    }

    private static PointF FromPartner(PointF partner, Seat seat, PointF offset)
    {
        var normal = GetNormal(seat.Face);
        return new PointF(partner.X - normal.X * offset.X - normal.Y * offset.Y, partner.Y - normal.Y * offset.X - normal.X * offset.Y);
    }

    // Wall sides share the face bits
    private bool IsSeated(CorpsePose pose, Seat seat, PointF point)
    {
        var wall = _layout.Edges.FindNearestWall(point.X, point.Y);
        var normal = GetNormal(seat.Face);
        bool between = wall is not null && _floor.Any(piece =>
        {
            float along = (piece.Point.X - point.X) * normal.X + (piece.Point.Y - point.Y) * normal.Y;
            float across = (piece.Point.X - point.X) * normal.Y + (piece.Point.Y - point.Y) * normal.X;
            return along > 0 && along < wall.Value.Distance && MathF.Abs(across) <= SeatReach;
        });

        return wall is not null && !between && (int)wall.Value.Side == seat.Face && MathF.Abs(wall.Value.Distance - seat.WallDistance[_wallSet]) <= SeatSlack
               || _floor.Any(piece => GetFaceOffsets(pose, seat, piece.Id, piece.Direction).Any(offset => FromPartner(piece.Point, seat, offset).DistanceTo(point) <= SeatSlack));
    }

    private int Splash(KnownObject id, PointF center, int[] count, float radius, float z = 0)
    {
        int splashed = 0;
        for (int drop = _rng.Next(count[0], count[1] + 1); drop > 0; drop--)
        {
            float angle = _rng.NextSingle() * 2 * MathF.PI, distance = radius * _rng.NextSingle();
            var point = new PointF(center.X + MathF.Cos(angle) * distance, center.Y + MathF.Sin(angle) * distance);
            if (!IsFloor(point))
                continue;
            
            Add(id, point, z, _rng.NextAngle());
            splashed++;
        }

        return splashed;
    }

    private bool IsFloor(PointF point) => _room.Cells.Contains(_room.GetCell(point)) && !_reserved.Contains(_room.GetCell(point));

    private void AddGibs()
    {
        var splatter = _grammar.Splatter;
        var left = _placed
            .Where(piece => piece.Id == KnownObject.SmallBloodPool)
            .Select(piece => new PointF(piece.U, piece.V))
            .ToList();

        while (left.Count > 0)
        {
            var cluster = new List<PointF> { left[^1] };
            left.RemoveAt(left.Count - 1);
            for (int i = 0; i < cluster.Count; i++)
            {
                var seed = cluster[i];
                cluster.AddRange(left.Where(point => point.DistanceTo(seed) < splatter.GibReach));
                left.RemoveAll(point => point.DistanceTo(seed) < splatter.GibReach);
            }

            for (int gib = cluster.Count >= splatter.GibBlood ? cluster.Count / splatter.BloodPerGib : 0; gib > 0; gib--)
            {
                Add(KnownObject.FlyingGibs, cluster[_rng.Next(cluster.Count)], 0, _rng.NextAngle());
            }
        }
    }

    private bool IsJoinedWithout(HashSet<Cell> footprint)
    {
        var kept = _room.Kept;
        if (footprint.Count == 0 || kept.Count == 0)
        {
            return true;
        }

        _reachable ??= Reach([]);
        var reached = Reach(footprint);
        return kept.All(reached.Contains) && _reachable.All(cell => footprint.Contains(cell) || reached.Contains(cell));
    }

    private HashSet<Cell> Reach(HashSet<Cell> footprint)
    {
        var reached = new HashSet<Cell> { _room.Kept.First() };
        var queue = new Queue<Cell>(reached);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (next, edge) in EdgeKey.GetNeighbors(cell))
            {
                if (_room.Cells.Contains(next) && !_blocked.Contains(next) && !footprint.Contains(next) && !(_layout.Edges.TryGetValue(edge, out var kind) && kind.IsBlocking)
                    && reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return reached;
    }

    private bool IsTooClose((PointF Point, KnownObject Id, Angle Direction, RectangleF Box) other, KnownObject id, PointF point, Angle dir, bool anchor)
    {
        var pair = FamilyPair.FromPieces(other.Id, id);
        float closest = (GetExtent(other.Id) + GetExtent(id)) / 2;
        if (pair is not null && _grammar.Spacing.TryGetValue(pair.Value, out var spacing))
        {
            closest = other.Direction == dir ? spacing.Same : spacing.Turned;
        }

        // Keep pieces apart by their frames' measured spacing, companions only from pieces of their own object
        var otherFrames = _grammar.FrameSpacing.GetValueOrDefault(other.Id);
        var frames = _grammar.FrameSpacing.GetValueOrDefault(id);
        bool isAnchored = anchor && !other.Box.IsEmpty;
        if ((other.Id == id || isAnchored) && otherFrames is not null && frames is not null && otherFrames.TryGetValue(other.Direction, out float first) && frames.TryGetValue(dir, out float second))
        {
            closest = MathF.Max(closest, (first + second) / 2);
        }

        float du = other.Point.X - point.X, dv = other.Point.Y - point.Y;
        return du * du + dv * dv < closest * closest;
    }

    // A piece lining a wall also keeps its frame's end clearance from the walls at its ends
    private bool IsInside(KnownObject id, PointF point, Angle dir, int lining)
    {
        var rule = GetRule(id);
        float end = _grammar.EndClearance.GetValueOrDefault(id)?.GetValueOrDefault(dir) ?? 0;
        foreach ((int du, int dv, int face) in new[] { (1, 0, PlusU), (0, -1, MinusV), (-1, 0, MinusU), (0, 1, PlusV) })
        {
            float reach = rule is null ? MinStep : (face & FarFaces) != 0 ? rule.FarWallMin : rule.NearWallMin;
            reach = lining != 0 && Along(new Cell(du, dv), lining) != 0 ? MathF.Max(reach, MathF.Max(GetExtent(id) / 2, end)) : reach;
            if (!_room.Cells.Contains(_room.GetCell(new PointF(point.X + du * (reach - 0.02f), point.Y + dv * (reach - 0.02f)))))
            {
                return false;
            }
        }

        return _room.Cells.Contains(_room.GetCell(point)) && (!_clearance.TryGetClearance(id, out float least, out _) || _layout.Edges.MeasureClearance(point.X, point.Y) >= least - 0.01f);
    }

    private FurnitureFamily? GetRule(KnownObject id)
    {
        var family = id.Family;
        return family is null ? null : _grammar.Families.GetValueOrDefault(family.Value);
    }

    private float GetWallShare(KnownObject id)
    {
        var rule = GetRule(id);
        return rule is null ? 0 : rule.WallShare[GetBand(WallBands)];
    }

    private float GetExtent(KnownObject id)
    {
        float extent = GetRule(id)?.Extent ?? 0;
        return extent > 0 ? extent : MathF.Max(MinStep, _sizeShare * GetSizeSteps(id));
    }

    private float GetSizeSteps(KnownObject id) => _objects.TryFind(id, out var obj) ? MathF.Max(obj.Size.X / _layout.Lattice.StepX, obj.Size.Y / _layout.Lattice.StepY) : 1;

    private int GetBand(int[] bands) => Array.FindLastIndex(bands, band => band <= _room.HalfCells);

    private static float GetPairValue(Dictionary<FamilyPair, float> table, KnownObject first, KnownObject second, float fallback)
    {
        var pair = FamilyPair.FromPieces(first, second);
        return pair is null ? fallback : table.GetValueOrDefault(pair.Value, fallback);
    }

    private IEnumerable<PointF> GetHeapOffsets(KnownObject basis, KnownObject piece)
    {
        var pair = FamilyPair.FromPieces(basis, piece);
        if (pair is not null && _grammar.Heap.Touch.TryGetValue(pair.Value, out var offsets))
        {
            int sign = basis.Family == pair.Value.First ? 1 : -1;
            return offsets.Select(offset => new PointF(sign * offset.X, sign * offset.Y));
        }

        float touch = (GetExtent(basis) + GetExtent(piece)) / 2;
        return [new PointF(touch, 0), new PointF(-touch, 0), new PointF(0, touch), new PointF(0, -touch)];
    }

    private KnownObject? Pick(PieceFamily? family)
    {
        if (family is null)
        {
            return null;
        }

        if (!_palette.TryGetValue(family.Value, out var palette))
        {
            var rule = _grammar.Families.GetValueOrDefault(family.Value);
            var weights = rule is null ? [] : _campaign ? rule.CampaignIds : rule.MainIds;
            var main = Draw(weights);
            var second = rule is null || _rng.NextSingle() >= rule.MixShare ? null : Draw(weights.Where(pair => pair.Key != main).ToDictionary(pair => pair.Key, pair => pair.Value));
            _palette[family.Value] = palette = (main, second, rule?.MinorityShare ?? 0);
        }

        return palette.Second is not null && _rng.NextSingle() < palette.Share ? palette.Second : palette.Main;
    }

    private KnownObject? Draw(Dictionary<KnownObject, float> weights)
    {
        var allowed = weights.Where(pair => !_campaign || !_grammar.AddOnOnly.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        return allowed.Count == 0 ? null : _rng.NextWeighted(allowed);
    }

    private Angle GetDirection(KnownObject id, PointF point)
    {
        int faces = _room.Faces.GetValueOrDefault(_room.GetCell(point));
        var byFace = _grammar.Directions.GetValueOrDefault(id) ?? [];
        int face = new[] { PlusU, MinusV, MinusU, PlusV }.FirstOrDefault(face => (faces & face) != 0 && byFace.ContainsKey(face));
        return DrawDirection(id, byFace.GetValueOrDefault(face) ?? []);
    }

    // A signature's first module keeps to directions that carry companions
    private Angle DrawDirection(KnownObject id, Dictionary<Angle, float> directions)
    {
        var modules = GetModules(id);
        var kept = directions.Where(pair => modules.ContainsKey(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        return _force && kept.Count > 0 ? _rng.NextWeighted(kept) : directions.Count > 0 ? _rng.NextWeighted(directions) : 0;
    }

    private Dictionary<Angle, Companion[]> GetModules(KnownObject id) =>
        _program.Companions.GetValueOrDefault(id) ?? _grammar.SharedModules.GetValueOrDefault(id) ?? [];

    private float Draw(float[] range) => range[0] + _rng.NextSingle() * (range[1] - range[0]);
}

internal readonly record struct SceneRequest(int Region, KnownObject Anchor, PointF? At, Angle Direction, int[] Fallbacks);

internal readonly record struct LinedSpot(PointF Point, Angle Direction, float Weight, Cell Cell, int Faces, float Along);

// No partner is index -1
internal readonly record struct SeatSpot(PointF Point, int Partner);

internal readonly record struct LinedPair(LinedSpot First, LinedSpot? Second, float Weight);
