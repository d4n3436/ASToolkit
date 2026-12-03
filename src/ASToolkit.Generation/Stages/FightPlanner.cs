using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Stages;

internal sealed class FightPlanner
{
    public const int FightReach = 1000;
    private const float MinFightShare = 0.02f;
    private const float WaveRoomShare = 2f / 17;
    private const int LargeAreaPixels = 400_000;
    private static readonly FightRule Rule = new([0.17f, 0.4f, 0.5f, 0.67f, 0.8f, 0.8f, 0.83f, 1, 1, 1], 0.7f, 0.29f, 0.82f);
    private static readonly int[] WaveCounts = [2, 3];

    private readonly EncounterModel _model;
    private readonly ObjectTable _objects;
    private readonly Level _level;
    private readonly Flow _flow;
    private readonly Grid _grid;
    private readonly Dictionary<int, Point[]> _cells;
    private readonly LevelBrief _brief;
    private readonly Random _rng;
    private readonly Dictionary<int, HashSet<Point>> _sets = [];
    private KnownObject? _pending;

    public FightPlanner(EncounterModel model, ObjectTable objects, Level level, Flow flow, Dictionary<int, Point[]> cells, LevelBrief brief, Random rng)
    {
        _model = model;
        _objects = objects;
        _level = level;
        _flow = flow;
        _grid = level.Grid;
        _cells = cells;
        _brief = brief;
        _rng = rng;
    }

    public static bool IsOffScreen(Vector2 point, Vector2 center, float radius, float step)
    {
        var offset = Vector2.Abs(point - center);
        var half = (EncounterModel.Screen / 2).ToVector2();

        return offset.X >= half.X + radius + step || offset.Y >= half.Y + radius + step;
    }

