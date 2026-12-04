using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Structure;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Stages;

internal sealed class FightPlanner
{
    private const int FightReach = 1000;
    private const float MinFightShare = 0.02f;
    private const float WaveRoomShare = 2f / 17;
    private const int LargeAreaPixels = 400_000;
    private const float OpeningAmbushShare = 0.7f;
    private const float PureShare = 0.29f;
    private const float MixedVariantMax = 0.82f;
    private static readonly float[] OpeningRanks = [0.17f, 0.4f, 0.5f, 0.67f, 0.8f, 0.8f, 0.83f, 1, 1, 1];
    private static readonly int[] WaveCounts = [2, 3];
    private static readonly float[] SpotShares = [0.25f, 0.5f, 0.75f];

    private readonly EncounterModel _model;
    private readonly ObjectTable _objects;
    private readonly Level _level;
    private readonly Flow _flow;
    private readonly Grid _grid;
    private readonly Dictionary<int, Point[]> _cells;
    private readonly LevelBrief _brief;
    private readonly Random _rng;

    private readonly Occupancy _occupancy;
    private readonly StructureBuilder _structure;
    private readonly List<int> _chosen = [];
    private readonly List<int> _climaxes = [];
    private readonly List<PlannedFight> _fights = [];
    private readonly Dictionary<int, float> _spawnedRest = [];
    private readonly Dictionary<int, List<Link>> _doors = [];
    private Room[] _rooms = [];
    private Dictionary<KnownObject, float> _monsters = [];
    private Dictionary<int, Link> _triggers = [];
    private float[] _targets = [];
    private int[] _openings = [];
    private HashSet<int> _ambushes = [];
    private Dictionary<KnownObject, int> _opensAt = [];
    private Dictionary<int, int> _standing = [];
    private Dictionary<int, float> _ambushTargets = [];
    private KnownObject? _pending;

    public FightPlanner(EncounterModel model, ObjectTable objects, Level level, Flow flow, Dictionary<int, Point[]> cells, LevelBrief brief, Random rng, Occupancy occupancy, StructureBuilder structure)
    {
        _occupancy = occupancy;
        _structure = structure;
        _model = model;
        _objects = objects;
        _level = level;
        _flow = flow;
        _grid = level.Grid;
        _cells = cells;
        _brief = brief;
        _rng = rng;
    }

    public IReadOnlyList<PlannedFight> PlanFights(int hitPoints)
    {
        _rooms = _level.Rooms
            .Where(IsFightRoom)
            .OrderBy(room => _flow.Order[room.Id])
            .ThenBy(room => room.Id)
            .ToArray();

        _monsters = _brief.Monsters.ToDictionary();
        if (_rooms.Length == 0 || _monsters.Count == 0)
        {
            return [];
        }

        int least = (int)(MinFightShare * hitPoints);
        int skirmishHitPoints = _monsters.Keys.Min(GetHitPoints) < least ? (int)(hitPoints * _model.SkirmishShare) : 0;
        hitPoints -= skirmishHitPoints;
        FindTriggers();
        float firstExcess = ChooseFights(hitPoints);
        MarkAmbushes(hitPoints);
        _standing = _rooms.GroupBy(room => room.Phase).ToDictionary(phase => phase.Key, phase => phase.Sum(room =>
        {
            float roomArea = room.Cells.Count * _grid.UnitPixels;
            return (int)(roomArea * _model.GetStandingDensities(_brief.WallSet, Flow.IsLong(room), roomArea)[^1]);
        }));

        if (firstExcess > 0)
        {
            _spawnedRest[_rooms[_chosen[0]].Phase] = firstExcess;
        }

        _ambushTargets = _ambushes.ToDictionary(index => index, index => _targets[index]);
        DrawStandingFights();
        SpreadUnspawned(SpawnRest());
        AddSkirmishes(skirmishHitPoints, least);
        return _fights.OrderBy(fight => fight.Order).ToArray();
    }

