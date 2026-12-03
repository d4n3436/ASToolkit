using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Style;
using static ASToolkit.Generation.Furnishing.FurnitureGrammar;
using static ASToolkit.Generation.Furnishing.FurnitureRoom;

namespace ASToolkit.Generation.Furnishing;

internal sealed class RoomFurnisher
{
    private const float MinStep = 0.5f;
    private const int Tries = 12;
    private const int GridTries = 60;
    private const int MaxStackModules = 32;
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
    private static readonly WallSides[] Sides = [WallSides.UpperBack, WallSides.UpperSlash, WallSides.LowerBack, WallSides.LowerSlash];
    private static readonly RoomProgram EmptyProgram = new([[0, 0], [0, 0], [0, 0], [0, 0]], false, 0, [], []);

    private readonly FurnitureGrammar _grammar;
    private readonly ObjectTable _objects;
    private readonly Random _rng;
    private readonly Grid _grid;
    private readonly Occupancy _occupancy;
    private readonly IReadOnlySet<Point> _reserved;
    private readonly WallClearanceTable _clearance;
    private readonly float _sizeShare;
    private readonly bool _isRubble;
    private readonly WallSet _wallSet;
    private readonly List<Decor> _placed = [];
    private readonly HashSet<Point> _reachable = [];
    private readonly List<Angle> _keptDirections = [];
    private readonly List<float> _keptWeights = [];
    private readonly HashSet<Point> _reached = [];
    private readonly HashSet<Point> _footprint = [];
    private readonly List<Point> _openCells = [];
    private readonly Queue<Point> _reachQueue = new();

    private FurnitureRoom _room = null!;
    private RoomProgram _program = null!;
    private HashSet<Point> _blocked = [];
    private Point[] _order = [];
    private List<FloorPiece> _floor = [];
    private RoomType? _type;
    private Dictionary<PieceFamily, (KnownObject? Main, KnownObject? Second, float Share)> _palette = [];
    private Dictionary<Arrangement, int> _placedCounts = [];
    private int _anchors;
    private bool _isForced;
    private bool _isInScene;

    public RoomFurnisher(FurnitureGrammar grammar, ObjectTable objects, Random rng, Grid grid, Occupancy occupancy, WallSet wallSet, WallClearanceTable clearance, bool rubble)
    {
        _wallSet = wallSet;
        _isRubble = rubble;
        _grammar = grammar;
        _objects = objects;
        _rng = rng;
        _grid = grid;
        _occupancy = occupancy;
        _reserved = new HashSet<Point>(occupancy.Reserved);
        _clearance = clearance;
        _sizeShare = grammar.Families.Values
            .Where(family => family.Extent > 0)
            .Select(family => family.Extent / GetSizeSteps(family.Pieces[0]))
            .Order()
            .ElementAt(grammar.Families.Values.Count(family => family.Extent > 0) / 2);
    }

    public IReadOnlyList<Decor> Furnished => _placed;

    public HashSet<Point> Blocked { get; } = [];

    public void FurnishRooms(IReadOnlyList<FurnishedRoom> rooms, IReadOnlyList<SceneRequest> scenes)
    {
        var held = scenes.ToList();
        var done = new HashSet<int>();
        foreach (var region in rooms.OrderBy(region => scenes.Any(scene => scene.Room == region.Id) ? 0 : 1))
        {
            var type = region.IsHall ? RoomType.Hall : region.Type ?? RoomType.Passage;
            type = _grammar.Aliases.GetValueOrDefault(type, type);
            var own = held.Where(scene => scene.Room == region.Id).ToArray();
            done.Add(region.Id);
            if (!region.IsDressed && own.Length == 0)
            {
                continue;
            }

            var room = new FurnitureRoom(_grid, _occupancy.Walls, region.Floor, region.Cells, _reserved);
            var program = region.IsDressed ? _grammar.Types.GetValueOrDefault(type, EmptyProgram) : EmptyProgram;
            if (region.IsLong)
            {
                program = program with { Arrangements = program.Arrangements.Where(arrangement => arrangement.Family != PieceFamily.Table).ToArray() };
            }

            foreach (var scene in FurnishRoom(room, program, own, region.IsDressed ? type : null))
            {
                int[] next = scene.Fallbacks.SkipWhile(done.Contains).ToArray();
                if (next.Length > 0)
                {
                    held.Add(scene with { Room = next[0], Fallbacks = next[1..] });
                }
            }
        }

        AddGibs();
    }

    private static float GetRate(Arrangement arrangement) => arrangement.Share * arrangement.PerHundredCells.Sum();

    private static WallSides GetSharedSide(LinedSpot first, LinedSpot second) =>
        Sides.FirstOrDefault(face => (first.Faces & second.Faces & face) != 0 && GetCoordinateAcrossFace(first.Cell, face) == GetCoordinateAcrossFace(second.Cell, face));

    private static bool IsPair(LinedSpot first, LinedSpot second)
    {
        var shared = GetSharedSide(first, second);
        return shared != 0 && (first.Faces ^ second.Faces) == (shared is WallSides.UpperBack or WallSides.LowerBack ? WallSides.UpperSlash | WallSides.LowerSlash : WallSides.UpperBack | WallSides.LowerBack)
            || (first.Faces | second.Faces) is (WallSides.UpperBack | WallSides.LowerBack) or (WallSides.UpperSlash | WallSides.LowerSlash) && MathF.Abs(first.Along - second.Along) < MiddleSlack;
    }

    private static int GetSpan(WallLine side) => GetCoordinateAlongFace(side.Cells[^1], side.Face) - GetCoordinateAlongFace(side.Cells[0], side.Face) + 1;

    private static float GetLiningDistance(Lining lining, WallSides face) => (face & WallSides.Far) != 0 ? lining.FarDistance : lining.NearDistance;

    private static bool Overlaps(RectangleF first, RectangleF second)
    {
        var overlap = RectangleF.Intersect(first, second);
        return overlap is { Width: > 0.02f, Height: > 0.02f };
    }

    private static PointF FromPartner(PointF partner, Seat seat, PointF offset)
    {
        var normal = GetNormal(seat.Face);
        return new PointF(partner.X - normal.X * offset.X - normal.Y * offset.Y, partner.Y - normal.Y * offset.X - normal.X * offset.Y);
    }

    private static float GetPairValue(Dictionary<FamilyPair, float> table, KnownObject first, KnownObject second)
    {
        var pair = FamilyPair.FromPieces(first, second);
        return pair is null ? 0 : table.GetValueOrDefault(pair.Value);
    }

