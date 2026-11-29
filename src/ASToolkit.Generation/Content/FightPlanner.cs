using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Layout;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Reference;
using ASToolkit.Analysis.Survey;
using ASToolkit.Core;

namespace ASToolkit.Generation.Content;

internal sealed class FightPlanner
{
    private const float WaveRoomShare = 2f / 17;

    private readonly EncounterModel _model;
    private readonly ObjectTable _objects;
    private readonly LayoutPlan _plan;
    private readonly LevelBrief _brief;
    private readonly Random _rng;
    private readonly FightRule _rule;
    private KnownObject? _pending;

    public FightPlanner(EncounterModel model, FightRule rule, ObjectTable objects, LayoutPlan plan, LevelBrief brief, Random rng)
    {
        _model = model;
        _rule = rule;
        _objects = objects;
        _plan = plan;
        _brief = brief;
        _rng = rng;
    }

    private static ReadOnlySpan<int> WaveCounts => [2, 3];

    public IReadOnlyList<PlannedFight> Plan(int hitPoints)
    {
        var rooms = _plan.Regions
            .Where(region => region.Kind is RegionKind.Station or RegionKind.SideRoom && _plan.HoldsFights(region) && region != _plan.Stations[0])
            .OrderBy(region => region.Order)
            .ToArray();

        var monsters = _brief.Monsters;
        if (rooms.Length == 0 || monsters.Count == 0)
        {
            return [];
        }

        int least = (int)(BeatMeasurer.MinFightShare * hitPoints);
        int skirmishHitPoints = monsters.Keys.Min(GetHitPoints) < least ? (int)(hitPoints * _model.SkirmishShare.Value) : 0;
        hitPoints -= skirmishHitPoints;
        float area = rooms.Sum(room => room.Units.Count);
        var doors = _plan.Links
            .Where(link => link.IsChoke && link != _plan.BlackoutLink)
            .ToLookup(GetEntered);
        var lastMarked = rooms.Where(IsMarked).MaxBy(room => room.Order);
        var triggers = rooms
            .Select(room => (Room: room, Link: FindTrigger(room, doors) ?? (IsMarked(room) ? FindEarlierChoke(room, doors) : null)))
            .Where(pair => pair.Link is not null && pair.Room != lastMarked && CanSpawn(pair.Room, pair.Link))
            .ToDictionary(pair => pair.Room.Id, pair => pair.Link!);

        float floor = _plan.Regions.Sum(region => region.Units.Count) * _plan.Settings.UnitPixels / (EncounterModel.Screen.Width * EncounterModel.Screen.Height);
        int count = Math.Clamp((int)MathF.Round(_model.FightsPerScreen.Value * floor), 1, rooms.Length);
        var chosen = new List<int>();
        var climaxes = new List<int>();
        float[] targets = new float[rooms.Length];
        int[][] phases = Enumerable.Range(0, rooms.Length)
            .GroupBy(index => rooms[index].Phase)
            .Select(phase => phase.ToArray())
            .ToArray();

        float shares = rooms.Sum(room => _plan.FightShares.GetValueOrDefault(room));
        float[] weights = phases.Select(members => members.Sum(index => rooms[index].Units.Count) * (members.Any(index => triggers.ContainsKey(rooms[index].Id)) ? 1 : 1 - _brief.SpawnedShare)).ToArray();
        for (int phaseIndex = 0; phaseIndex < phases.Length; phaseIndex++)
        {
            int[] members = phases[phaseIndex];
            if (shares > 0)
            {
                int[] marked = members.Where(index => IsMarked(rooms[index])).ToArray();
                foreach (int index in marked)
                {
                    targets[index] = hitPoints * _plan.FightShares[rooms[index]] / shares;
                }

                if (marked.Length > 1)
                {
                    climaxes.Add(marked.MaxBy(index => targets[index]));
                }

                chosen.AddRange(marked);
                continue;
            }

            float phaseArea = members.Sum(index => rooms[index].Units.Count);
            float phaseHitPoints = hitPoints * weights[phaseIndex] / Math.Max(1, weights.Sum());
            int phaseFights = Math.Clamp((int)MathF.Round(count * phaseArea / area), 1, members.Length);
            float before = 0;
            var positions = new Dictionary<int, float>();
            foreach (int index in members)
            {
                positions[index] = before / phaseArea;
                before += rooms[index].Units.Count;
            }

            var picked = new List<int>();
            var slots = Enumerable.Range(0, phaseFights).Select(slot => (slot + 0.5f) / phaseFights).ToList();
            if (phaseFights > 1)
            {
                var drawn = _model.ClimaxPositions.Value;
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
            float rest = phaseHitPoints * (phaseFights > 1 ? 1 - _model.ClimaxShare.Value : 1);
            foreach (int index in picked)
            {
                targets[index] = climaxes.Contains(index) ? phaseHitPoints * _model.ClimaxShare.Value : rest * GetFightWeight(rooms[index]) / restWeight;
            }

            chosen.AddRange(picked);
        }

        chosen.Sort();
        var newKinds = _brief.NewMonsters;
        var opened = DrawOpenings(chosen, targets, newKinds.Count, index => triggers.ContainsKey(rooms[index].Id), index => rooms[index].IsHall);
        int[] openings = opened.Select(opening => opening.Fight).ToArray();
        var ambushes = opened.Where(opening => opening.IsAmbush).Select(opening => opening.Fight).ToHashSet();
        float spawned = ambushes.Sum(index => targets[index]);

        foreach (int index in climaxes.Concat(chosen.Except(climaxes).OrderBy(_ => _rng.Next())).Where(index => triggers.ContainsKey(rooms[index].Id) && !openings.Contains(index)))
        {
            int at = chosen.IndexOf(index);
            var door = GetPoint(triggers[rooms[index].Id]);
            if (!(spawned + targets[index] / 2 <= _brief.SpawnedShare * hitPoints))
                continue;

            var close = new[] { at - 1, at + 1 }
                .Where(neighbor => neighbor >= 0 && neighbor < chosen.Count && ambushes.Contains(chosen[neighbor]))
                .Select(neighbor => rooms[chosen[neighbor]])
                .Where(neighbor => triggers[neighbor.Id] != triggers[rooms[index].Id] && GetPoint(triggers[neighbor.Id]).DistanceTo(door) <= BeatMeasurer.FightReach
                    && !(IsMarked(neighbor) && IsMarked(rooms[index])))
                .ToArray();

            int entered = GetEnteredOrder(triggers[rooms[index].Id]);
            if (close.Any(neighbor => neighbor.Phase != rooms[index].Phase || Math.Abs(GetEnteredOrder(triggers[neighbor.Id]) - entered) > 1))
                continue;

            foreach (var neighbor in close)
            {
                var earlier = GetEnteredOrder(triggers[neighbor.Id]) <= entered ? triggers[neighbor.Id] : triggers[rooms[index].Id];
                triggers[neighbor.Id] = triggers[rooms[index].Id] = earlier;
            }

            ambushes.Add(index);
            spawned += targets[index];
        }

        var opensAt = newKinds
            .Select((kind, order) => KeyValuePair.Create(kind, order < openings.Length ? openings[order] : int.MaxValue))
            .ToDictionary();

        var fights = new List<PlannedFight>();
        var standing = rooms
            .GroupBy(room => room.Phase)
            .ToDictionary(phase => phase.Key, phase => phase.Sum(room =>
            {
                float area = room.Units.Count * _plan.Settings.UnitPixels;
                return (int)(area * _model.GetStandingDensities(_plan.Settings.WallSet, room.IsLong, area)[^1]);
            }));

        var spawnedRest = new Dictionary<int, float>();
        var ambushTargets = ambushes.ToDictionary(index => index, index => targets[index]);
        float carry = 0;
        foreach (int index in chosen.OrderBy(ambushes.Contains))
        {
            var room = rooms[index];
            int opening = Array.IndexOf(openings, index);
            var offered = Offer(index);
            bool isAmbush = ambushes.Contains(index);
            float target = targets[index] + carry + (isAmbush ? TakeRest(index) : 0);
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
                fights.Add(new PlannedFight(room.Order, room.Id, fightHitPoints, SplitEncounters(group), GetNearest(room), null, null));
                continue;
            }

            AddAmbush(room, group);
        }

        float unspawned = 0;
        foreach (int phase in spawnedRest.Keys.Order().ToArray())
        {
            float rest = spawnedRest[phase] + unspawned;
            int last = Array.FindLastIndex(rooms, room => room.Phase >= phase && triggers.ContainsKey(room.Id));
            unspawned = last < 0 ? rest : 0;
            if (last < 0)
            {
                continue;
            }

            var group = DrawGroup(Offer(last), rest, null, int.MaxValue);
            if (group.Count > 0)
            {
                AddAmbush(rooms[last], group);
            }
        }

        int skirmishes = skirmishHitPoints > 0 ? (int)MathF.Round(_model.SkirmishesPerScreen.Value * floor) : 0;
        _pending = null;
        for (int i = 0; i < skirmishes; i++)
        {
            int index = (int)((i + 0.5f) / skirmishes * rooms.Length);
            var offered = Offer(index - 1);
            if (offered.Count == 0)
                continue;

            var room = rooms[index];
            var group = DrawGroup(offered, Math.Min(skirmishHitPoints / (float)skirmishes, least - 1), null, standing[room.Phase]);
            if (group.Sum(GetHitPoints) >= least)
                continue;

            standing[room.Phase] -= group.Count;
            if (group.Count > 0)
            {
                fights.Add(new PlannedFight(room.Order, room.Id, group.Sum(GetHitPoints), [group], GetNearest(room), null, null, IsSkirmish: true));
            }
        }

        return fights.OrderBy(fight => fight.Order).ToArray();

        float TakeRest(int index)
        {
            float share = ambushTargets[index], taken = 0;
            foreach (int phase in spawnedRest.Keys.Where(phase => phase <= rooms[index].Phase).ToArray())
            {
                float left = ambushTargets.Where(pair => rooms[pair.Key].Phase >= phase).Sum(pair => pair.Value);
                float part = left <= share ? spawnedRest[phase] : spawnedRest[phase] * share / left;
                taken += part;
                spawnedRest[phase] -= part;
                if (left <= share)
                    spawnedRest.Remove(phase);
            }

            ambushTargets.Remove(index);
            return taken;
        }

        Dictionary<KnownObject, float> Offer(int last) => monsters.Where(pair => opensAt.GetValueOrDefault(pair.Key, -1) <= last).ToDictionary();

        void AddAmbush(PlanRegion room, List<KnownObject> group)
        {
            var closet = _plan.Regions.FirstOrDefault(region => region.Kind == RegionKind.SpawnCloset && region.Host == room.Id && _plan.HoldsFights(region));
            int[] spawnerRooms = closet is not null ? [closet.Id] : rooms.Where(other => other.Order >= room.Order && other.Phase == room.Phase).Select(other => other.Id).ToArray();
            var main = triggers[room.Id];
            var earlier = GetTriggerChokes(room, doors).Where(link => GetEnteredOrder(link) < GetEnteredOrder(main)).ToArray();
            var waves = closet is null ? SplitWaves(group, earlier.Length + 1) : [group];
            var links = earlier.TakeLast(waves.Length - 1).Append(main).ToArray();
            if (closet is null && waves.Length == 1 && room.Units.Count * _plan.Settings.UnitPixels >= LevelPlace.LargeAreaPixels && _rng.NextSingle() < WaveRoomShare)
            {
                int count = Math.Min(WaveCounts[_rng.Next(WaveCounts.Length)], group.Count);
                var trigger = new FightTrigger(GetEntered(main), main.Id);
                var mixed = Interleave(group.ToArray());
                for (int wave = 0; wave < count; wave++)
                {
                    var part = mixed[(mixed.Length * wave / count)..(mixed.Length * (wave + 1) / count)].ToList();
                    fights.Add(new PlannedFight(room.Order, room.Id, part.Sum(GetHitPoints), Split(part), spawnerRooms, trigger, null, Wave: wave));
                }

                return;
            }

            for (int wave = 0; wave < waves.Length; wave++)
            {
                fights.Add(new PlannedFight(room.Order, room.Id, waves[wave].Sum(GetHitPoints), Split(waves[wave]), spawnerRooms, new FightTrigger(GetEntered(links[wave]), links[wave].Id), closet?.Id));
            }
        }

        bool CanSpawn(PlanRegion room, PlanLink link)
        {
            var ahead = GetAhead(link);
            var door = GetPoint(link);
            var lattice = _plan.Settings.UnitLattice;
            float margin = link.Edges.Max(edge => lattice.ToWorld(edge.Cells.First.U + 0.5f, edge.Cells.First.V + 0.5f).DistanceTo(door)) + 2 * lattice.ToWorld(1, 0).DistanceTo(lattice.ToWorld(0, 0));
            return rooms
                .Where(other => other.Phase == room.Phase && ahead.Contains(other.Id) || other.Phase > room.Phase && other.Order >= room.Order)
                .SelectMany(other => other.Units)
                .Select(unit => lattice.ToWorld(unit.U + 0.5f, unit.V + 0.5f))
                .Any(point => MathF.Abs(point.X - door.X) >= EncounterModel.Screen.Width / 2 + margin || MathF.Abs(point.Y - door.Y) >= EncounterModel.Screen.Height / 2 + margin);
        }

        int[] GetNearest(PlanRegion room) => rooms.Where(other => other.Phase == room.Phase).OrderBy(other => Math.Abs(other.Order - room.Order)).Select(other => other.Id).ToArray();
    }