    public bool IsFightRoom(Room room) =>
        room.Kind != RoomKind.Joint && (room.Role & (RoomRole.Closet | RoomRole.Secret | RoomRole.Start)) == 0 && _flow.Order.ContainsKey(room.Id) && _cells.ContainsKey(room.Id) && (!_level.Rooms.Any(other => other.Role.HasFlag(RoomRole.SecondWing)) || room.Role.HasFlag(RoomRole.SecondWing));

    public IEnumerable<int> GetPhaseRooms(int phase) => _level.Rooms
        .Where(room => room.Phase == phase && IsFightRoom(room))
        .OrderByDescending(room => _cells[room.Id].Length)
        .Select(room => room.Id);

    public Point[] GetSpotsAhead(IEnumerable<int> rooms, Vector2 center, int radius)
    {
        var inside = _structure.Cells.Keys.Where(cell => Vector2.Distance(_grid.GetCenter(cell), center) < radius).ToHashSet();
        var around = _occupancy.MeasureDistances(_structure.PlayerCell, inside);
        var trigger = _grid.GetCell(center);
        int reached = _occupancy.Distance.GetValueOrDefault(trigger, 0);
        var through = _occupancy.MeasureDistances(trigger);
        return rooms
            .SelectMany(room => _occupancy.ListFreeCells(_cells[room], room, true))
            .Where(cell => IsOffScreen(_grid.GetCenter(cell), center, radius, _grid.CellSide) && !inside.Contains(cell) && through.TryGetValue(cell, out int walk) && (!around.TryGetValue(cell, out int detour) || detour > reached + walk))
            .OrderBy(cell => Vector2.Distance(_grid.GetCenter(cell), center))
            .ToArray();
    }

    public Vector2[] ListClosetSpots(Door door, float margin)
    {
        var middle = _grid.GetEdgeCenter(door.Origin);
        return _cells[_level[door.A].Role.HasFlag(RoomRole.Closet) ? door.A : door.B]
            .SelectMany(cell => SpotShares.SelectMany(u => SpotShares.Select(v => _grid.ToWorld(new Vector2(cell.X + u, cell.Y + v)))))
            .Where(spot => !_occupancy.IsInWall(spot, margin))
            .OrderBy(spot => Vector2.Distance(spot, middle))
            .ToArray();
    }

    private static KnownObject[] InterleaveKinds(KnownObject[] monsters)
    {
        var variants = monsters
            .GroupBy(id => id)
            .Select(variant => (Id: variant.Key, Count: variant.Count()))
            .ToArray();

        int[] placed = new int[variants.Length];
        var order = new KnownObject[monsters.Length];
        for (int position = 0; position < order.Length; position++)
        {
            int next = Enumerable.Range(0, variants.Length).MaxBy(i => (float)variants[i].Count * (position + 1) / order.Length - placed[i]);
            order[position] = variants[next].Id;
            placed[next]++;
        }

        return order;
    }

    private static bool IsOffScreen(Vector2 point, Vector2 center, float radius, float step)
    {
        var offset = Vector2.Abs(point - center);
        var half = (EncounterModel.Screen / 2).ToVector2();

        return offset.X >= half.X + radius + step || offset.Y >= half.Y + radius + step;
    }

    private void FindTriggers()
    {
        bool isBlackout = _level.TryFindRoom(RoomRole.Trigger, out int trigger);
        _doors.Clear();
        foreach (var link in _flow.Links.Where(link => link.IsChoke && !(isBlackout && link.To == trigger)))
        {
            if (!_doors.TryGetValue(link.To, out var links))
            {
                links = [];
                _doors.Add(link.To, links);
            }

            links.Add(link);
        }

        var lastMarked = _rooms.Where(IsMarked).MaxBy(room => _flow.Order[room.Id]);
        _triggers = [];
        foreach (var room in _rooms)
        {
            var link = FindTrigger(room) ?? (IsMarked(room) ? GetEarlierChokes(room).MaxBy(_flow.GetEnteredOrder) : null);
            var fitted = link is null || room == lastMarked ? null : FitSpawnRadius(room, link);
            if (fitted is not null)
            {
                _triggers[room.Id] = fitted;
            }
        }
    }