    public IReadOnlyList<PlannedFight> PlanFights(int hitPoints)
    {
        var rooms = _level.Rooms
            .Where(IsFightRoom)
            .OrderBy(room => _flow.Order[room.Id])
            .ThenBy(room => room.Id)
            .ToArray();

        var monsters = _brief.Monsters.ToDictionary();
        if (rooms.Length == 0 || monsters.Count == 0)
        {
            return [];
        }

        int least = (int)(MinFightShare * hitPoints);
        int skirmishHitPoints = monsters.Keys.Min(GetHitPoints) < least ? (int)(hitPoints * _model.SkirmishShare) : 0;
        hitPoints -= skirmishHitPoints;
        float area = rooms.Sum(room => room.Cells.Count);
        bool isBlackout = _level.TryFindRoom(RoomRole.Trigger, out int trigger);
        var doors = _flow.Links.Where(link => link.IsChoke && !(isBlackout && link.To == trigger)).ToLookup(link => link.To);
        var lastMarked = rooms.Where(IsMarked).MaxBy(room => _flow.Order[room.Id]);
        var triggers = rooms
            .Select(room => (Room: room, Link: FindTrigger(room, doors, rooms) ?? (IsMarked(room) ? FindEarlierChoke(room, doors) : null)))
            .Where(pair => pair.Link is not null && pair.Room != lastMarked && CanSpawn(rooms, pair.Room, pair.Link))
            .ToDictionary(pair => pair.Room.Id, pair => pair.Link!);

        float floor = _level.Rooms.Sum(room => room.Cells.Count) * _grid.UnitPixels / (EncounterModel.Screen.Width * EncounterModel.Screen.Height);
        int count = Math.Clamp((int)MathF.Round(_model.FightsPerScreen * floor), 1, rooms.Length);
        var chosen = new List<int>();
        var climaxes = new List<int>();
        float[] targets = new float[rooms.Length];
        int[][] phases = Enumerable.Range(0, rooms.Length)
            .GroupBy(index => rooms[index].Phase)
            .Select(phase => phase.ToArray())
            .ToArray();

        float shares = rooms.Sum(room => room.FightShare);
        float[] weights = phases.Select(members => members.Sum(index => rooms[index].Cells.Count) * (members.Any(index => triggers.ContainsKey(rooms[index].Id)) ? 1 : 1 - _brief.SpawnedShare)).ToArray();
        for (int phaseIndex = 0; phaseIndex < phases.Length; phaseIndex++)
        {
            int[] members = phases[phaseIndex];
            if (shares > 0)
            {
                int[] marked = members.Where(index => IsMarked(rooms[index])).ToArray();
                foreach (int index in marked)
                {
                    targets[index] = hitPoints * rooms[index].FightShare / shares;
                }

                if (marked.Length > 1)
                {
                    climaxes.Add(marked.MaxBy(index => targets[index]));
                }

                chosen.AddRange(marked);
                continue;
            }

            float phaseArea = members.Sum(index => rooms[index].Cells.Count);
            float phaseHitPoints = hitPoints * weights[phaseIndex] / Math.Max(1, weights.Sum());
            int phaseFights = Math.Clamp((int)MathF.Round(count * phaseArea / area), 1, members.Length);
            float before = 0;
            var positions = new Dictionary<int, float>();
            foreach (int index in members)
            {
                positions[index] = before / phaseArea;
                before += rooms[index].Cells.Count;
            }

            var picked = new List<int>();
            var slots = Enumerable.Range(0, phaseFights)
                .Select(slot => (slot + 0.5f) / phaseFights)
                .ToList();

            if (phaseFights > 1)
            {
                var drawn = _model.ClimaxPositions;
                float target = drawn[_rng.Next(drawn.Count)];
                int[] chokes = members.Where(index => triggers.ContainsKey(rooms[index].Id) && Math.Abs(positions[index] - target) <= 0.5f / phaseFights).ToArray();
                picked.Add((chokes.Length > 0 ? chokes : members).MinBy(index => Math.Abs(positions[index] - target)));
                slots.Remove(slots.MinBy(slot => Math.Abs(slot - target)));
                climaxes.Add(picked[0]);
            }

            foreach (float slot in slots)
            {
                picked.Add(members.Where(index => !picked.Contains(index)).MinBy(index => Math.Abs(positions[index] - slot)));
            }

            float restWeight = picked.Skip(climaxes.Contains(picked[0]) ? 1 : 0).Sum(index => GetFightWeight(rooms[index]));
            float rest = phaseHitPoints * (phaseFights > 1 ? 1 - _model.ClimaxShare : 1);
            foreach (int index in picked)
            {
                targets[index] = climaxes.Contains(index) ? phaseHitPoints * _model.ClimaxShare : rest * GetFightWeight(rooms[index]) / restWeight;
            }

            chosen.AddRange(picked);
        }

        chosen.Sort();
        float firstExcess = 0;
        if (chosen.Count > 1 && _brief.NewMonsters.Count == 0)
        {
            float median = chosen.Skip(1).Min(index => targets[index]) * (1 - _brief.SpawnedShare) / 2;
            firstExcess = MathF.Max(0, targets[chosen[0]] - median);
            targets[chosen[0]] -= firstExcess;
        }

        var newKinds = _brief.NewMonsters;
        var opened = DrawOpenings(chosen, targets, newKinds.Count, rooms, triggers);
        int[] openings = opened.Select(opening => opening.Fight).ToArray();
        var ambushes = opened
            .Where(opening => opening.IsAmbush)
            .Select(opening => opening.Fight)
            .ToHashSet();

        float spawned = ambushes.Sum(index => targets[index]);
        foreach (int index in climaxes.Concat(chosen.Except(climaxes).OrderBy(_ => _rng.Next())).Where(index => triggers.ContainsKey(rooms[index].Id) && !openings.Contains(index)))
        {
            int at = chosen.IndexOf(index);
            var door = triggers[rooms[index].Id].Point;
            if (!(spawned + targets[index] / 2 <= _brief.SpawnedShare * hitPoints))
            {
                continue;
            }

            var close = new[] { at - 1, at + 1 }
                .Where(neighbor => neighbor >= 0 && neighbor < chosen.Count && ambushes.Contains(chosen[neighbor]))
                .Select(neighbor => rooms[chosen[neighbor]])
                .Where(neighbor => triggers[neighbor.Id].Id != triggers[rooms[index].Id].Id && Vector2.Distance(triggers[neighbor.Id].Point, door) <= FightReach && !(IsMarked(neighbor) && IsMarked(rooms[index])))
                .ToArray();

            int entered = _flow.GetEnteredOrder(triggers[rooms[index].Id]);
            if (close.Any(neighbor => neighbor.Phase != rooms[index].Phase || Math.Abs(_flow.GetEnteredOrder(triggers[neighbor.Id]) - entered) > 1))
            {
                continue;
            }

            foreach (var neighbor in close)
            {
                var earlier = _flow.GetEnteredOrder(triggers[neighbor.Id]) <= entered ? triggers[neighbor.Id] : triggers[rooms[index].Id];
                if (CanSpawn(rooms, neighbor, earlier) && CanSpawn(rooms, rooms[index], earlier))
                {
                    triggers[neighbor.Id] = triggers[rooms[index].Id] = earlier;
                }
            }

            ambushes.Add(index);
            spawned += targets[index];
        }

        var opensAt = newKinds.Select((kind, order) => KeyValuePair.Create(kind, order < openings.Length ? openings[order] : int.MaxValue)).ToDictionary();
        var fights = new List<PlannedFight>();
        var standing = rooms.GroupBy(room => room.Phase).ToDictionary(phase => phase.Key, phase => phase.Sum(room =>
        {
            float roomArea = room.Cells.Count * _grid.UnitPixels;
            return (int)(roomArea * _model.GetStandingDensities(_brief.WallSet, _flow.IsLong(room), roomArea)[^1]);
        }));

        var spawnedRest = new Dictionary<int, float>();
        if (firstExcess > 0)
        {
            spawnedRest[rooms[chosen[0]].Phase] = firstExcess;
        }

        var ambushTargets = ambushes.ToDictionary(index => index, index => targets[index]);
        float carry = 0;
        foreach (int index in chosen.OrderBy(ambushes.Contains))
        {
            var room = rooms[index];
            int opening = openings.IndexOf(index);
            var offered = GetOpenedKinds(index);
            bool isAmbush = ambushes.Contains(index);
            float target = targets[index] + carry + (isAmbush ? TakeRestOfBudget(index) : 0);
            if (!isAmbush && opening < 0)
            {
                offered = KeepSturdyKinds(offered, target / Math.Max(1, standing[room.Phase]));
            }

            var group = DrawGroup(offered, target, opening >= 0 ? newKinds[opening] : null, isAmbush ? int.MaxValue : standing[room.Phase]);
            int fightHitPoints = group.Sum(GetHitPoints);
            carry = target - fightHitPoints;
            if (!isAmbush)
            {
                standing[room.Phase] -= group.Count;
                if (standing[room.Phase] <= 0)
                {
                    spawnedRest[room.Phase] = spawnedRest.GetValueOrDefault(room.Phase) + carry;
                    carry = 0;
                }
            }

            if (group.Count == 0)
            {
                continue;
            }

            if (!isAmbush)
            {
                fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, fightHitPoints, SplitEncounters(group), GetNearest(room), null, null));
                continue;
            }