    private List<SceneRequest> FurnishRoom(FurnitureRoom room, RoomProgram program, SceneRequest[] scenes, RoomType? type)
    {
        _room = room;
        _type = type;
        _program = program;
        _blocked = [];
        _reachable.Clear();
        _floor = [];
        _palette = [];
        _placedCounts = [];
        _anchors = 0;
        _isInScene = true;
        var missed = new List<SceneRequest>();
        var lined = new List<SceneRequest>();
        foreach (var scene in scenes)
        {
            if (scene.At is null && _grammar.Scenes[scene.Anchor].Kind == ArrangementKind.Lined)
            {
                lined.Add(scene);
            }
            else if (!StandScene(scene))
            {
                missed.Add(scene);
            }
        }

        foreach (var group in lined.GroupBy(scene => scene.Anchor))
        {
            missed.AddRange(group.Skip(PlaceLined(group.Key, _grammar.Scenes[group.Key].Lining!, group.Count())));
        }

        _isInScene = false;

        int units = program.ByWall ? room.WallHalfCells : room.HalfCells;
        float target = DrawRandom(program.PiecesPerHundredCells[GetBand(DensityBands)]) * units / 100;
        bool big = room.HalfCells >= BigRoomCells;
        var fitting = program.Arrangements.Where(arrangement => arrangement.Family is null || !_grammar.Families.TryGetValue(arrangement.Family.Value, out var family) || _room.HalfCells >= family.MinCells).ToArray();
        var lead = fitting.FirstOrDefault(arrangement => arrangement.Signature);
        var held = fitting.Where(arrangement => _rng.NextSingle() < (arrangement == lead ? program.SignatureShare : big ? arrangement.BigShare : arrangement.Share)).ToList();
        var extra = type == RoomType.Hall ? [] : fitting.Except(held).ToList();

        for (int attempt = 0; lead is not null && held.Contains(lead) && attempt < Tries; attempt++)
        {
            if (!PlaceArrangement(lead, true))
                continue;

            _placedCounts[lead] = 1;
            break;
        }

        var left = held.ToDictionary(arrangement => arrangement, arrangement =>
            Math.Min((int)MathF.Floor(DrawRandom(arrangement.PerHundredCells) * units / 100 + _rng.NextSingle()), arrangement.MaxPerRoom) - (arrangement == lead ? 1 : 0));
        while (_anchors < target && left.Values.Any(count => count > 0))
        {
            foreach (var arrangement in held.Where(arrangement => left[arrangement] > 0).OrderBy(_ => _rng.Next()).TakeWhile(_ => _anchors < target))
            {
                left[arrangement]--;
                _placedCounts[arrangement] = _placedCounts.GetValueOrDefault(arrangement) + (PlaceArrangement(arrangement, false) ? 1 : 0);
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
            bool landed = PlaceArrangement(arrangement, false);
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
            DressRoom(type.Value);
        }

        return missed;
    }

    private void DressRoom(RoomType type)
    {
        var farCells = _room.Walls
            .Where(wall => (wall.Face & WallSides.Far) != 0)
            .SelectMany(wall => wall.Cells.Where(cell => !_room.Openings.Contains(cell)).Select(cell => (Cell: cell, wall.Face)))
            .ToArray();

        foreach (var fixture in _grammar.Fixtures)
        {
            int count = (int)MathF.Floor(fixture.Shares.GetValueOrDefault(type) * farCells.Length + _rng.NextSingle());
            _rng.Shuffle(farCells);
            for (int i = 0; i < farCells.Length && count > 0; i++)
            {
                var id = DrawRandom(fixture.Ids);
                count -= id is not null && CommitPiece(id.Value, FromWall(farCells[i].Cell, farCells[i].Face, fixture.WallDistance, GetCoordinateAlongFace(farCells[i].Cell, farCells[i].Face) + 0.5f), fixture.Z, fixture.Dirs[farCells[i].Face]) ? 1 : 0;
            }
        }

        var victims = _grammar.Victims.GetValueOrDefault(type);
        if (victims is not null)
        {
            PlaceVictims(victims);
        }

        var rubble = _grammar.Rubble;
        var cells = _room.Cells.ToArray();
        for (int pile = _isRubble ? (int)MathF.Floor(rubble.PerHundredCells.GetValueOrDefault(type) * _room.HalfCells / 100 + _rng.NextSingle()) : 0; pile > 0; pile--)
        {
            bool heap = _rng.NextSingle() < rubble.BigShare;
            var cell = cells[_rng.Next(cells.Length)];
            SplashAround(KnownObject.LyingRockDebris, new PointF(cell.X + _rng.NextSingle(), cell.Y + _rng.NextSingle()), heap ? rubble.Big : rubble.Small, heap ? rubble.BigRadius : rubble.SmallRadius,
                rubble.Z);
        }
    }

    private void CoverFarWalls(Arrangement cover)
    {
        foreach (var (face, cells) in _room.Walls.Where(wall => (wall.Face & WallSides.Far) != 0).ToArray())
        {
            for (int i = 0, bare = 0; i < cells.Length; i++)
            {
                var center = new PointF(cells[i].X + 0.5f, cells[i].Y + 0.5f);
                bare = _floor.Any(piece => MathF.Abs(piece.Point.X - center.X) <= 1.5f && MathF.Abs(piece.Point.Y - center.Y) <= 1.5f) ? 0 : bare + 1;
                if (bare != BareWallCells)
                    continue;

                var stretch = cells[(i + 1 - BareWallCells)..(i + 1)];
                if (cover.Kind == ArrangementKind.Heap)
                {
                    PlaceHeap(0, 0, new WallFace(face, stretch[BareWallCells / 2]));
                }
                else
                {
                    PlaceRun(face, stretch, GetCoordinateAlongFace(stretch[0], face) + 0.5f, cover.Family!.Value, cover.Members, DrawModules(cover));
                }

                bare = 0;
            }
        }
    }

    private int DrawModules(Arrangement arrangement)
    {
        float[] weights = arrangement.Family is not null && _grammar.Families.TryGetValue(arrangement.Family.Value, out var family) ? family.RunWeights : [];
        return weights.Length > 0 && arrangement.Kind is ArrangementKind.Far or ArrangementKind.Near
            ? 1 + _rng.NextWeighted(weights)
            : _rng.Next(arrangement.Modules[0], arrangement.Modules[1] + 1);
    }

    private bool PlaceArrangement(Arrangement arrangement, bool force)
    {
        if (arrangement.Family is not null && _grammar.Families.GetValueOrDefault(arrangement.Family.Value)?.IsSymmetricGroup == true
            && _placedCounts.GetValueOrDefault(arrangement) > 0)
        {
            return false;
        }

        int before = _anchors;
        int modules = DrawModules(arrangement);
        var id = PickObject(arrangement.Family);

        _isForced = force;
        switch (arrangement.Kind)
        {
            case ArrangementKind.Grid or ArrangementKind.Open when id is not null && _room.Interior.Length > 0:
                PlaceGrid(arrangement.Family!.Value, arrangement.Kind == ArrangementKind.Open ? 1 : modules);
                break;
            case ArrangementKind.Far or ArrangementKind.Near or ArrangementKind.Grid or ArrangementKind.Open:
                bool far = arrangement.Kind != ArrangementKind.Near;
                var runs = _room.Walls.Where(wall => (wall.Face & WallSides.Far) != 0 == far).ToArray();
                for (int attempt = 0; runs.Length > 0 && _anchors == before && attempt < Tries; attempt++)
                {
                    var (face, cells) = runs[_rng.NextWeighted(runs.Select(run => (float)run.Cells.Length).ToArray())];
                    PlaceRun(face, cells, GetCoordinateAlongFace(cells[0], face) + 0.5f + _rng.NextSingle() * (cells.Length - 1), arrangement.Family!.Value, arrangement.Members,
                        arrangement.Kind == ArrangementKind.Open ? 1 : modules);
                }

                break;
            case ArrangementKind.Heap:
                PlaceHeap(arrangement.OpenShare, arrangement.NearShare, null);
                break;
        }

        _isForced = false;
        return _anchors > before;
    }

    private void PlaceAlongEveryWall(Arrangement arrangement)
    {
        bool far = arrangement.Kind == ArrangementKind.Far;
        var spots = _room.Walls
            .Where(wall => (wall.Face & WallSides.Far) != 0 == far)
            .SelectMany(wall => Enumerable.Range(0, WallSteps * (wall.Cells.Length - 1) + 1).Select(step => (wall.Face, wall.Cells, Along: GetCoordinateAlongFace(wall.Cells[0], wall.Face) + 0.5f + step / (float)WallSteps)))
            .ToArray();

        _rng.Shuffle(spots);
        int before = _anchors;
        _isForced = true;
        for (int i = 0; i < spots.Length && _anchors == before; i++)
        {
            PlaceRun(spots[i].Face, spots[i].Cells, spots[i].Along, arrangement.Family!.Value, arrangement.Members, arrangement.Modules[0]);
        }

        _isForced = false;
    }

    private void PlaceRun(WallSides face, Point[] cells, float along, PieceFamily lead, Dictionary<PieceFamily, float> members, int modules)
    {
        var sequence = _grammar.Families[lead].Sequences.TryGetValue(face, out var sequences) ? sequences[_rng.NextWeighted(sequences.Select(entry => entry.Weight).ToArray())] : null;
        int count = sequence?.Directions.Length ?? modules;
        Angle? runDirection = null;
        if (sequence is null && count == 1 && _grammar.Families[lead].RunWeights.Length > 1)
        {
            var first = PickObject(lead);
            if (first is not null && TryGetDirections(first.Value, face, out var directions) && directions.Count > 0)
            {
                var drawn = DrawDirection(first.Value, directions);
                if (IsNarrow(first.Value, drawn, _grammar.Families[lead].Step))
                {
                    runDirection = drawn;
                    count = 2 + _rng.NextWeighted(_grammar.Families[lead].RunWeights.AsSpan(1));
                }
            }
        }

        int before = _floor.Count;
        for (int placed = 0; placed < count && along < GetCoordinateAlongFace(cells[^1], face) + 1;)
        {
            var family = sequence is not null || placed == 0 || members.Count == 0 ? lead : _rng.NextWeighted(members);
            var id = PickObject(family);
            if (id is null)
            {
                break;
            }

            var wall = cells[Math.Min(cells.Length - 1, (int)(along - GetCoordinateAlongFace(cells[0], face)))];
            float gap = _grammar.Families[lead].RunGap;
            var start = FromWall(wall, face, _grammar.Families[family].WallDistance, along);
            if (gap > 0 && HasNearRunPiece(before, lead, start, gap))
                break;

            var direction = sequence?.Directions[placed] ?? (family == lead ? runDirection : null) ?? (TryGetDirections(id.Value, face, out var directions) ? DrawDirection(id.Value, directions) : 0);
            if (family == lead && _grammar.Families[lead].RunWeights.Length > 0)
            {
                runDirection = direction;
            }

            placed += PlaceModule(id.Value, start, direction, face) ? 1 : 0;
            along += sequence?.Step ?? _grammar.Families[family].Step;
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

    private LinedSpot[] GetLinedSpots(KnownObject id, Lining lining, bool includeMiddles)
    {
        var sides = Sides
            .SelectMany(face => _room.Cells
                .Where(cell => (_room.Faces[cell] & face) != 0 && !_room.Pillars.Contains(GetBeyond(cell, face)))
                .GroupBy(cell => GetCoordinateAcrossFace(cell, face))
                .Select(side => new WallLine(face, side.OrderBy(cell => GetCoordinateAlongFace(cell, face)).ToArray())))
            .ToArray();

        if (sides.Length == 0)
        {
            return [];
        }

        if (!_grammar.Directions.TryGetValue(id, out var faces))
        {
            return [];
        }

        int shortest = sides.Min(GetSpan);
        var spots = new List<LinedSpot>();
        foreach (var (mask, dirs) in faces)
        {
            var walls = new[] { mask & (WallSides.UpperBack | WallSides.LowerBack), mask & (WallSides.UpperSlash | WallSides.LowerSlash) }.Where(wall => wall != 0).ToArray();
            var places = walls.Length == 2
                ? _room.Cells.Where(cell => (_room.Faces[cell] & mask) == mask && walls.All(wall => !_room.Pillars.Contains(GetBeyond(cell, wall))) && walls.All(wall => IsEnd(wall, cell)) == includeMiddles)
                    .Select(cell => (Cell: cell, Along: 0f))
                : sides.Where(side => side.Face == mask && IsEnd(mask, side.Cells[0])).SelectMany(side => GetPlaces(side, includeMiddles));

            foreach ((var cell, float along) in places)
            {
                var at = walls.Aggregate(new PointF(along, along), (point, wall) => wall is WallSides.UpperBack or WallSides.LowerBack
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

        bool IsEnd(WallSides face, Point cell) => GetSideSpan(face, cell) <= SquareRatio * (_room.Cells.Max(other => GetCoordinateAcrossFace(other, face)) - _room.Cells.Min(other => GetCoordinateAcrossFace(other, face)) + 1);
        int GetSideSpan(WallSides face, Point cell) => GetSpan(sides.First(side => side.Face == face && GetCoordinateAcrossFace(side.Cells[0], face) == GetCoordinateAcrossFace(cell, face)));

        IEnumerable<(Point Cell, float Along)> GetPlaces(WallLine side, bool middle)
        {
            float shift = (lining.NearDistance - lining.FarDistance) / 2;
            float center = (GetCoordinateAlongFace(side.Cells[0], side.Face) + GetCoordinateAlongFace(side.Cells[^1], side.Face) + 1) / 2f + (side.Face is WallSides.UpperBack or WallSides.LowerBack ? -shift : shift);
            return middle
                ? [(side.Cells.MinBy(cell => MathF.Abs(GetCoordinateAlongFace(cell, side.Face) + 0.5f - center)), center)]
                : side.Cells.Select(cell => (cell, GetCoordinateAlongFace(cell, side.Face) + 0.5f));
        }
    }

    private bool IsClearLined(KnownObject id, Lining lining, LinedSpot spot)
    {
        var pads = GetModules(id)[spot.Direction].Where(piece => piece.Id == lining.Id).ToArray();
        var first = pads.First(piece => piece.Slot == 0);
        var points = pads.Select(pad => new PointF(spot.Point.X + pad.U, spot.Point.Y + pad.V)).Append(spot.Point);
        return !points.Any(point => _room.Openings.Any(cell => point.DistanceTo(new PointF(cell.X + 0.5f, cell.Y + 0.5f)) < OpeningReach))
            && pads.All(pad => Sides.Where(wall => (spot.Faces & wall) != 0).All(wall =>
            {
                var normal = GetNormal(wall);
                float reach = GetLiningDistance(lining, wall) - 0.5f;
                var probe = new PointF(spot.Point.X + pad.U + normal.X * reach, spot.Point.Y + pad.V + normal.Y * reach);
                return MathF.Abs((pad.U - first.U) * normal.X + (pad.V - first.V) * normal.Y) > 0.01f || (_room.Faces.GetValueOrDefault(_room.GetCell(probe)) & wall) != 0;
            }));
    }

    private void PlaceGrid(PieceFamily family, int modules)
    {
        var id = PickObject(family);
        if (id is null)
        {
            return;
        }

        var rule = _grammar.Families[family];
        int rows = rule.IsSymmetricGroup ? (modules >= 4 && modules % 2 == 0 ? 2 : 1) : modules >= 4 ? 2 : 1;
        float extent = GetExtent(id.Value);
        float step = rule.IsSymmetricGroup && rows == 1 && modules >= LongRow ? extent : MathF.Max(extent, rule.GridStep), across = MathF.Max(extent, rule.GridAcross);
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        foreach (var cell in _room.Cells)
        {
            minX = Math.Min(minX, cell.X);
            maxX = Math.Max(maxX, cell.X);
            minY = Math.Min(minY, cell.Y);
            maxY = Math.Max(maxY, cell.Y);
        }

        bool alongU = maxX - minX >= maxY - minY;
        var seeds = modules == 1 ? GetOpenCells() : _room.Interior;
        if (_order.Length < seeds.Length)
        {
            _order = new Point[seeds.Length];
        }

        var order = _order.AsSpan(0, seeds.Length);
        seeds.CopyTo(order);
        _rng.Shuffle(order);
        Span<PointF> points = modules <= MaxStackModules ? stackalloc PointF[modules] : new PointF[modules];
        for (int attempt = 0; attempt < Math.Min(GridTries, order.Length); attempt++)
        {
            FillGridPoints(order[attempt], points);
            if (!CanPlaceGrid(id.Value, points))
                continue;

            foreach (var point in points)
            {
                PlaceModule(id.Value, point, GetDirection(id.Value, point));
            }

            return;
        }

        for (int attempt = 0, placed = 0; attempt < Tries && placed == 0; attempt++)
        {
            FillGridPoints(seeds[_rng.Next(seeds.Length)], points);
            foreach (var point in points)
            {
                placed += _room.Interior.Contains(_room.GetCell(point)) && PlaceModule(id.Value, point, GetDirection(id.Value, point)) ? 1 : 0;
            }
        }

        void FillGridPoints(Point seed, Span<PointF> target)
        {
            for (int i = 0; i < target.Length; i++)
            {
                (int line, int place) = Math.DivRem(i, rows);
                float along = line * step, side = place * across;
                target[i] = alongU ? new PointF(seed.X + 0.5f + along, seed.Y + 0.5f + side) : new PointF(seed.X + 0.5f + side, seed.Y + 0.5f + along);
            }
        }
    }

    private bool CanPlaceGrid(KnownObject id, ReadOnlySpan<PointF> points)
    {
        foreach (var point in points)
        {
            if (!_room.Interior.Contains(_room.GetCell(point)) || !CanPlaceModule(id, point, GetDirection(id, point)))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanPlaceModule(KnownObject id, PointF point, Angle direction) =>
        IsInside(id, point, direction, WallSides.None) && IsFree(GetBox(id, point)) && IsWhole(id, point, direction) && CanCommit(id, point, 0, direction, isModule: true);

    private ReadOnlySpan<Point> GetOpenCells()
    {
        float[] steps = _program.OpenSteps;
        if (steps.Length == 0)
        {
            return _room.Interior;
        }

        int step = _rng.NextWeighted(steps) + 1;
        _openCells.Clear();
        foreach (var cell in _room.Interior)
        {
            int wallSteps = _room.WallSteps.GetValueOrDefault(cell);
            if (step == steps.Length ? wallSteps >= step : wallSteps == step)
            {
                _openCells.Add(cell);
            }
        }

        return _openCells.Count > 0 ? CollectionsMarshal.AsSpan(_openCells) : _room.Interior;
    }

    private void PlaceHeap(float openShare, float nearShare, WallFace? at)
    {
        var heap = _grammar.Heap;
        var coreFamily = _rng.NextWeighted(heap.Core);
        var core = PickObject(coreFamily);
        var members = new List<HeapMember>();
        for (int attempt = 0; core is not null && members.Count == 0 && attempt < Tries; attempt++)
        {
            var point = GetHeapSpot(core.Value, openShare, nearShare, at);
            if (point is not null && PlaceModule(core.Value, point.Value, GetDirection(core.Value, point.Value)))
            {
                members.Add(new HeapMember(point.Value, core.Value));
            }
        }

        bool isOpen = members.Count > 0 && _room.WallSteps.GetValueOrDefault(_room.GetCell(members[0].Point)) > 0;
        for (int i = 1, size = _rng.Next(heap.Size[0], heap.Size[1] + 1); members.Count > 0 && members.Count < size && i < HeapTries * size; i++)
        {
            var id = PickObject(_rng.NextWeighted(heap.Mix.GetValueOrDefault(coreFamily, heap.Core)));
            if (id is null)
            {
                continue;
            }

            var piece = id.Value;
            bool byWall = !isOpen && _rng.NextSingle() < (GetRule(piece)?.WallShare[GetBand(WallBands)] ?? 0);

            var origin = members[0].Point;
            float distance = GetRule(piece)?.WallDistance ?? MinStep;

            var along = !byWall ? [] : _room.Walls
                .SelectMany(wall => wall.Cells.Select(cell => FromWall(cell, wall.Face, distance, GetCoordinateAlongFace(cell, wall.Face) + 0.5f)))
                .Where(spot => MathF.Abs(spot.X - origin.X) + MathF.Abs(spot.Y - origin.Y) <= HeapReach)
                .OrderBy(spot => MathF.Abs(spot.X - origin.X) + MathF.Abs(spot.Y - origin.Y))
                .ToArray();

            var landed = members
                .OrderByDescending(member => MathF.Pow(_rng.NextSingle(), 1 / MathF.Max(1, GetPairValue(heap.Pairs, member.Id, piece))))
                .SelectMany(member => GetHeapOffsets(member.Id, piece).OrderBy(_ => _rng.Next()).Select(offset => new PointF(member.Point.X + offset.X, member.Point.Y + offset.Y)))
                .Where(spot => _room.WallSteps.GetValueOrDefault(_room.GetCell(spot)) == 0 == byWall)
                .Concat(along)
                .Cast<PointF?>()
                .FirstOrDefault(spot => PlaceModule(piece, spot!.Value, GetDirection(piece, spot.Value)));

            if (landed is not null)
            {
                members.Add(new HeapMember(landed.Value, piece));
            }
        }

        foreach (var member in members)
        {
            StackOn(member.Id, member.Point);
        }

        var truck = members.Count > 0 && _rng.NextSingle() < heap.ParkedShare ? PickObject(PieceFamily.Truck) : null;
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

        var top = PickObject(_rng.NextWeighted(stack.On));
        var offset = stack.Offsets[_rng.Next(stack.Offsets.Length)];
        if (top is not null)
        {
            var spot = new PointF(point.X + offset.X, point.Y + offset.Y);
            CommitPiece(top.Value, spot, stack.Z, GetDirection(top.Value, spot));
        }
    }

    private PointF? GetHeapSpot(KnownObject id, float openShare, float nearShare, WallFace? at)
    {
        float distance = GetRule(id)?.WallDistance ?? 0;
        if (at is null && _room.Walls.Count == 0)
        {
            return null;
        }

        if (at is not null)
        {
            return FromWall(at.Value.Wall, at.Value.Face, distance, GetCoordinateAlongFace(at.Value.Wall, at.Value.Face) + 0.5f);
        }

        if (_rng.NextSingle() < openShare && _room.Interior.Length > 0)
        {
            var cell = _room.Interior[_rng.Next(_room.Interior.Length)];
            return new PointF(cell.X + 0.5f, cell.Y + 0.5f);
        }

        bool near = _rng.NextSingle() < nearShare;
        var sides = _room.Walls
            .Where(line => (line.Face & WallSides.Far) == 0 == near)
            .DefaultIfEmpty(_room.Walls[0])
            .ToArray();

        var (face, cells) = sides[_rng.Next(sides.Length)];
        var wall = cells[_rng.Next(cells.Length)];
        return FromWall(wall, face, distance, GetCoordinateAlongFace(wall, face) + 0.5f);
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
                PlaceArrangement(arrangement, true);
            }

            if (_anchors == before && arrangement.Kind is ArrangementKind.Far or ArrangementKind.Near)
            {
                PlaceAlongEveryWall(arrangement);
            }

            if (_anchors != before || !first || _room.Interior.Length <= 0)
                return _anchors > before;

            _isForced = true;
            PlaceGrid(arrangement.Family!.Value, 1);
            _isForced = false;

            return _anchors > before;
        }

        var point = _room.ToLattice(scene.At.Value);
        _floor.Add(new FloorPiece(point, scene.Anchor, scene.Direction, RectangleF.Empty));
        _isForced = true;
        StandCompanions(scene.Anchor, point, scene.Direction);
        _isForced = false;
        return true;
    }

    private bool PlaceModule(KnownObject id, PointF point, Angle direction, WallSides face = WallSides.None)
    {
        var box = GetBox(id, point, face);
        if (!IsInside(id, point, direction, face) || !IsFree(box) || !IsWhole(id, point, direction) || !CommitPiece(id, point, 0, direction, isModule: true))
        {
            return false;
        }

        _floor[^1] = new FloorPiece(point, id, direction, box);
        _anchors++;
        StandCompanions(id, point, direction);

        _isForced = false;
        return true;
    }

    private bool IsWhole(KnownObject id, PointF point, Angle direction)
    {
        if (!GetModules(id).TryGetValue(direction, out var companions))
        {
            return true;
        }

        foreach (var companion in companions)
        {
            if (companion.Id == id && companion.Share >= 1 && !CanCommit(id, new PointF(point.X + companion.U, point.Y + companion.V), companion.Z, companion.Direction, isModule: false))
            {
                return false;
            }
        }

        return true;
    }

    private RectangleF GetBox(KnownObject id, PointF point, WallSides face = WallSides.None)
    {
        float extent = GetExtent(id), depth = face == WallSides.None ? extent : MathF.Min(extent, 2 * (GetRule(id)?.WallDistance ?? MinStep));
        float spanU = face is WallSides.UpperBack or WallSides.LowerBack ? depth : extent, spanV = face is WallSides.UpperBack or WallSides.LowerBack ? extent : depth;
        return new RectangleF(point.X - spanU / 2, point.Y - spanV / 2, spanU, spanV);
    }

    private bool IsInFront(PointF front, PointF behind)
    {
        var near = _room.ToWorld(front);
        var far = _room.ToWorld(behind);
        return near.Y > far.Y && MathF.Abs(near.X - far.X) < FrontSpan && front.DistanceTo(behind) < _grammar.Splatter.FrontReach;
    }

    private float GetWallReach(PointF point, WallSides side)
    {
        return _occupancy.Walls.CastRay(point.ToVector2(), side, _occupancy.Cells, 3);
    }

    private bool IsFree(RectangleF box)
    {
        foreach (var piece in _floor)
        {
            if (Overlaps(piece.Box, box))
            {
                return false;
            }
        }

        return true;
    }

    private bool HasNearRunPiece(int count, PieceFamily lead, PointF point, float gap)
    {
        for (int i = 0; i < count; i++)
        {
            if (_floor[i].Id.Family == lead && _floor[i].Point.DistanceTo(point) < gap)
            {
                return true;
            }
        }

        return false;
    }

    private void StandCompanions(KnownObject id, PointF point, Angle direction)
    {
        var slots = GetModules(id)
            .GetValueOrDefault(direction, [])
            .GroupBy(companion => (companion.Id.Family, companion.Slot))
            .ToArray();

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
            if ((!_isForced || slot.Key.Slot != 0) && !(_rng.NextSingle() < share))
                continue;

            var companion = options[_rng.NextWeighted(options.Select(option => option.Share).ToArray())];
            var shift = PointF.Empty;
            if (below is not null && below.Max(option => option.Z) < companion.Z - TierGap)
            {
                shift = shifts[below.Key];
                companion = companion with { U = companion.U + shift.X, V = companion.V + shift.Y };
            }
            else if (!_isInScene && TryDrawSpot(new CompanionKey(id, direction, companion.Id), companion.Z, spots, out var spot))
            {
                shift = new PointF(spot.U - companion.U, spot.V - companion.V);
                companion = companion with { U = spot.U, V = spot.V, Z = spot.Z, Direction = spot.Direction };
            }

            if (CommitPiece(companion.Id, new PointF(point.X + companion.U, point.Y + companion.V), companion.Z, companion.Direction))
            {
                shifts[slot.Key] = shift;
                spots.Add(new PointF(companion.U, companion.V));
            }
        }
    }

    private bool TryDrawSpot(CompanionKey key, float z, List<PointF> taken, out CompanionSpot spot)
    {
        var free = _grammar.Spots
            .GetValueOrDefault(key, [])
            .Where(found => MathF.Abs(found.Z - z) <= TierGap && taken.All(other => other.DistanceTo(new PointF(found.U, found.V)) >= SpotGap))
            .ToArray();

        spot = free.Length > 0 ? free[_rng.Next(free.Length)] : default;
        return free.Length > 0;
    }

    private bool CanCommit(KnownObject id, PointF point, float z, Angle direction, bool isModule)
    {
        var world = _room.ToWorld(point);
        var cell = _room.GetCell(point);
        _footprint.Clear();
        if (z <= 0)
        {
            _occupancy.AddFootprint(id, world, _footprint);
        }

        _footprint.IntersectWith(_room.Cells);
        bool standing = IsStanding(id, z);
        if (_grammar.AddOnOnly.Contains(id) || !_room.Cells.Contains(cell) || standing && !isModule && !IsInside(id, point, direction, WallSides.None) || _reserved.Contains(cell) && (standing || !_isInScene)
            || _footprint.Overlaps(_room.Openings))
        {
            return false;
        }

        if (standing)
        {
            foreach (var other in _floor)
            {
                if (IsTooClose(other, id, point, direction, isModule))
                {
                    return false;
                }
            }
        }

        if (!IsJoinedWithoutFootprint())
        {
            return false;
        }

        if (standing)
        {
            foreach (var piece in _placed)
            {
                if (piece.Id.IsCorpse && IsInFront(point, piece.Point))
                {
                    return false;
                }
            }
        }

        return _occupancy.CanPlace(id, world, z, _isInScene, direction);
    }

    private bool IsCorpseCramped(PointF point) =>
        GetWallReach(point, WallSides.LowerBack) < _grammar.Splatter.NearWallReach || GetWallReach(point, WallSides.LowerSlash) < _grammar.Splatter.NearWallReach || _floor.Any(piece => IsInFront(piece.Point, point));

    private bool IsStanding(KnownObject id, float z) => z <= 0 && !id.IsAttached && (id.Family is not null || _objects.GetBlocking(id) == BlockingClass.Solid);

    private bool CommitPiece(KnownObject id, PointF point, float z, Angle direction, bool isModule = false)
    {
        if (!CanCommit(id, point, z, direction, isModule) || id.IsCorpse && IsCorpseCramped(point))
        {
            return false;
        }


        var world = _room.ToWorld(point);
        var cell = _room.GetCell(point);
        _blocked.UnionWith(_footprint);
        Blocked.UnionWith(_footprint);
        if (_footprint.Count > 0)
        {
            _reachable.Clear();
        }

        if (IsStanding(id, z))
        {
            _floor.Add(new FloorPiece(point, id, direction, RectangleF.Empty));
        }

        _occupancy.AddObject(id, world, z, direction);

        if (_isInScene && _objects.GetBlocking(id) != BlockingClass.Solid)
        {
            _occupancy.ReserveCells(Enumerable.Range(-1, 3).SelectMany(du => Enumerable.Range(-1, 3).Select(dv => new Point(cell.X + du, cell.Y + dv))));
        }

        byte[] payload = id switch
        {
            KnownObject.Crate => CratePayload.CreateEmpty(),
            KnownObject.TeleportPad => [0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0],
            _ => []
        };

        var pose = _grammar.Poses.GetValueOrDefault(id);
        var seat = pose is not null && _objects.Contains(id)
            ? pose.Seats.GetValueOrDefault(direction.GetFrameDirection(_objects[id].Directions).Value)
            : null;
        if (pose is not null && seat is not null && !IsSeated(pose, seat, point))
        {
            direction = pose.DrawLying(_rng);
        }

        AddObject(id, point, z, direction, payload);
        if (id.IsCorpse)
        {
            AddObject(KnownObject.BloodPool, point, 0, _rng.NextAngle());
            SplashAround(KnownObject.SmallBloodPool, point, _grammar.Splatter.CorpseBlood, _grammar.Splatter.CorpseRadius);
        }

        foreach (var attached in _grammar.Attached.GetValueOrDefault(id) ?? [])
        {
            if (attached.WallSet is not null && attached.WallSet != _wallSet || attached.ExceptIn is not null && attached.ExceptIn == _type)
                continue;

            var at = new PointF(point.X + attached.U, point.Y + attached.V);
            if (_rng.NextSingle() < attached.Share)
            {
                CommitPiece(attached.Id, at, 0, GetAttachedDir(id, direction, attached.Id, at));
            }
        }

        return true;
    }

    private Angle GetAttachedDir(KnownObject owner, Angle direction, KnownObject id, PointF point)
    {
        if (_grammar.DummyDirs.TryGetValue(owner, out var dirs) && id == KnownObject.ZDummy && _objects.Contains(owner))
            return dirs[direction.GetDirectionIndex(_objects[owner].Directions) % dirs.Length];

        return _grammar.Directions.ContainsKey(id) ? GetDirection(id, point) : direction;
    }

    private void AddObject(KnownObject id, PointF point, float z, Angle direction, ReadOnlySpan<byte> payload = default) =>
        _placed.Add(new Decor(id, point, z, direction, payload.ToArray()));

    private void PlaceVictims(VictimRule rule)
    {
        var splatter = _grammar.Splatter;
        var beside = _floor
            .Where(piece => rule.Beside.Length == 0 || rule.Beside.Any(family => piece.Id.Family == family))
            .Select(piece => piece.Point)
            .ToArray();

        var cells = _room.Cells.ToArray();
        int count = (int)MathF.Floor(rule.PerHundredCells * _room.HalfCells / 100 + _rng.NextSingle())
                    - _placed.Count(piece => piece.Id.IsCorpse && _room.Cells.Contains(_room.GetCell(piece.Point)));
        for (int unit = 0; unit < count; unit++)
        {
            bool corpse = _rng.NextSingle() < splatter.CorpseShare;
            var id = _rng.NextSingle() < rule.ScientistShare ? KnownObject.ScientistCorpse : KnownObject.SoldierCorpse;
            var pose = _grammar.Poses[id];
            var direction = _rng.NextWeighted(pose.Pictures);
            var seat = pose.Seats.GetValueOrDefault(direction);
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                float angle = _rng.NextSingle() * 2 * MathF.PI, reach = DrawRandom(splatter.Reach);
                var cell = cells[_rng.Next(cells.Length)];
                var basis = beside.Length > 0 ? beside[_rng.Next(beside.Length)] : new PointF(cell.X + 0.5f, cell.Y + 0.5f);
                var point = beside.Length > 0 ? new PointF(basis.X + MathF.Cos(angle) * reach, basis.Y + MathF.Sin(angle) * reach) : basis;
                int partner = -1;
                if (corpse && seat is not null)
                {
                    var seated = GetSeat(pose, seat);
                    if (seated is null || !IsSeated(pose, seat, seated.Value.Point))
                        continue;

                    (point, partner) = (seated.Value.Point, seated.Value.Partner);
                }

                var box = GetBox(id, point);
                bool free = _floor
                    .Select((piece, index) => index == partner ? !piece.Box.Contains(point) : !Overlaps(piece.Box, box) && piece.Point.DistanceTo(point) >= GetExtent(piece.Id) / 2)
                    .All(clear => clear);
                if (corpse && (!free || _placed.Any(piece => piece.Id.IsCorpse && piece.Point.DistanceTo(point) < splatter.Gap)))
                    continue;

                if (corpse ? CommitPiece(id, point, 0, direction) : IsFloor(point) && SplashAround(KnownObject.SmallBloodPool, point, splatter.Blood, splatter.Radius) > 0)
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
        return new SeatSpot(FromWall(cell, seat.Face, seat.WallDistance[_wallSet], GetCoordinateAlongFace(cell, seat.Face) + _rng.NextSingle()), -1);
    }

    private PointF[] GetFaceOffsets(CorpsePose pose, Seat seat, KnownObject id, Angle direction)
    {
        var offsets = pose.Partners.FirstOrDefault(pair => id.Family == pair.Key).Value;
        if (offsets is null || !_objects.Contains(id))
        {
            return [];
        }

        int picture = direction.GetDirectionIndex(_objects[id].Directions);
        var face = !offsets.Pictures.Contains(picture) ? [] : picture == seat.Picture ? offsets.Same : offsets.Turned;
        return face.Where(offset => MathF.Abs(offset.Y) < GetExtent(id) / 2).ToArray();
    }

    private bool IsSeated(CorpsePose pose, Seat seat, PointF point)
    {
        var wall = _occupancy.Walls.FindNearestWall(point.ToVector2());
        var normal = GetNormal(seat.Face);
        bool between = wall is not null && _floor.Any(piece =>
        {
            float along = (piece.Point.X - point.X) * normal.X + (piece.Point.Y - point.Y) * normal.Y;
            float across = (piece.Point.X - point.X) * normal.Y + (piece.Point.Y - point.Y) * normal.X;
            return along > 0 && along < wall.Value.Distance && MathF.Abs(across) <= SeatReach;
        });

        return wall is not null && !between && wall.Value.Side == seat.Face && MathF.Abs(wall.Value.Distance - seat.WallDistance[_wallSet]) <= SeatSlack
               || _floor.Any(piece => GetFaceOffsets(pose, seat, piece.Id, piece.Direction).Any(offset => FromPartner(piece.Point, seat, offset).DistanceTo(point) <= SeatSlack));
    }

    private int SplashAround(KnownObject id, PointF center, int[] count, float radius, float z = 0)
    {
        int splashed = 0;
        for (int drop = _rng.Next(count[0], count[1] + 1); drop > 0; drop--)
        {
            float angle = _rng.NextSingle() * 2 * MathF.PI, distance = radius * _rng.NextSingle();
            var point = new PointF(center.X + MathF.Cos(angle) * distance, center.Y + MathF.Sin(angle) * distance);
            if (!IsFloor(point))
                continue;
            
            AddObject(id, point, z, _rng.NextAngle());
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
            .Select(piece => piece.Point)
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
                AddObject(KnownObject.FlyingGibs, cluster[_rng.Next(cluster.Count)], 0, _rng.NextAngle());
            }
        }
    }

    private bool IsJoinedWithoutFootprint()
    {
        var kept = _room.Kept;
        if (_footprint.Count == 0 || kept.Count == 0)
        {
            return true;
        }

        if (_reachable.Count == 0)
        {
            FindReachableCells(false, _reachable);
        }

        FindReachableCells(true, _reached);
        foreach (var cell in kept)
        {
            if (!_reached.Contains(cell))
            {
                return false;
            }
        }

        foreach (var cell in _reachable)
        {
            if (!_footprint.Contains(cell) && !_reached.Contains(cell))
            {
                return false;
            }
        }

        return true;
    }

    private void FindReachableCells(bool excludeFootprint, HashSet<Point> reached)
    {
        reached.Clear();
        foreach (var first in _room.Kept)
        {
            reached.Add(first);
            _reachQueue.Enqueue(first);
            break;
        }

        while (_reachQueue.TryDequeue(out var cell))
        {
            for (int index = 0; index < 4; index++)
            {
                var (next, edge) = GetNeighbor(cell, index);
                if (_room.Cells.Contains(next) && !_blocked.Contains(next) && !(excludeFootprint && _footprint.Contains(next)) && !_occupancy.Walls.IsShut(edge)
                    && reached.Add(next))
                {
                    _reachQueue.Enqueue(next);
                }
            }
        }
    }

    private bool IsTooClose(FloorPiece other, KnownObject id, PointF point, Angle direction, bool anchor)
    {
        var pair = FamilyPair.FromPieces(other.Id, id);
        float closest = (GetExtent(other.Id) + GetExtent(id)) / 2;
        if (pair is not null && _grammar.Spacing.TryGetValue(pair.Value, out var spacing))
        {
            closest = other.Direction == direction ? spacing.Same : spacing.Turned;
        }

        var otherFrames = _grammar.FrameSpacing.GetValueOrDefault(other.Id);
        var frames = _grammar.FrameSpacing.GetValueOrDefault(id);
        bool isAnchored = anchor && !other.Box.IsEmpty;
        if ((other.Id == id || isAnchored) && otherFrames is not null && frames is not null && otherFrames.TryGetValue(other.Direction, out float first) && frames.TryGetValue(direction, out float second))
        {
            closest = MathF.Max(closest, (first + second) / 2);
        }

        float du = other.Point.X - point.X, dv = other.Point.Y - point.Y;
        return du * du + dv * dv < closest * closest;
    }

    private bool IsInside(KnownObject id, PointF point, Angle direction, WallSides lining)
    {
        var rule = GetRule(id);
        float end = _grammar.EndClearance.GetValueOrDefault(id)?.GetValueOrDefault(direction) ?? 0;
        foreach (var (step, side) in FurnitureRoom.Neighbors)
        {
            float reach = rule is null ? MinStep : (side & WallSides.Far) != 0 ? rule.FarWallMin : rule.NearWallMin;
            reach = lining != WallSides.None && GetCoordinateAlongFace(new Point(step), lining) != 0 ? MathF.Max(reach, MathF.Max(GetExtent(id) / 2, end)) : reach;
            if (!_room.Cells.Contains(_room.GetCell(new PointF(point.X + step.Width * (reach - 0.02f), point.Y + step.Height * (reach - 0.02f)))))
            {
                return false;
            }
        }

        return _room.Cells.Contains(_room.GetCell(point)) && (!_clearance.TryGetClearance(id, out float least, out _) || _occupancy.Walls.MeasureClearance(_room.ToWorld(point)) >= least - 0.01f);
    }

    private FurnitureFamily? GetRule(KnownObject id)
    {
        var family = id.Family;
        return family is null ? null : _grammar.Families.GetValueOrDefault(family.Value);
    }

    private float GetExtent(KnownObject id)
    {
        float extent = GetRule(id)?.Extent ?? 0;
        return extent > 0 ? extent : MathF.Max(MinStep, _sizeShare * GetSizeSteps(id));
    }

    private float GetSizeSteps(KnownObject id) => _objects.Contains(id) ? MathF.Max(_objects[id].Size.X / _grid.Step.X, _objects[id].Size.Y / _grid.Step.Y) : 1;

    private int GetBand(int[] bands) => Array.FindLastIndex(bands, band => band <= _room.HalfCells);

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

    private KnownObject? PickObject(PieceFamily? family)
    {
        if (family is null)
        {
            return null;
        }

        if (!_palette.TryGetValue(family.Value, out var palette))
        {
            var rule = _grammar.Families.GetValueOrDefault(family.Value);
            var weights = rule is null ? [] : rule.Ids;
            var main = DrawRandom(weights);
            var second = rule is null || _rng.NextSingle() >= rule.MixShare ? null : DrawRandom(weights.Where(pair => pair.Key != main).ToDictionary(pair => pair.Key, pair => pair.Value));
            _palette[family.Value] = palette = (main, second, rule?.MinorityShare ?? 0);
        }

        return palette.Second is not null && _rng.NextSingle() < palette.Share ? palette.Second : palette.Main;
    }

    private KnownObject? DrawRandom(Dictionary<KnownObject, float> weights)
    {
        var allowed = weights.Where(pair => !_grammar.AddOnOnly.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        return allowed.Count == 0 ? null : _rng.NextWeighted(allowed);
    }

    private Angle GetDirection(KnownObject id, PointF point)
    {
        var faces = _room.Faces.GetValueOrDefault(_room.GetCell(point));
        if (!_grammar.Directions.TryGetValue(id, out var byFace))
        {
            return 0;
        }

        var face = WallSides.None;
        foreach (var candidate in Sides)
        {
            if ((faces & candidate) != 0 && byFace.ContainsKey(candidate))
            {
                face = candidate;
                break;
            }
        }

        return byFace.TryGetValue(face, out var directions) ? DrawDirection(id, directions) : 0;
    }

    private bool TryGetDirections(KnownObject id, WallSides face, [NotNullWhen(true)] out Dictionary<Angle, float>? directions)
    {
        directions = null;
        return _grammar.Directions.TryGetValue(id, out var byFace) && (byFace.TryGetValue(face, out directions) || byFace.TryGetValue(WallSides.None, out directions));
    }

    private bool IsNarrow(KnownObject id, Angle direction, float step) =>
        _grammar.FrameSpacing.GetValueOrDefault(id)?.TryGetValue(direction, out float frame) == true && frame <= step;

    private Angle DrawDirection(KnownObject id, Dictionary<Angle, float> directions)
    {
        var modules = GetModules(id);
        if (_isForced)
        {
            _keptDirections.Clear();
            _keptWeights.Clear();
            foreach (var pair in directions)
            {
                if (modules.ContainsKey(pair.Key))
                {
                    _keptDirections.Add(pair.Key);
                    _keptWeights.Add(pair.Value);
                }
            }

            if (_keptDirections.Count > 0)
                return _keptDirections[_rng.NextWeighted(CollectionsMarshal.AsSpan(_keptWeights))];
        }

        return directions.Count > 0 ? _rng.NextWeighted(directions) : 0;
    }

    private IReadOnlyDictionary<Angle, Companion[]> GetModules(KnownObject id)
    {
        if (_program.Companions.TryGetValue(id, out var modules) || _grammar.SharedModules.TryGetValue(id, out modules))
            return modules;

        return FrozenDictionary<Angle, Companion[]>.Empty;
    }

    private float DrawRandom(float[] range) => range[0] + _rng.NextSingle() * (range[1] - range[0]);
}