    private float ChooseFights(int hitPoints)
    {
        float area = _rooms.Sum(room => room.Cells.Count);
        int count = Math.Clamp((int)MathF.Round(_model.FightsPerScreen * MeasureScreens()), 1, _rooms.Length);
        _targets = new float[_rooms.Length];
        int[][] phases = Enumerable.Range(0, _rooms.Length)
            .GroupBy(index => _rooms[index].Phase)
            .Select(phase => phase.ToArray())
            .ToArray();

        float shares = _rooms.Sum(room => room.FightShare);
        float[] weights = phases.Select(members => members.Sum(index => _rooms[index].Cells.Count) * (members.Any(index => _triggers.ContainsKey(_rooms[index].Id)) ? 1 : 1 - _brief.SpawnedShare)).ToArray();
        for (int phaseIndex = 0; phaseIndex < phases.Length; phaseIndex++)
        {
            int[] members = phases[phaseIndex];
            if (shares > 0)
            {
                int[] marked = members.Where(index => IsMarked(_rooms[index])).ToArray();
                foreach (int index in marked)
                {
                    _targets[index] = hitPoints * _rooms[index].FightShare / shares;
                }

                if (marked.Length > 1)
                {
                    _climaxes.Add(marked.MaxBy(index => _targets[index]));
                }

                _chosen.AddRange(marked);
                continue;
            }

            float phaseArea = members.Sum(index => _rooms[index].Cells.Count);
            float phaseHitPoints = hitPoints * weights[phaseIndex] / Math.Max(1, weights.Sum());
            int phaseFights = Math.Clamp((int)MathF.Round(count * phaseArea / area), 1, members.Length);
            float before = 0;
            var positions = new Dictionary<int, float>();
            foreach (int index in members)
            {
                positions[index] = before / phaseArea;
                before += _rooms[index].Cells.Count;
            }

            var picked = new List<int>();
            var slots = Enumerable.Range(0, phaseFights)
                .Select(slot => (slot + 0.5f) / phaseFights)
                .ToList();

            if (phaseFights > 1)
            {
                var drawn = _model.ClimaxPositions;
                float target = drawn[_rng.Next(drawn.Count)];
                int[] chokes = members.Where(index => _triggers.ContainsKey(_rooms[index].Id) && Math.Abs(positions[index] - target) <= 0.5f / phaseFights).ToArray();
                picked.Add((chokes.Length > 0 ? chokes : members).MinBy(index => Math.Abs(positions[index] - target)));
                slots.Remove(slots.MinBy(slot => Math.Abs(slot - target)));
                _climaxes.Add(picked[0]);
            }

            foreach (float slot in slots)
            {
                picked.Add(members.Where(index => !picked.Contains(index)).MinBy(index => Math.Abs(positions[index] - slot)));
            }

            float restWeight = picked.Skip(_climaxes.Contains(picked[0]) ? 1 : 0).Sum(index => GetFightWeight(_rooms[index]));
            float rest = phaseHitPoints * (phaseFights > 1 ? 1 - _model.ClimaxShare : 1);
            foreach (int index in picked)
            {
                _targets[index] = _climaxes.Contains(index) ? phaseHitPoints * _model.ClimaxShare : rest * GetFightWeight(_rooms[index]) / restWeight;
            }

            _chosen.AddRange(picked);
        }

        _chosen.Sort();
        if (_chosen.Count <= 1 || _brief.NewMonsters.Count > 0)
        {
            return 0;
        }

        float firstExcess = MathF.Max(0, _targets[_chosen[0]] - _chosen.Skip(1).Min(index => _targets[index]) * (1 - _brief.SpawnedShare) / 2);
        _targets[_chosen[0]] -= firstExcess;
        return firstExcess;
    }