            AddAmbushFight(room, group);
        }

        if (carry > 0 && chosen.Count > 0)
        {
            int lastPhase = rooms[chosen.OrderBy(ambushes.Contains).Last()].Phase;
            spawnedRest[lastPhase] = spawnedRest.GetValueOrDefault(lastPhase) + carry;
        }

        float unspawned = 0;
        foreach (int phase in spawnedRest.Keys.Order().ToArray())
        {
            float rest = spawnedRest[phase] + unspawned;
            int last = Array.FindLastIndex(rooms, room => room.Phase <= phase && HasFightTrigger(room));
            unspawned = last < 0 ? rest : 0;
            if (last < 0)
            {
                continue;
            }

            var group = DrawGroup(GetOpenedKinds(last), rest, null, int.MaxValue);
            if (group.Count > 0)
            {
                AddAmbushFight(rooms[last], group);
            }
        }

        foreach (int index in chosen.Where(index => !ambushes.Contains(index)).OrderByDescending(index => _flow.Order[rooms[index].Id]))
        {
            var room = rooms[index];
            var group = unspawned > 0 ? DrawGroup(KeepSturdyKinds(GetOpenedKinds(index), unspawned / Math.Max(1, standing[room.Phase])), unspawned, null, standing[room.Phase]) : [];
            if (group.Count > 0)
            {
                fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, group.Sum(GetHitPoints), SplitEncounters(group), GetNearest(room), null, null));
                standing[room.Phase] -= group.Count;
                unspawned -= group.Sum(GetHitPoints);
            }
        }

        int skirmishes = skirmishHitPoints > 0 ? (int)MathF.Round(_model.SkirmishesPerScreen * floor) : 0;
        _pending = null;
        for (int i = 0; i < skirmishes; i++)
        {
            int index = (int)((i + 0.5f) / skirmishes * rooms.Length);
            var offered = GetOpenedKinds(index - 1);
            if (offered.Count == 0)
            {
                continue;
            }

            var room = rooms[index];
            var group = DrawGroup(offered, Math.Min(skirmishHitPoints / (float)skirmishes, least - 1), null, standing[room.Phase]);
            if (group.Sum(GetHitPoints) >= least)
            {
                continue;
            }

            standing[room.Phase] -= group.Count;
            if (group.Count > 0)
            {
                fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, group.Sum(GetHitPoints), [group], GetNearest(room), null, null, IsSkirmish: true));
            }
        }

        return fights.OrderBy(fight => fight.Order).ToArray();

        float TakeRestOfBudget(int index)
        {
            float share = ambushTargets[index], taken = 0;
            foreach (int phase in spawnedRest.Keys.Where(phase => phase <= rooms[index].Phase).ToArray())
            {
                float left = ambushTargets.Where(pair => rooms[pair.Key].Phase >= phase).Sum(pair => pair.Value);
                float part = left <= share ? spawnedRest[phase] : spawnedRest[phase] * share / left;
                taken += part;
                spawnedRest[phase] -= part;
                if (left <= share)
                {
                    spawnedRest.Remove(phase);
                }
            }

            ambushTargets.Remove(index);
            return taken;
        }

        Dictionary<KnownObject, float> KeepSturdyKinds(Dictionary<KnownObject, float> offered, float each)
        {
            var strong = offered.Where(pair => GetHitPoints(pair.Key) >= each).ToDictionary();
            return strong.Count > 0 || offered.Count == 0 ? strong : offered.OrderByDescending(pair => GetHitPoints(pair.Key)).Take(1).ToDictionary();
        }

        Dictionary<KnownObject, float> GetOpenedKinds(int last) => monsters.Where(pair => opensAt.GetValueOrDefault(pair.Key, -1) <= last).ToDictionary();

        bool HasFightTrigger(Room room)
        {
            if (triggers.ContainsKey(room.Id))
            {
                return true;
            }

            var choke = FindAnyChoke(rooms, room);
            return choke is not null && triggers.TryAdd(room.Id, choke);
        }

        void AddAmbushFight(Room room, List<KnownObject> group)
        {
            var closet = _level.Rooms.FirstOrDefault(other => other.Role.HasFlag(RoomRole.Closet) && other.Kind != RoomKind.Joint && _level.Doors.Any(door => door.Style == DoorStyle.SpawnWall && door.A == room.Id && door.B == other.Id || door.Style == DoorStyle.SpawnWall && door.B == room.Id && door.A == other.Id));
            int[] spawnerRooms = closet is not null ? [closet.Id] : rooms.Where(other => _flow.Order[other.Id] >= _flow.Order[room.Id] && other.Phase == room.Phase).Select(other => other.Id).ToArray();
            var main = triggers[room.Id];
            var earlier = GetTriggerChokes(room, doors, rooms).Where(link => _flow.GetEnteredOrder(link) < _flow.GetEnteredOrder(main) && CanSpawn(rooms, room, link)).ToArray();
            var waves = closet is null ? SplitWaves(group, earlier.Length + 1) : [group];
            var links = earlier
                .TakeLast(waves.Length - 1)
                .Append(main)
                .ToArray();

            if (closet is null && waves.Length == 1 && room.Cells.Count * _grid.UnitPixels >= LargeAreaPixels && _rng.NextSingle() < WaveRoomShare)
            {
                int waveCount = Math.Min(WaveCounts[_rng.Next(WaveCounts.Length)], group.Count);
                var waveTrigger = new FightTrigger(main.To, main.Id);
                var mixed = InterleaveKinds(group.ToArray());
                for (int wave = 0; wave < waveCount; wave++)
                {
                    var part = mixed[(mixed.Length * wave / waveCount)..(mixed.Length * (wave + 1) / waveCount)].ToList();
                    fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, part.Sum(GetHitPoints), SplitGroup(part), spawnerRooms, waveTrigger, null, Wave: wave));
                }

                return;
            }

            for (int wave = 0; wave < waves.Length; wave++)
            {
                fights.Add(new PlannedFight(_flow.Order[room.Id], room.Id, waves[wave].Sum(GetHitPoints), SplitGroup(waves[wave]), spawnerRooms, new FightTrigger(links[wave].To, links[wave].Id), closet?.Id));
            }
        }

        int[] GetNearest(Room room) => rooms.Where(other => other.Phase == room.Phase).OrderBy(other => Math.Abs(_flow.Order[other.Id] - _flow.Order[room.Id])).Select(other => other.Id).ToArray();
    }

    public bool IsFightRoom(Room room) =>
        room.Kind != RoomKind.Joint && (room.Role & (RoomRole.Closet | RoomRole.Secret | RoomRole.Start)) == 0 && _flow.Order.ContainsKey(room.Id) && _cells.ContainsKey(room.Id) && (!_level.Rooms.Any(other => other.Role.HasFlag(RoomRole.SecondWing)) || room.Role.HasFlag(RoomRole.SecondWing));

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

    private bool IsMarked(Room room) => room.FightShare > 0;

    private bool CanSpawn(Room[] rooms, Room room, Link link)
    {
        link = _flow.Links[link.Id];
        var ahead = _flow.GetAhead(link);
        float step = _grid.CellSide;
        var inner = rooms
            .Where(other => other.Phase == room.Phase && ahead.Contains(other.Id))
            .SelectMany(GetInnerCells)
            .ToArray();

        foreach (int radius in new[] { link.Radius, link.Cover })
        {
            if (inner.Any(cell => IsOffScreen(_grid.GetCenter(cell), link.Point, radius, step)))
            {
                _flow.Links[link.Id] = link with { Radius = radius };
                return true;
            }
        }

        return false;
    }

    private IEnumerable<Point> GetInnerCells(Room room)
    {
        if (!_sets.TryGetValue(room.Id, out var set))
        {
            _sets[room.Id] = set = _cells[room.Id].ToHashSet();
        }

        return _cells[room.Id].Where(cell => set.Contains(cell + new Size(1, 0)) && set.Contains(cell + new Size(-1, 0)) && set.Contains(cell + new Size(0, 1)) && set.Contains(cell + new Size(0, -1)));
    }

    private FightOpening[] DrawOpenings(List<int> chosen, float[] targets, int count, Room[] rooms, IReadOnlyDictionary<int, Link> triggers)
    {
        int[] ranked = chosen.OrderBy(index => targets[index]).ToArray();
        var picked = new List<FightOpening>();
        for (int kind = 0; kind < Math.Min(count, chosen.Count); kind++)
        {
            bool ambush = _rng.NextSingle() < Rule.OpeningAmbushShare;
            float rank = Rule.OpeningRanks[_rng.Next(Rule.OpeningRanks.Length)] * (ranked.Length - 1);
            int[] free = Enumerable.Range(0, ranked.Length)
                .Where(position => picked.All(opening => opening.Fight != ranked[position]))
                .ToArray();

            int[] lighter = free.Where(position => position <= (ranked.Length - 1) / 2).ToArray();
            free = lighter.Length > 0 ? lighter : free;

            int[] fitting = free.Where(position => triggers.ContainsKey(rooms[ranked[position]].Id) == ambush).ToArray();
            int at = (fitting.Length > 0 ? fitting : free).MinBy(position => MathF.Abs(position - rank));
            picked.Add(new FightOpening(ranked[at], (ambush || rooms[ranked[at]].Kind == RoomKind.Hall) && triggers.ContainsKey(rooms[ranked[at]].Id)));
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
        var family = forced?.MonsterFamily ?? pending ?? _rng.NextWeighted(offered.GroupBy(pair => pair.Key.MonsterFamily).ToDictionary(variants => variants.Key, variants => variants.Sum(pair => pair.Value * GetHitPoints(pair.Key))));
        var variants = offered.Where(pair => pair.Key.MonsterFamily == family).ToArray();
        if (variants.Length > 1 && _rng.NextSingle() < Rule.PureShare)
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
        bool IsOpen(int i) => counts[i] < Rule.MixedVariantMax * (size + 1);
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
    }

    private Link? FindTrigger(Room room, ILookup<int, Link> doors, Room[] rooms) => doors.Contains(room.Id) ? doors[room.Id].First() : GetTriggerChokes(room, doors, rooms).LastOrDefault();

    private Link? FindAnyChoke(Room[] rooms, Room room) => _flow.Links
        .Where(link => link.IsChoke)
        .Where(link => IsFightRoom(_level[link.To]) && _level[link.To].Phase <= room.Phase && _flow.Order[link.To] <= _flow.Order[room.Id] && CanSpawn(rooms, room, link))
        .MaxBy(_flow.GetEnteredOrder);

    private Link? FindEarlierChoke(Room room, ILookup<int, Link> doors) => doors.Where(door => IsEarlierFightRoom(door.Key, room)).SelectMany(door => door).MaxBy(_flow.GetEnteredOrder);

    private bool IsEarlierFightRoom(int id, Room room) => _level[id].Phase == room.Phase && _flow.Order[id] <= _flow.Order[room.Id] && IsFightRoom(_level[id]);

    private Link[] GetTriggerChokes(Room room, ILookup<int, Link> doors, Room[] rooms)
    {
        var points = _cells[room.Id].Select(_grid.GetCenter).ToArray();
        var center = new Vector2(points.Average(point => point.X), points.Average(point => point.Y));
        var linked = _flow.Links
            .Where(link => link.From == room.Id || link.To == room.Id)
            .Select(link => link.From == room.Id ? link.To : link.From)
            .Append(room.Id)
            .ToHashSet();

        return doors
            .Where(door => linked.Contains(door.Key) && IsEarlierFightRoom(door.Key, room))
            .SelectMany(door => door)
            .Where(link => Vector2.Distance(link.Point, center) <= _model.SpawnerReach)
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

    private int GetHitPoints(KnownObject id) => _objects.TryFind(id, out var found) ? found.MaxHp : 0;

    private sealed record FightRule(float[] OpeningRanks, float OpeningAmbushShare, float PureShare, float MixedVariantMax);
}
