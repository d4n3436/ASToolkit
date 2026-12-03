using System.Numerics;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const float PoolScan = 250;
    private const float DodgeReach = 700;
    private const float DodgeHorizon = 600;
    private const float DodgeStep = 50;
    private const float PoolHorizon = 500;
    private const float PoolStep = 100;
    private const float CannonKeep = 90;
    private const float CannonSeekReach = 900;
    private const float CannonApproach = 66;
    private const float CannonStep = 24;
    private const int CannonPatience = 6000;
    private const int CannonRest = 8000;

    private readonly List<Sprite> _pools = [];
    private readonly List<Sprite> _rounds = [];
    private readonly List<Sprite> _cannons = [];
    private int _cannonIdleSince;

    private static bool IsParked(Sprite cannon) => cannon.Vid.Id == KnownObject.MountedCannon && cannon.Animation < SpriteAnimation.Death;

    private static bool IsPool(Sprite sprite) =>
        sprite is { Army: Army.Monsters, Vid: { Class: SpriteClass.Unit, Speed: <= 0, MaxHp: 0 } } && sprite.Vid.FightChild != 0 && sprite.Vid.Lifetime < Vid.Unlimited;

    private static Vector2 GetUnitDirection(Vector2? goal, Vector2 center)
    {
        if (goal is null)
            return Vector2.Zero;

        var offset = goal.Value - center;

        return offset.LengthSquared() >= 1 ? Vector2.Normalize(offset) : Vector2.Zero;
    }

    private void ScanHazards()
    {
        _pools.Clear();
        _rounds.Clear();
        _cannons.Clear();
        foreach (var sprite in _map.ScriptedSprites)
        {
            if (IsParked(sprite))
            {
                _cannons.Add(sprite);
            }
        }

        foreach (var sprite in _map.Sprites.GetNear(HeroAt - new Vector2(PoolScan), HeroAt + new Vector2(PoolScan)))
        {
            if (IsPool(sprite))
            {
                _pools.Add(sprite);
            }
        }

        foreach (var round in _map.UpdatedSprites)
        {
            if (round.Army != Hero.Army && round.Speed > 0 && round.Speed < Vid.Unlimited && round.Vid.Damage > 0 && HeroAt.NearLength(round.Position.AsVector2()) <= DodgeReach)
            {
                _rounds.Add(round);
            }
        }
    }

    private Vector2? FindDodge(Vector2? goal)
    {
        var planned = GetUnitDirection(goal, HeroAt);
        var step = FindPoolStep(planned) ?? FindRoundStep(planned);

        if (step is not null)
            return HeroAt + step.Value * SideStepAim;

        return _errand == Errand.Cannon ? null : SkirtCannon(planned);
    }

    private Vector2? FindPoolStep(Vector2 planned)
    {
        int plannedHits = _pools.Count == 0 ? 0 : CountPoolHits(planned);

        return plannedHits == 0 ? null : FindBestStep(StepClearance.Standing, StepRating.FewerPoolHits, default, -plannedHits, planned, float.MinValue);
    }

    private Vector2? FindRoundStep(Vector2 planned)
    {
        float plannedHit = _rounds.Count == 0 ? DodgeHorizon : MeasureFirstHit(planned);

        return plannedHit >= DodgeHorizon ? null : FindBestStep(StepClearance.Standing, StepRating.LaterFirstHit, default, plannedHit, planned, DodgeHorizon);
    }

    private bool IsTouchedAt(Vector2 heading, Sprite hazard, float range, float time, bool isMoving)
    {
        var hazardAt = hazard.Position.AsVector2();
        hazardAt += isMoving ? hazard.Direction.Vector * hazard.Speed * time : Vector2.Zero;

        return (HeroAt + heading * Hero.MaxSpeed * time - hazardAt).IsWithin(Hero.Vid.Half + hazard.Vid.Half + new Vector2(range));
    }

    private int CountPoolHits(Vector2 heading)
    {
        int hits = 0;
        for (float time = 0; time <= PoolHorizon; time += PoolStep)
        {
            foreach (var pool in _pools)
            {
                if (IsTouchedAt(heading, pool, pool.Vid.Weapon.BattleRange, time, isMoving: false))
                {
                    hits++;
                    break;
                }
            }
        }

        return hits;
    }

    private float MeasureFirstHit(Vector2 heading)
    {
        float first = DodgeHorizon;
        foreach (var round in _rounds)
        {
            for (float time = 0; time < first; time += DodgeStep)
            {
                if (IsTouchedAt(heading, round, round.Vid.DeathRange, time, isMoving: true))
                {
                    first = time;
                    break;
                }
            }
        }

        return first;
    }

    private Vector2? SkirtCannon(Vector2 heading)
    {
        if (heading == Vector2.Zero)
            return null;

        foreach (var cannon in _cannons)
        {
            var away = HeroAt - cannon.Position.AsVector2();
            var ahead = HeroAt + heading * CannonStep - cannon.Position.AsVector2();

            if (!IsParked(cannon) || ahead.Length() >= CannonKeep || away.LengthSquared() < 1)
                continue;

            var tangent = Vector2.Normalize(new Vector2(-away.Y, away.X));
            tangent = Vector2.Dot(tangent, heading) < 0 ? -tangent : tangent;

            return HeroAt + Vector2.Normalize(tangent + Vector2.Normalize(away) * MathF.Max(0, CannonKeep - away.Length()) / CannonKeep) * SideStepAim;
        }

        return null;
    }

    private bool SeekCannon()
    {
        if (_aimTarget is not { Army: Army.Monsters } || _map.CurrentTime - _cannonIdleSince < CannonRest || CountMonstersOnScreen() < CrowdSize)
        {
            EndErrand(Errand.Cannon);

            return false;
        }

        if (_errand == Errand.Cannon && _path.Count > 0)
            return true;

        EndErrand(Errand.Cannon);
        foreach (var cannon in _cannons)
        {
            if (!IsParked(cannon) || HeroAt.NearLength(cannon.Position.AsVector2()) > CannonSeekReach)
                continue;

            FloodWithin(CannonSeekReach * 2);

            if (PlanTrigger(cannon.Position.AsVector2(), CannonApproach))
            {
                BeginErrand(Errand.Cannon);

                return true;
            }
        }

        return false;
    }

    private void OperateCannon()
    {
        if (_aimTarget is { Army: Army.Monsters } && CountMonstersOnScreen() >= CrowdSize)
        {
            _cannonIdleSince = _map.CurrentTime;
        }
        else if (_map.CurrentTime - _cannonIdleSince > CannonPatience)
        {
            _goal = _tour[Math.Min(_cursor + 1, _tour.Length - 1)];
        }
    }

    private int CountMonstersOnScreen()
    {
        int count = 0;
        foreach (var sprite in _map.Sprites.GetNear(HeroAt - _gunnery.ScreenHalf, HeroAt + _gunnery.ScreenHalf))
        {
            count += sprite is { IsAlive: true, Army: Army.Monsters, IsBody: false } ? 1 : 0;
        }

        return count;
    }

    private bool IsBesideCannon(Vector2 point)
    {
        foreach (var cannon in _cannons)
        {
            if (IsParked(cannon) && point.NearLength(cannon.Position.AsVector2()) < CannonKeep && HeroAt.NearLength(cannon.Position.AsVector2()) < CannonKeep + CannonStep * 2)
                return true;
        }

        return false;
    }
}