    private static KnownObject[] Interleave(KnownObject[] monsters)
    {
        var variants = monsters.GroupBy(id => id).Select(variant => (Id: variant.Key, Count: variant.Count())).ToArray();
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

    // Gives each new kind the fight nearest a rank drawn from the opening ranks of the style, and makes it an ambush at the share of the style where a room allows one
    private (int Fight, bool IsAmbush)[] DrawOpenings(List<int> chosen, float[] targets, int count, Func<int, bool> canAmbush, Func<int, bool> isHall)
    {
        int[] ranked = chosen
            .OrderBy(index => targets[index])
            .ToArray();

        var picked = new List<(int Fight, bool IsAmbush)>();
        for (int kind = 0; kind < Math.Min(count, chosen.Count); kind++)
        {
            bool ambush = _rng.NextSingle() < _rule.OpeningAmbushShare;
            float rank = _rule.OpeningRanks[_rng.Next(_rule.OpeningRanks.Length)] * (ranked.Length - 1);
            int[] free = Enumerable.Range(0, ranked.Length).Where(position => picked.All(opening => opening.Fight != ranked[position])).ToArray();
            int[] fitting = free.Where(position => canAmbush(ranked[position]) == ambush).ToArray();
            int at = (fitting.Length > 0 ? fitting : free).MinBy(position => MathF.Abs(position - rank));
            picked.Add((ranked[at], (ambush || isHall(ranked[at])) && canAmbush(ranked[at])));
        }

        return picked
            .OrderBy(opening => opening.Fight)
            .ToArray();
    }

    private List<KnownObject> DrawGroup(Dictionary<KnownObject, float> offered, float target, KnownObject? forced, int maxCount)
    {
        var group = forced is null ? new List<KnownObject>() : [forced.Value];
        if (offered.Count == 0)
        {
            return group;
        }

        var pending = _pending is not null && offered.Keys.Any(id => id.MonsterFamily == _pending) ? _pending : null;
        var family = forced?.MonsterFamily ?? pending ?? _rng.NextWeighted(offered
            .GroupBy(pair => pair.Key.MonsterFamily)
            .ToDictionary(variants => variants.Key, variants => variants.Sum(pair => pair.Value * GetHitPoints(pair.Key))));

        var variants = offered.Where(pair => pair.Key.MonsterFamily == family).ToArray();
        if (variants.Length > 1 && _rng.NextSingle() < _rule.PureShare)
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
        bool anyOpen = false;
        for (int i = 0; i < variants.Length; i++)
        {
            anyOpen |= counts[i] < _rule.MixedVariantMax * (size + 1);
        }

        float sum = 0;
        int last = 0;
        for (int i = 0; i < variants.Length; i++)
        {
            if (anyOpen && !(counts[i] < _rule.MixedVariantMax * (size + 1)))
                continue;
            
            sum += variants[i].Value;
            last = i;
        }

        float roll = _rng.NextSingle() * sum;
        for (int i = 0; i < variants.Length; i++)
        {
            if (anyOpen && !(counts[i] < _rule.MixedVariantMax * (size + 1)))
                continue;
            
            roll -= variants[i].Value;
            if (roll <= 0)
            {
                return i;
            }
        }

        return last;
    }

    private PlanLink? FindTrigger(PlanRegion room, ILookup<int, PlanLink> doors) =>
        doors.Contains(room.Id) ? doors[room.Id].First() : GetTriggerChokes(room, doors).LastOrDefault();

    private HashSet<int> GetAhead(PlanLink link)
    {
        int entered = GetEntered(link);
        int before = link.From == entered ? link.To : link.From;
        var through = Walk(_plan.Stations[0].Id, null);
        var around = Walk(_plan.Stations[0].Id, link);
        var beyond = Walk(entered, null);
        return beyond.Keys
            .Where(region => through.ContainsKey(before) && (!around.TryGetValue(region, out int detour) || detour >= through[before] + 1 + beyond[region]))
            .ToHashSet();
    }

    private Dictionary<int, int> Walk(int start, PlanLink? skipped)
    {
        var steps = new Dictionary<int, int> { [start] = 0 };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out int region))
        {
            foreach (var link in _plan.Links.Where(link => link != skipped && link.Kind != LinkKind.SecretWall && (link.From == region || link.To == region)))
            {
                int next = link.From == region ? link.To : link.From;
                if (steps.TryAdd(next, steps[region] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return steps;
    }

    private PlanLink? FindEarlierChoke(PlanRegion room, ILookup<int, PlanLink> doors) => doors
        .Where(door => IsEarlierFightRoom(door.Key, room))
        .SelectMany(door => door)
        .MaxBy(GetEnteredOrder);

    private bool IsEarlierFightRoom(int region, PlanRegion room) =>
        _plan.Regions[region].Phase == room.Phase && _plan.Regions[region].Order <= room.Order && _plan.HoldsFights(_plan.Regions[region]);

    private bool IsMarked(PlanRegion room) => _plan.FightShares.ContainsKey(room);

    private PlanLink[] GetTriggerChokes(PlanRegion room, ILookup<int, PlanLink> doors)
    {
        var center = GetCenter(room);
        var linked = _plan.Links.Where(link => link.From == room.Id || link.To == room.Id).Select(link => link.From == room.Id ? link.To : link.From).Append(room.Id).ToHashSet();
        return doors
            .Where(door => linked.Contains(door.Key) && IsEarlierFightRoom(door.Key, room))
            .SelectMany(door => door)
            .Where(link => GetPoint(link).DistanceTo(center) <= _model.SpawnerReach.Value)
            .OrderBy(GetEnteredOrder)
            .ToArray();
    }

    private List<KnownObject>[] SplitWaves(List<KnownObject> group, int max)
    {
        var waves = SplitEncounters(Interleave(group.Skip(1).ToArray()).Prepend(group[0]).ToList(), max);
        return waves.Skip(1).Append(waves[0]).ToArray();
    }

    private int GetEntered(PlanLink link) => _plan.Regions[link.From].Order > _plan.Regions[link.To].Order ? link.From : link.To;

    private int GetEnteredOrder(PlanLink link) => _plan.Regions[GetEntered(link)].Order;

    private PointF GetCenter(PlanRegion region)
    {
        var lattice = _plan.Settings.UnitLattice;
        var points = region.Units.Select(unit => lattice.ToWorld(unit.U + 0.5f, unit.V + 0.5f)).ToArray();
        return new PointF(points.Average(point => point.X), points.Average(point => point.Y));
    }

    private PointF GetPoint(PlanLink link)
    {
        var lattice = _plan.Settings.UnitLattice;
        var points = link.Edges.Select(edge => lattice.ToWorld((edge.Cells.First.U + edge.Cells.Second.U) / 2f + 0.5f, (edge.Cells.First.V + edge.Cells.Second.V) / 2f + 0.5f)).ToArray();
        return new PointF(points.Average(point => point.X), points.Average(point => point.Y));
    }

    private float GetFightWeight(PlanRegion room) => MathF.Pow(room.Units.Count, _model.AreaExponent.Value);

    private List<KnownObject>[] SplitEncounters(List<KnownObject> group, int max = int.MaxValue)
    {
        var counts = _model.EncountersPerFight.Value;
        int count = Math.Min(Math.Min(counts[_rng.Next(counts.Count)], max), group.Count);
        if (count <= 1)
            return [group];

        int lead = Math.Clamp((int)MathF.Round(group.Count * _model.LeadShare.Value), 1, group.Count - count + 1);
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

    private List<KnownObject>[] Split(List<KnownObject> group)
    {
        var sizes = _model.SpawnerSizes.Value;
        var spawners = new List<List<KnownObject>>();
        for (int taken = 0; taken < group.Count; taken += spawners[^1].Count)
        {
            spawners.Add(group.Skip(taken).Take(sizes[_rng.Next(sizes.Count)]).ToList());
        }

        return spawners.ToArray();
    }

    private int GetHitPoints(KnownObject id) => _objects.TryFind(id, out var found) ? found.MaxHp : 0;
}

// Opening ranks run from 0 for the smallest fight of the level to 1 for its biggest
internal sealed record FightRule(float[] OpeningRanks, float OpeningAmbushShare, float PureShare, float MixedVariantMax)
{
    public static readonly FightRule Campaign = new([0.17f, 0.4f, 0.5f, 0.67f, 0.8f, 0.8f, 0.83f, 1, 1, 1], 0.7f, 0.29f, 0.82f);

    public static readonly FightRule AddOn = new([0.67f, 0.88f, 1, 1, 1, 1, 1], 1, 0.28f, 0.82f);

    public static FightRule For(GenerationStyle style) => style == GenerationStyle.Campaign ? Campaign : AddOn;
}