    private void MarkAmbushes(int hitPoints)
    {
        var newKinds = _brief.NewMonsters;
        var opened = DrawOpenings(newKinds.Count);
        _openings = opened.Select(opening => opening.Fight).ToArray();
        _ambushes = opened
            .Where(opening => opening.IsAmbush)
            .Select(opening => opening.Fight)
            .ToHashSet();

        float spawned = _ambushes.Sum(index => _targets[index]);
        foreach (int index in _climaxes.Concat(_chosen.Except(_climaxes).OrderBy(_ => _rng.Next())).Where(index => _triggers.ContainsKey(_rooms[index].Id) && !_openings.Contains(index)))
        {
            int at = _chosen.IndexOf(index);
            var door = _triggers[_rooms[index].Id].Point;
            if (!(spawned + _targets[index] / 2 <= _brief.SpawnedShare * hitPoints))
            {
                continue;
            }

            var close = new[] { at - 1, at + 1 }
                .Where(neighbor => neighbor >= 0 && neighbor < _chosen.Count && _ambushes.Contains(_chosen[neighbor]))
                .Select(neighbor => _rooms[_chosen[neighbor]])
                .Where(neighbor => _triggers[neighbor.Id].Id != _triggers[_rooms[index].Id].Id && Vector2.Distance(_triggers[neighbor.Id].Point, door) <= FightReach && !(IsMarked(neighbor) && IsMarked(_rooms[index])))
                .ToArray();

            int entered = _flow.GetEnteredOrder(_triggers[_rooms[index].Id]);
            if (close.Any(neighbor => neighbor.Phase != _rooms[index].Phase || Math.Abs(_flow.GetEnteredOrder(_triggers[neighbor.Id]) - entered) > 1))
            {
                continue;
            }

            foreach (var neighbor in close)
            {
                var earlier = _flow.GetEnteredOrder(_triggers[neighbor.Id]) <= entered ? _triggers[neighbor.Id] : _triggers[_rooms[index].Id];
                var neighborTrigger = FitSpawnRadius(neighbor, earlier);
                var roomTrigger = neighborTrigger is null ? null : FitSpawnRadius(_rooms[index], earlier);
                if (neighborTrigger is not null && roomTrigger is not null)
                {
                    _triggers[neighbor.Id] = neighborTrigger;
                    _triggers[_rooms[index].Id] = roomTrigger;
                }
            }

            _ambushes.Add(index);
            spawned += _targets[index];
        }

        _opensAt = newKinds.Select((kind, order) => KeyValuePair.Create(kind, order < _openings.Length ? _openings[order] : int.MaxValue)).ToDictionary();
    }

