using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const float BackOffReach = 140;
    private const float StandOffMargin = 100;
    private const float ThreatReach = 600;
    private const float DistantDangerShare = 0.25f;
    private const float TieBreak = 1e-6f;
    private const float GunnerKeep = 0.6f;
    private const float HeldMargin = 40;
    private const float HeldBand = 60;
    private const float HeldScreenMargin = 40;
    private const float DodgeWeight = 0.5f;
    private const float CoverBonus = 200;
    private const float ExplosivePenalty = 400;
    private const float BlastMargin = 80;
    private const float MineMargin = 60;
    private const float MineAlert = 150;
    private const int MineDamage = 100;
    private const int MineHoldPatience = 3000;
    private const float ArrivalMargin = 16;
    private const float RubbleBlastReach = 100;
    private const float BlastEscapeReach = 720;
    private const float BlastSafetyReach = 200;
    private const float CrowdEscapeReach = 600;
    private const int CrowdSize = 5;
    private const int MaxChargedGunners = 3;

    private readonly List<Sprite> _nearby = [];
    private readonly List<Sprite> _threats = [];
    private readonly List<Sprite> _explosives = [];
    private readonly List<Sprite> _targetExplosives = [];
    private readonly List<Sprite> _chained = [];
    private readonly List<Sprite> _cluster = [];
    private readonly Vector2[] _holes;
    private Vector2 _rubbleReach;
    private Sprite? _aimTarget;
    private Sprite? _worstThreat;
    private Sprite? _mine;
    private bool _isMineNear;
    private int _mineHeldSince;
    private bool _isChargingGunners;

    private static bool IsInReach(Sprite body, Vector2 point, Vector2 half) =>
        (body.Position.AsVector2() - point).IsWithin(body.Vid.Half + new Vector2(body.Vid.DeathRange) + half);

    private static bool IsAnyInReach(List<Sprite> bodies, Vector2 point, Vector2 half)
    {
        foreach (var body in bodies)
        {
            if (IsInReach(body, point, half))
                return true;
        }

        return false;
    }

    private static float GetHeldRange(Sprite monster)
    {
        float range = 0;
        foreach (var link in monster.EnumerateLinks())
        {
            if (link.Vid.CanAttackWhileTurning && link.Vid.FightChild != 0)
            {
                range = MathF.Max(range, link.Vid.Weapon.BattleRange);
            }
        }

        return range;
    }

    private void FindTargets()
    {
        CollectExplosivesAndChain(HeroAt, Hero.Vid.Half + new Vector2(BlastMargin), _explosives, _chained);
        _threats.Clear();
        _nearby.Clear();
        var reach = Vector2.Max(_gunnery.ScreenHalf, new Vector2(ThreatReach));
        int gunners = 0;
        foreach (var monster in _map.Sprites.GetNear(HeroAt - reach, HeroAt + reach))
        {
            _nearby.Add(monster);
            gunners += monster is { Army: Army.Monsters, IsAlive: true } && monster.Goal == Hero && monster.Vid.Weapon.BattleRange > BackOffReach ? 1 : 0;
        }

        _isChargingGunners = gunners <= MaxChargedGunners && _gunnery.HasShortReach();
        Sprite? target = null;
        Sprite? threat = null;
        float targetPriority = float.MinValue;
        float worstIntrusion = float.MinValue;
        foreach (var monster in _nearby)
        {
            bool isGenerator = _map.FencesUp && monster.Vid.Id == KnownObject.Generator;

            if (!monster.IsAlive || monster == Hero || monster.Army != Army.Monsters && !isGenerator || monster.IsBody && !isGenerator)
                continue;

            var at = monster.Position.AsVector2();
            float distance = HeroAt.NearLength(at);
            bool onScreen = _gunnery.IsOnScreen(at);

            if (!onScreen && distance > monster.Vid.Weapon.BattleRange + StandOffMargin)
                continue;

            float intrusion = GetKeptDistance(monster) - distance;
            float priority = onScreen ? MeasurePriority(monster, distance) : float.MinValue;
            bool isCloser = onScreen && priority > targetPriority;
            bool isChasing = monster.Goal == Hero;
            bool isThreat = !isCloser && isChasing && intrusion > worstIntrusion - StandOffMargin && CanReach(monster);

            if (!isCloser && !isThreat || !_gunnery.HasClearAim(monster))
                continue;

            if (isCloser)
            {
                target = monster;
                targetPriority = priority;
            }

            if (isChasing && intrusion > -StandOffMargin)
            {
                _threats.Add(monster);
            }

            if (isChasing && intrusion > worstIntrusion)
            {
                threat = monster;
                worstIntrusion = intrusion;
            }
        }

        _aimTarget = target;
        _worstThreat = threat;
        FindMine();
    }

    private void FindMine()
    {
        var previous = _mine;
        _mine = null;
        _isMineNear = false;
        float nearest = float.MaxValue;
        foreach (var body in _explosives)
        {
            var center = body.Position.AsVector2();
            float distance = HeroAt.NearLength(center);

            if (body.Speed > 0 || body.Vid.Damage < MineDamage || body.Vid.DeathRange <= 0 || distance >= nearest || _unreachable.Contains(body) || IsInReach(body, HeroAt, Hero.Vid.Half + new Vector2(MineMargin)) ||
                !_gunnery.IsOnScreen(center) || !_gunnery.HasClearAim(body))
                continue;

            _mine = body;
            nearest = distance;
            _isMineNear = IsInReach(body, HeroAt, Hero.Vid.Half + new Vector2(MineMargin + MineAlert));
        }

        _mineHeldSince = _mine == previous ? _mineHeldSince : 0;
    }

    private float MeasurePriority(Sprite monster, float distance)
    {
        float danger = MeasureDanger(monster.Vid, distance);
        foreach (var link in monster.EnumerateLinks())
        {
            danger += MeasureDanger(link.Vid, distance);
        }

        return danger / Math.Max(1, monster.Hp) - distance * TieBreak;
    }

    private float MeasureDanger(Vid vid, float distance)
    {
        float danger = _gunnery.Attacks.GetAttackProfile(vid).Damage * (float)FramePacer.MillisecondsPerSecond / Math.Max(_map.FrameTime, vid.AttackTime);

        return distance > vid.Weapon.BattleRange + StandOffMargin ? danger * DistantDangerShare : danger;
    }

    private Sprite? FindLootCrate()
    {
        Sprite? best = null;
        float nearest = float.MaxValue;
        foreach (var sprite in _map.Sprites.GetNear(HeroAt - _gunnery.ScreenHalf, HeroAt + _gunnery.ScreenHalf))
        {
            float distance = Vector2.DistanceSquared(HeroAt, sprite.Position.AsVector2());

            if (sprite.Vid.Id == KnownObject.Crate && distance < nearest && (IsWantedContent(sprite) || IsNearHero(sprite)) &&
                _gunnery.IsOnScreen(sprite.Position.AsVector2()) && _gunnery.HasClearAim(sprite))
            {
                nearest = distance;
                best = sprite;
            }
        }

        return best;
    }

    private bool IsNearHero(Sprite sprite) =>
        (sprite.Position.AsVector2() - HeroAt).IsWithin(sprite.Vid.Half + Hero.Vid.Half + new Vector2(SteeringReach));

    private bool CanReach(Sprite monster) =>
        monster.Vid.Weapon.BattleRange > BackOffReach ? !_grid.CrossesGate(monster.Position.AsVector2(), HeroAt, _grid.ClosedGates) : CanWalk(monster.Position, HeroAt);

    private float GetKeptDistance(Sprite monster)
    {
        float kept = GetKeptDistance(monster.Vid);
        float held = GetHeldRange(monster);

        return IsProtected || held <= 0 ? kept : MathF.Max(kept, held + HeldMargin);
    }

    private float GetKeptDistance(Vid vid)
    {
        if (IsProtected)
            return 0;

        if (vid.Weapon.BattleRange <= BackOffReach)
            return MathF.Max(BackOffReach, vid.Half.Length() * 2);

        if (_isChargingGunners && vid.Id is not (KnownObject.TankWeaponMonster or KnownObject.YellowTankWeaponMonster or KnownObject.RedTankWeaponMonster))
            return BackOffReach;

        return MathF.Max(BackOffReach, (vid.Weapon.BattleRange + StandOffMargin) * GunnerKeep);
    }

    private bool CanShootFrom(Sprite target, Vector2 from) => _gunnery.IsOnScreen(target.Position.AsVector2(), from, HeldScreenMargin) && _gunnery.HasClearAim(target, from);

    private void PlanEscape()
    {
        _path.Clear();
        int start = FloodPlayer((int)((_threats.Count >= CrowdSize ? CrowdEscapeReach : EscapeReach) / WalkGrid.CellSize));
        int best = FindEscapePickup();
        best = best >= 0 ? best : FindBestEscapeCell();

        if (best != start && PlanCell(best))
        {
            _pathEnds = int.MaxValue;
        }
    }

    private int FindEscapePickup()
    {
        int best = -1;
        float bestScore = 0;
        foreach (var pickup in _pickups.Pickups)
        {
            int cell = _grid.GetCell(pickup.Position.AsVector2());

            if (!IsWanted(pickup.Vid.Id) || _unreachable.Contains(pickup) || cell < 0 || _search.GetSteps(cell) <= 0)
                continue;

            float score = MeasureEscape(_grid.GetCenter(cell));

            if (score > bestScore)
            {
                best = cell;
                bestScore = score;
            }
        }

        return best;
    }

    private float MeasureEscape(Vector2 center)
    {
        float score = float.MaxValue;
        float offLine = float.MaxValue;
        bool covered = true;
        bool shootable = false;
        foreach (var threat in _threats)
        {
            float distance = center.NearLength(threat.Position.AsVector2());
            score = MathF.Min(score, distance - GetKeptDistance(threat));

            if (threat.Vid.Weapon.BattleRange <= BackOffReach)
                continue;

            offLine = MathF.Min(offLine, MeasureOffLine(threat.Position.AsVector2(), center));
            covered = covered && (distance > threat.Vid.Weapon.BattleRange || !_gunnery.HasClearAim(threat, center));
            float held = GetHeldRange(threat);
            shootable = shootable || held > 0 && distance > held && CanShootFrom(threat, center);
        }

        if (offLine < float.MaxValue)
        {
            score += DodgeWeight * offLine + (covered ? CoverBonus : 0) + (shootable ? CoverBonus : 0);
        }

        return IsAnyInReach(_explosives, center, Hero.Vid.Half) ? score - ExplosivePenalty : score;
    }

    private float MeasureOffLine(Vector2 gunner, Vector2 spot)
    {
        var line = HeroAt - gunner;
        var side = spot - HeroAt;

        return line.LengthSquared() < 1 ? 0 : MathF.Abs(Vector2.Cross(line, side)) / line.Length();
    }

    private void PlanBlastEscape(Vector2 explosive)
    {
        FloodWithin(BlastEscapeReach);
        LeaveTour();
        var best = new BestCell(0);

        foreach (int cell in _search.Reached)
        {
            var center = _grid.GetCenter(cell);

            if (IsScored(center))
                best.Offer(cell, IsBuriedBy(center, explosive) ? float.MinValue : Vector2.DistanceSquared(center, explosive));
        }

        if (PlanCell(best.Cell))
        {
            BeginErrand(Errand.Blast, isOffTour: true);
        }
    }

    private bool IsBuriedBy(Vector2 point, Vector2 explosive)
    {
        var blastBox = new Vector2(RubbleBlastReach);

        foreach (var hole in _holes)
        {
            var blastOffset = Vector2.Abs(hole - explosive);
            var coverOffset = Vector2.Abs(point - hole);

            if (blastOffset.X <= blastBox.X && blastOffset.Y <= blastBox.Y && coverOffset.X <= _rubbleReach.X && coverOffset.Y <= _rubbleReach.Y)
                return true;
        }

        return false;
    }

    private int FindFiringSpot(Sprite body, Vector2 keptHalf = default, bool isAimedAround = false)
    {
        var position = body.Position.AsVector2();
        var half = Hero.Vid.Half;
        CollectExplosivesAndChain(position, body.Vid.Half, _targetExplosives, _cluster);

        var best = new BestCell(0);

        foreach (int cell in _search.Reached)
        {
            var center = _grid.GetCenter(cell);
            bool isBlocked = !_gunnery.IsOnScreen(position, center, HeldScreenMargin) || (center - position).IsWithin(keptHalf) ||
                IsAnyInReach(_targetExplosives, center, half + _map.EmptyVid.Half + new Vector2(BlastMargin + ArrivalMargin)) ||
                (isAimedAround ? !HasClearAimAround(body, center, half) : !_gunnery.HasClearAim(body, center));

            if (!isBlocked && best.Offer(cell, 1))
                break;
        }

        return best.Cell;
    }

    private int FindBestEscapeCell()
    {
        var best = new BestCell(float.MinValue);

        foreach (int cell in _search.Reached)
        {
            var center = _grid.GetCenter(cell);

            if (IsScored(center))
                best.Offer(cell, MeasureEscape(center));
        }

        return best.Cell;
    }

    private bool HasClearAimAround(Sprite body, Vector2 center, Vector2 half) =>
        _gunnery.HasClearAim(body, center) && _gunnery.HasClearAim(body, center - half) && _gunnery.HasClearAim(body, center + half) &&
        _gunnery.HasClearAim(body, center + half with { X = -half.X }) && _gunnery.HasClearAim(body, center + half with { Y = -half.Y });

    private void CollectExplosivesAndChain(Vector2 point, Vector2 half, List<Sprite> explosives, List<Sprite> chain)
    {
        explosives.Clear();
        chain.Clear();
        foreach (var body in _map.Sprites.GetNear(point - _gunnery.ScreenHalf, point + _gunnery.ScreenHalf))
        {
            if (body.IsBody && body is { IsAlive: true, Vid.Damage: > 0 })
            {
                explosives.Add(body);
            }
        }

        foreach (var body in explosives)
        {
            if (IsInReach(body, point, half))
            {
                chain.Add(body);
            }
        }

        for (int i = 0; i < chain.Count; i++)
        {
            foreach (var body in explosives)
            {
                if (!chain.Contains(body) && IsInReach(body, chain[i].Position.AsVector2(), chain[i].Vid.Half))
                {
                    chain.Add(body);
                }
            }
        }
    }
}