    private void DrawStandingFights()
    {
        float carry = 0;
        var phaseLeft = _chosen
            .Where(index => !_ambushes.Contains(index))
            .GroupBy(index => _rooms[index].Phase)
            .ToDictionary(phase => phase.Key, phase => phase.Sum(index => _targets[index]));

        foreach (int index in _chosen.OrderBy(_ambushes.Contains))
        {
            var room = _rooms[index];
            int opening = _openings.AsSpan().IndexOf(index);
            var offered = GetOpenedKinds(index);
            bool isAmbush = _ambushes.Contains(index);
            float target = _targets[index] + carry + (isAmbush ? TakeRestOfBudget(index) : 0);
            if (!isAmbush)
            {
                offered = opening < 0 ? KeepSturdyKinds(offered, (phaseLeft[room.Phase] + carry) / Math.Max(1, _standing[room.Phase])) : offered;
                phaseLeft[room.Phase] -= _targets[index];
            }

            int slots = isAmbush ? int.MaxValue : (int)MathF.Ceiling(_standing[room.Phase] * Math.Min(1, target / Math.Max(1, phaseLeft[room.Phase] + target)));
            var group = DrawGroup(offered, target, opening >= 0 ? _brief.NewMonsters[opening] : null, slots);
            int fightHitPoints = group.Sum(GetHitPoints);
            carry = target - fightHitPoints;
            if (!isAmbush)
            {
                _standing[room.Phase] -= group.Count;
                if (_standing[room.Phase] <= 0)
                {
                    _spawnedRest[room.Phase] = _spawnedRest.GetValueOrDefault(room.Phase) + carry;
                    carry = 0;
                }
            }

            if (group.Count > 0 && !isAmbush)
            {
                _fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, fightHitPoints, SplitEncounters(group), GetNearest(room), null, null));
            }
            else if (group.Count > 0)
            {
                AddAmbushFight(room, group);
            }
        }

        if (carry > 0 && _chosen.Count > 0)
        {
            int lastPhase = _rooms[_chosen.OrderBy(_ambushes.Contains).Last()].Phase;
            _spawnedRest[lastPhase] = _spawnedRest.GetValueOrDefault(lastPhase) + carry;
        }
    }

    private float SpawnRest()
    {
        float unspawned = 0;
        foreach (int phase in _spawnedRest.Keys.Order().ToArray())
        {
            float rest = _spawnedRest[phase] + unspawned;
            int last = Array.FindLastIndex(_rooms, room => room.Phase <= phase && HasFightTrigger(room));
            unspawned = last < 0 ? rest : 0;
            if (last < 0)
            {
                continue;
            }

            var group = DrawGroup(GetOpenedKinds(last), rest, null, int.MaxValue);
            if (group.Count > 0)
            {
                AddAmbushFight(_rooms[last], group);
            }
        }

        return unspawned;
    }

    private void SpreadUnspawned(float unspawned)
    {
        foreach (int index in _chosen.Where(index => !_ambushes.Contains(index)).OrderByDescending(index => _flow.Order[_rooms[index].Id]))
        {
            var room = _rooms[index];
            var group = unspawned > 0 ? DrawGroup(KeepSturdyKinds(GetOpenedKinds(index), unspawned / Math.Max(1, _standing[room.Phase])), unspawned, null, _standing[room.Phase]) : [];
            if (group.Count > 0)
            {
                _fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, group.Sum(GetHitPoints), SplitEncounters(group), GetNearest(room), null, null));
                _standing[room.Phase] -= group.Count;
                unspawned -= group.Sum(GetHitPoints);
            }
        }
    }

    private void AddSkirmishes(int skirmishHitPoints, int least)
    {
        int skirmishes = skirmishHitPoints > 0 ? (int)MathF.Round(_model.SkirmishesPerScreen * MeasureScreens()) : 0;
        _pending = null;
        for (int i = 0; i < skirmishes; i++)
        {
            int index = (int)((i + 0.5f) / skirmishes * _rooms.Length);
            var offered = GetOpenedKinds(index - 1);
            if (offered.Count == 0)
            {
                continue;
            }

            var room = _rooms[index];
            var group = DrawGroup(offered, Math.Min(skirmishHitPoints / (float)skirmishes, least - 1), null, _standing[room.Phase]);
            if (group.Sum(GetHitPoints) >= least)
            {
                continue;
            }

            _standing[room.Phase] -= group.Count;
            if (group.Count > 0)
            {
                _fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, group.Sum(GetHitPoints), [group], GetNearest(room), null, null, IsSkirmish: true));
            }
        }
    }

    private float MeasureScreens() => _level.Rooms.Sum(room => room.Cells.Count) * _grid.UnitPixels / (EncounterModel.Screen.Width * EncounterModel.Screen.Height);

    private float TakeRestOfBudget(int index)
    {
        float share = _ambushTargets[index], taken = 0;
        foreach (int phase in _spawnedRest.Keys.Where(phase => phase <= _rooms[index].Phase).ToArray())
        {
            float left = _ambushTargets.Where(pair => _rooms[pair.Key].Phase >= phase).Sum(pair => pair.Value);
            float part = left <= share ? _spawnedRest[phase] : _spawnedRest[phase] * share / left;
            taken += part;
            _spawnedRest[phase] -= part;
            if (left <= share)
            {
                _spawnedRest.Remove(phase);
            }
        }

        _ambushTargets.Remove(index);
        return taken;
    }

    private Dictionary<KnownObject, float> KeepSturdyKinds(Dictionary<KnownObject, float> offered, float each)
    {
        var strong = offered.Where(pair => GetHitPoints(pair.Key) >= each).ToDictionary();
        return strong.Count > 0 || offered.Count == 0 ? strong : offered.OrderByDescending(pair => GetHitPoints(pair.Key)).Take(1).ToDictionary();
    }

    private Dictionary<KnownObject, float> GetOpenedKinds(int last) => _monsters.Where(pair => _opensAt.GetValueOrDefault(pair.Key, -1) <= last).ToDictionary();

    private bool HasFightTrigger(Room room)
    {
        if (_triggers.ContainsKey(room.Id))
        {
            return true;
        }

        var choke = FindAnyChoke(room);
        return choke is not null && _triggers.TryAdd(room.Id, choke);
    }

    private void AddAmbushFight(Room room, List<KnownObject> group)
    {
        var closet = FindClosetDoor(room);
        closet = closet is not null && ListClosetSpots(closet.Value, group.Max(_occupancy.GetSize) / 2).Length > 0 ? closet : null;
        int[] spawnerRooms = closet is not null ? [closet.Value.A == room.Id ? closet.Value.B : closet.Value.A] : _rooms.Where(other => _flow.Order[other.Id] >= _flow.Order[room.Id] && other.Phase == room.Phase).Select(other => other.Id).ToArray();
        var main = _triggers[room.Id];
        var earlier = GetTriggerChokes(room)
            .Where(link => _flow.GetEnteredOrder(link) < _flow.GetEnteredOrder(main))
            .Select(link => FitSpawnRadius(room, link))
            .OfType<Link>()
            .ToArray();

        var waves = closet is null ? SplitWaves(group, earlier.Length + 1) : [group];
        var links = earlier
            .TakeLast(waves.Length - 1)
            .Append(main)
            .ToArray();

        if (closet is null && waves.Length == 1 && room.Cells.Count * _grid.UnitPixels >= LargeAreaPixels && _rng.NextSingle() < WaveRoomShare)
        {
            int waveCount = Math.Min(WaveCounts[_rng.Next(WaveCounts.Length)], group.Count);
            var waveTrigger = new FightTrigger(main.To, main.Id, main.Radius);
            var mixed = InterleaveKinds(group.ToArray());
            for (int wave = 0; wave < waveCount; wave++)
            {
                var part = mixed[(mixed.Length * wave / waveCount)..(mixed.Length * (wave + 1) / waveCount)].ToList();
                _fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, part.Sum(GetHitPoints), SplitGroup(part), spawnerRooms, waveTrigger, null));
            }

            return;
        }

        for (int wave = 0; wave < waves.Length; wave++)
        {
            _fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, waves[wave].Sum(GetHitPoints), SplitGroup(waves[wave]), spawnerRooms, new FightTrigger(links[wave].To, links[wave].Id, links[wave].Radius), closet));
        }
    }

    private int[] GetNearest(Room room) => _rooms.Where(other => other.Phase == room.Phase).OrderBy(other => Math.Abs(_flow.Order[other.Id] - _flow.Order[room.Id])).Select(other => other.Id).ToArray();

    private bool IsMarked(Room room) => room.FightShare > 0;

    private Link? FitSpawnRadius(Room room, Link link)
    {
        var planned = _flow.Links[link.Id];
        ReadOnlySpan<int> radii = [planned.Radius, planned.Cover];
        foreach (int radius in radii)
        {
            var fitted = planned with { Radius = radius };
            if (GetSpotsAhead(GetPhaseRooms(room.Phase), fitted.Point, fitted.Radius).Length > 0)
            {
                return fitted;
            }
        }

        return null;
    }

    private FightOpening[] DrawOpenings(int count)
    {
        int[] ranked = _chosen.OrderBy(index => _targets[index]).ToArray();
        var picked = new List<FightOpening>();
        for (int kind = 0; kind < Math.Min(count, _chosen.Count); kind++)
        {
            bool ambush = _rng.NextSingle() < OpeningAmbushShare;
            float rank = OpeningRanks[_rng.Next(OpeningRanks.Length)] * (ranked.Length - 1);
            int[] free = Enumerable.Range(0, ranked.Length)
                .Where(position => picked.All(opening => opening.Fight != ranked[position]))
                .ToArray();

            int[] lighter = free.Where(position => position <= (ranked.Length - 1) / 2).ToArray();
            free = lighter.Length > 0 ? lighter : free;

            int[] fitting = free.Where(position => _triggers.ContainsKey(_rooms[ranked[position]].Id) == ambush).ToArray();
            int at = (fitting.Length > 0 ? fitting : free).MinBy(position => MathF.Abs(position - rank));
            picked.Add(new FightOpening(ranked[at], (ambush || _rooms[ranked[at]].Kind == RoomKind.Hall) && _triggers.ContainsKey(_rooms[ranked[at]].Id)));
        }

        return picked.OrderBy(opening => opening.Fight).ToArray();
    }

    private List<KnownObject> DrawGroup(Dictionary<KnownObject, float> offered, float target, KnownObject? forced, int maxCount)
    {
        var group = forced is null ? new List<KnownObject>() : [forced.Value];
        if (offered.Count == 0)
        {
            return group;
        }

        var pending = _pending is not null && offered.Keys.Any(id => id.MonsterFamily == _pending) ? _pending : null;
        var family = forced?.MonsterFamily ?? pending ?? _rng.NextWeighted(offered.GroupBy(pair => pair.Key.MonsterFamily).ToDictionary(kind => kind.Key, kind => kind.Sum(pair => pair.Value * GetHitPoints(pair.Key))));
        var variants = offered.Where(pair => pair.Key.MonsterFamily == family).ToArray();
        if (variants.Length > 1 && _rng.NextSingle() < PureShare)
        {
            var kept = forced?.MonsterFamily == family ? forced.Value : variants[DrawVariant(variants, new int[variants.Length], 0)].Key;
            variants = variants.Where(pair => pair.Key == kept).ToArray();
        }

        int[] hitPoints = variants.Select(pair => GetHitPoints(pair.Key)).ToArray();
        int[] counts = variants.Select(pair => group.Count(id => id == pair.Key)).ToArray();
        float total = group.Sum(GetHitPoints);
        while (true)
        {
            int drawn = DrawVariant(variants, counts, group.Count);
            if (total + hitPoints[drawn] / 2f > target || group.Count >= maxCount)
            {
                _pending = group.Count == 0 ? family : null;
                return group;
            }

            group.Add(variants[drawn].Key);
            counts[drawn]++;
            total += hitPoints[drawn];
        }
    }

    private int DrawVariant(KeyValuePair<KnownObject, float>[] variants, int[] counts, int size)
    {
        bool anyOpen = Enumerable.Range(0, variants.Length).Any(IsOpen);
        int[] allowed = Enumerable.Range(0, variants.Length)
            .Where(i => !anyOpen || IsOpen(i))
            .ToArray();

        float roll = _rng.NextSingle() * allowed.Sum(i => variants[i].Value);
        foreach (int i in allowed)
        {
            roll -= variants[i].Value;
            if (roll <= 0)
            {
                return i;
            }
        }

        return allowed[^1];
        bool IsOpen(int i) => counts[i] < MixedVariantMax * (size + 1);
    }

    private Link? FindTrigger(Room room) => _doors.TryGetValue(room.Id, out var links) ? links[0] : GetTriggerChokes(room).LastOrDefault();

    private Link? FindAnyChoke(Room room) => _flow.Links
        .Where(link => link.IsChoke)
        .Where(link => IsFightRoom(_level[link.To]) && _level[link.To].Phase <= room.Phase && _flow.Order[link.To] <= _flow.Order[room.Id])
        .Select(link => FitSpawnRadius(room, link))
        .OfType<Link>()
        .MaxBy(_flow.GetEnteredOrder);

    private IEnumerable<Link> GetEarlierChokes(Room room) => _doors
        .Where(door => IsEarlierFightRoom(door.Key, room))
        .SelectMany(door => door.Value);

    private bool IsEarlierFightRoom(int id, Room room) => _level[id].Phase == room.Phase && _flow.Order[id] <= _flow.Order[room.Id] && IsFightRoom(_level[id]);

    private Link[] GetTriggerChokes(Room room)
    {
        var points = _cells[room.Id].Select(_grid.GetCenter).ToArray();
        var center = new Vector2(points.Average(point => point.X), points.Average(point => point.Y));
        var linked = _flow.Links
            .Where(link => link.From == room.Id || link.To == room.Id)
            .Select(link => link.From == room.Id ? link.To : link.From)
            .Append(room.Id)
            .ToHashSet();

        return GetEarlierChokes(room)
            .Where(link => linked.Contains(link.To) && Vector2.Distance(link.Point, center) <= _model.SpawnerReach)
            .OrderBy(_flow.GetEnteredOrder)
            .ToArray();
    }

    private List<KnownObject>[] SplitWaves(List<KnownObject> group, int max)
    {
        var waves = SplitEncounters(InterleaveKinds(group.Skip(1).ToArray()).Prepend(group[0]).ToList(), max);
        return waves
            .Skip(1)
            .Append(waves[0])
            .ToArray();
    }

    private Door? FindClosetDoor(Room room) => _level.Rooms
        .Where(closet => closet.Role.HasFlag(RoomRole.Closet) && closet.Kind != RoomKind.Joint)
        .SelectMany(closet => _level.Doors.Where(door => door.Style == DoorStyle.SpawnWall && (door.A == room.Id && door.B == closet.Id || door.B == room.Id && door.A == closet.Id)))
        .Cast<Door?>()
        .FirstOrDefault();

    private float GetFightWeight(Room room) => MathF.Pow(room.Cells.Count, _model.AreaExponent);

    private List<KnownObject>[] SplitEncounters(List<KnownObject> group, int max = int.MaxValue)
    {
        var counts = _model.EncountersPerFight;
        int count = Math.Min(Math.Min(counts[_rng.Next(counts.Count)], max), group.Count);
        if (count <= 1)
        {
            return [group];
        }

        int lead = Math.Clamp((int)MathF.Round(group.Count * _model.LeadShare), 1, group.Count - count + 1);
        var encounters = new List<List<KnownObject>> { group.Take(lead).ToList() };
        var rest = group.Skip(lead).ToList();
        for (int i = 0; i < count - 1; i++)
        {
            int size = rest.Count / (count - 1 - i);
            encounters.Add(rest.Take(size).ToList());
            rest = rest.Skip(size).ToList();
        }

        return encounters.ToArray();
    }

    private List<KnownObject>[] SplitGroup(List<KnownObject> group)
    {
        var sizes = _model.SpawnerSizes;
        var spawners = new List<List<KnownObject>>();
        for (int taken = 0; taken < group.Count; taken += spawners[^1].Count)
        {
            spawners.Add(group.Skip(taken).Take(sizes[_rng.Next(sizes.Count)]).ToList());
        }

        return spawners.ToArray();
    }

    private int GetHitPoints(KnownObject id) => _objects.GetValueOrDefault(id).MaxHp;
}
