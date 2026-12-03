using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Core;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const float BreakerReach = 40;
    private const float BreachReach = 160;
    private const float DetourReach = 400;
    private const float PickupReach = 60;
    private const float AmmoReach = 50;
    private const float SecretReach = 300;
    private const float CacheReach = 300;
    private const float PlantReach = 1000;
    private const float PlantSightReach = 2 * PlantReach;
    private const float PathStepLength = 24;
    private const float SideStep = 48;
    private const float HurtShare = 0.6f;
    private const float HealthReach = 1500;
    private const int HuntInterval = 500;
    private const int SecretInterval = 1000;
    private const int BreachPatience = 20000;
    private const int BreachStall = 4000;

    private readonly Dictionary<Sprite, PickupSpot> _pickupSpots = [];
    private readonly HashSet<Sprite> _unreachable = [];
    private readonly List<WeaponCache> _caches = [];
    private int _nextHealthAt;
    private Sprite? _detourTarget;
    private Sprite? _breachWall;
    private Vector2 _detourEnd;
    private int _detourCell = -1;
    private int _breachSince;
    private int _breachHp;
    private int _breachHpChangedAt;
    private int _nextSecretAt;
    private int _nextHuntAt;
    private int _nextPlantAt;

    private static float GetPickupReach(KnownObject id) => id.IsAmmo ? AmmoReach : PickupReach;

    private static int DiscountWeaponSteps(int steps) => steps > 0 ? Math.Max(1, (int)(steps * DetourReach / FloodReach)) : steps;

    private int GetNearerCell(int best, int cell) =>
        cell >= 0 && _search.GetSteps(cell) >= 0 && (best < 0 || _search.GetSteps(cell) < _search.GetSteps(best)) ? cell : best;

    private bool IsNewWeapon(KnownObject id) => id is >= KnownObject.Shotgun and <= KnownObject.MagmaMinigun && !_state.HasWeapon(id - KnownObject.GetWeaponPickup(0));

    private bool IsCached(Sprite pickup)
    {
        int slot = pickup.Vid.Id.GetAmmoSlot();
        var position = pickup.Position.AsVector2();
        foreach (var cache in _caches)
        {
            if (cache.Slot == slot && cache.Position.NearLength(position) <= CacheReach)
                return true;
        }

        return false;
    }

    private bool IsWanted(KnownObject id)
    {
        int slot = id.GetAmmoSlot();

        return _state.CanTakePickup(id) && (slot < 0 || _state.HasWeapon(slot));
    }

    private bool IsWantedContent(Sprite holder)
    {
        foreach (int item in holder.Items)
        {
            if (IsWanted((KnownObject)item))
                return true;
        }

        return false;
    }

    private PickupSpot GetPickupSpot(Sprite pickup)
    {
        if (_pickupSpots.TryGetValue(pickup, out var cached) &&
            !(_pickups.IsDropped(pickup) && Vector2.DistanceSquared(cached.Position, pickup.Position.AsVector2()) >= PathStepLength * PathStepLength))
            return cached;

        var position = pickup.Position.AsVector2();
        int collected = -1;
        for (int i = 0; i < _tour.Length; i++)
        {
            collected = _tour[i].NearLength(position) < GetPickupReach(pickup.Vid.Id) ? i : collected;
        }

        return _pickupSpots[pickup] = new PickupSpot(position, FindCellNear(position), collected);
    }

    private bool SeekHealth()
    {
        if (_state.HealthShare > HurtShare)
        {
            EndErrand(Errand.Health);

            return false;
        }

        if (_errand == Errand.Health && _path.Count > 0)
            return true;

        EndErrand(Errand.Health);
        if (_map.CurrentTime < _nextHealthAt)
            return false;

        _nextHealthAt = _map.CurrentTime + HuntInterval;
        FloodWithin(HealthReach);
        int best = -1;
        foreach (var pickup in _pickups.Pickups)
        {
            int cell = _grid.GetCell(pickup.Position.AsVector2());

            if (pickup.Vid.Id is KnownObject.Health or KnownObject.BigHealth or KnownObject.MegaHealth && !_unreachable.Contains(pickup) && cell >= 0 && _search.GetSteps(cell) > 0)
            {
                best = GetNearerCell(best, cell);
            }
        }

        bool isPlanned = PlanCell(best);

        if (isPlanned)
        {
            BeginErrand(Errand.Health);
        }

        return isPlanned;
    }

    private void PlanHunt()
    {
        _nextHuntAt = _map.CurrentTime + HuntInterval;
        FloodPlayer(int.MaxValue);

        if (PlanExit() || PlanBreaker() || PlanGenerator() || PlanDynamite(isTourReachRequired: true))
            return;

        int goal = -1;
        foreach (var sprite in _map.Monsters)
        {
            if (!sprite.IsAlive || sprite.Army != Army.Monsters)
                continue;

            int cell = _grid.GetCell(sprite.Position.AsVector2());
            cell = cell < 0 || _search.GetSteps(cell) < 0 ? FindReachedCellNear(sprite.Position.AsVector2()) : cell;
            cell = cell < 0 ? FindFiringSpot(sprite) : cell;

            goal = GetNearerCell(goal, cell);
        }

        PlanCell(goal >= 0 ? goal : FindReachedCellNear(_tourTargets[^1]));
    }

    private bool PlanExit()
    {
        if (_analysis.Exit is null)
            return false;

        var exit = _analysis.Exit.Value;

        return PlanTrigger(exit.Center.ToVector2(), exit.Radius) || PlanBreach();
    }

    private bool PlanBreach()
    {
        var ahead = _tourTargets[Math.Min(_cursor + 1, _tourTargets.Length - 1)];
        var previous = _breachWall;
        _breachWall = null;
        int goal = -1;
        float best = float.MaxValue;
        foreach (var body in _map.Bodies)
        {
            if (!body.IsAlive || body.Vid.Id is not (KnownObject.BreakableWall or KnownObject.BreakableWall2))
                continue;

            var wall = body.Position.AsVector2();
            float score = Vector2.Distance(HeroAt, wall) + Vector2.Distance(wall, ahead);
            int cell = score < best ? FindReachedCellNear(wall, BreachReach) : -1;

            if (cell >= 0)
            {
                _breachWall = body;
                goal = cell;
                best = score;
            }
        }

        if (_breachWall is null)
            return false;

        _breachSince = _breachWall == previous ? _breachSince : _map.CurrentTime;
        int spot = FindFiringSpot(_breachWall, isAimedAround: true);

        return PlanCell(spot >= 0 ? spot : goal);
    }

    private Sprite? FindBreach() =>
        _breachWall is { IsAlive: true } && _gunnery.IsOnScreen(_breachWall.Position.AsVector2()) && _gunnery.HasClearAim(_breachWall) ? _breachWall : null;

    private bool IsBreaching(Sprite? target)
    {
        if (target is null || target != _breachWall)
            return false;

        if (target.Hp != _breachHp)
        {
            _breachHp = target.Hp;
            _breachHpChangedAt = _map.CurrentTime;
        }

        if (_map.CurrentTime - _breachHpChangedAt > BreachStall)
        {
            _unreachable.Add(target);
            _breachWall = null;

            return false;
        }

        return _map.CurrentTime - _breachSince <= BreachPatience;
    }

    private bool PlanBreaker() =>
        _map.DoorsLocked && _analysis.Objectives.Any(objective => objective.Kind == ObjectiveKind.Breaker && PlanTrigger(objective.Position, BreakerReach));

    private bool PlanGenerator()
    {
        if (!_map.FencesUp)
            return false;

        foreach (var body in _map.Bodies)
        {
            if (body is not { IsAlive: true, Vid.Id: KnownObject.Generator })
                continue;

            int spot = FindFiringSpot(body, GetRubbleHalf(body), isAimedAround: true);

            if (spot >= 0 ? PlanCell(spot) : PlanTrigger(body.Position.AsVector2(), BreakerReach))
                return true;
        }

        return false;
    }

    private Vector2 GetRubbleHalf(Sprite body)
    {
        var remains = _map.FindVid(body.Vid.DeathChild);

        if (remains is null || remains.HeightPoints.Count == 0)
            return default;

        var extent = Vector2.Zero;
        foreach (var point in remains.HeightPoints)
        {
            extent = Vector2.Max(extent, Vector2.Abs(new Vector2(point.X, point.Y)));
        }

        return extent + new Vector2(Map.GridZCellSize) + Hero.Vid.Half;
    }

    private bool PlanDynamite(bool isTourReachRequired)
    {
        int bestCell = -1;
        int fewest = int.MaxValue;
        var end = Vector2.Zero;

        void OfferDynamiteCell(int cell, Vector2 point)
        {
            int steps = _search.GetSteps(cell);

            if (steps >= 0 && steps < fewest)
            {
                bestCell = cell;
                fewest = steps;
                end = point;
            }
        }

        if (_state.HasDynamite)
        {
            foreach (var site in _map.DynamiteSites)
            {
                var point = site.Position.AsVector2();

                if (!isTourReachRequired || IsReachedOnTour(point))
                {
                    OfferDynamiteCell(_search.FindReachedNear(point, BreakerReach), point);
                }
            }
        }
        else if (!isTourReachRequired || _map.DynamiteSites.Any(site => IsReachedOnTour(site.Position.AsVector2())))
        {
            foreach (var pickup in _pickups.Pickups.Where(pickup => pickup.Vid.Id == KnownObject.Dynamite))
            {
                OfferDynamiteCell(GetPickupSpot(pickup).Cell, pickup.Position.AsVector2());
            }
        }

        return bestCell >= 0 && PlanPath(bestCell, end, approachEnd: _state.HasDynamite);
    }

    private bool PlantNearby()
    {
        if (_map.DynamiteSites.Count == 0)
        {
            EndErrand(Errand.Plant);

            return false;
        }

        if (_errand == Errand.Plant && _path.Count > 0)
            return true;

        EndErrand(Errand.Plant);
        if (_map.CurrentTime < _nextPlantAt || !HasPlantTargetNear())
            return false;

        FloodWithin(PlantReach);
        bool isPlanned = PlanDynamite(isTourReachRequired: false);
        _nextPlantAt = isPlanned ? _nextPlantAt : _map.CurrentTime + HuntInterval;

        if (isPlanned)
        {
            BeginErrand(Errand.Plant);
        }

        return isPlanned;
    }

    private bool HasPlantTargetNear() => _state.HasDynamite
        ? _map.DynamiteSites.Any(IsInPlantSight)
        : _pickups.Pickups.Any(pickup => pickup.Vid.Id == KnownObject.Dynamite && IsInPlantSight(pickup));

    private bool IsInPlantSight(Sprite sprite) => HeroAt.NearLength(sprite.Position.AsVector2()) < PlantSightReach;

    private bool PlanDetour()
    {
        FloodWithin(DetourReach);
        Sprite? best = null;
        int bestCell = -1;
        int bestSteps = (int)(DetourReach / WalkGrid.CellSize);

        foreach (var pickup in _pickups.Pickups)
        {
            if (_unreachable.Contains(pickup) || !IsWanted(pickup.Vid.Id))
                continue;

            var spot = GetPickupSpot(pickup);
            int cell = spot.Cell;
            int collected = spot.Collected;
            float reach = GetPickupReach(pickup.Vid.Id) * 2;
            bool isFavored = IsNewWeapon(pickup.Vid.Id) || IsCached(pickup);

            if (cell >= 0 && (collected <= _cursor || _pickups.IsDropped(pickup) || isFavored))
            {
                cell = _search.GetSteps(cell) < 0 ? FindReachedCellNear(pickup.Position.AsVector2(), reach) : cell;

                OfferDetourTarget(pickup, cell >= 0 && _grid.GetCenter(cell).NearLength(pickup.Position.AsVector2()) < reach ? cell : -1, isFavored);
            }
        }

        foreach (var body in _map.UpdatedSprites)
        {
            if (body.Vid.Id == KnownObject.Crate && body.IsAlive && body.Vid.MaxHp > 0 && !_unreachable.Contains(body) && IsWantedContent(body))
            {
                OfferDetourTarget(body, FindReachedCellNear(body.Position.AsVector2()), isFavored: false);
            }
        }

        if (best is null)
            return PlanSecret(bestSteps);

        _detourTarget = best;

        return StartDetour(bestCell, best.Vid.Id == KnownObject.Crate ? _grid.GetCenter(bestCell) : best.Position.AsVector2());

        void OfferDetourTarget(Sprite subject, int cell, bool isFavored)
        {
            int steps = cell >= 0 ? _search.GetSteps(cell) : -1;
            steps = isFavored ? DiscountWeaponSteps(steps) : steps;

            if (steps > 0 && steps <= bestSteps)
            {
                best = subject;
                bestCell = cell;
                bestSteps = steps;
            }
        }
    }

    private bool PlanSecret(int maxSteps)
    {
        if (_map.CurrentTime < _nextSecretAt)
            return false;

        Sprite? wall = null;
        int spot = -1;
        int nearest = maxSteps;
        foreach (var element in _analysis.Elements.Where(element => element.Kind == ElementKind.SecretWall))
        {
            var point = element.Position;
            Sprite? body = null;
            foreach (var candidate in _map.Sprites.GetNear(point - new Vector2(SideStep), point + new Vector2(SideStep)))
            {
                body = candidate.IsBody && candidate is { IsAlive: true, Vid.Id: KnownObject.BreakableWall } ? candidate : body;
            }

            if (body is null || _unreachable.Contains(body))
                continue;

            bool hasUnreachedLoot = false;
            bool hasNewWeapon = false;
            foreach (var pickup in _pickups.Pickups)
            {
                if (Vector2.Distance(pickup.Position.AsVector2(), point) >= SecretReach)
                    continue;

                hasUnreachedLoot |= IsWanted(pickup.Vid.Id) && FindReachedCellNear(pickup.Position.AsVector2()) < 0;
                hasNewWeapon |= IsNewWeapon(pickup.Vid.Id);
            }

            if (!hasUnreachedLoot)
                continue;

            int cell = FindFiringSpot(body);
            int steps = cell >= 0 ? _search.GetSteps(cell) : -1;
            steps = hasNewWeapon ? DiscountWeaponSteps(steps) : steps;

            if (steps >= 0 && steps <= nearest)
            {
                wall = body;
                spot = cell;
                nearest = steps;
            }
        }

        if (wall is null)
        {
            _nextSecretAt = _map.CurrentTime + SecretInterval;

            return false;
        }

        _breachSince = _breachWall == wall ? _breachSince : _map.CurrentTime;
        _breachWall = wall;
        _detourTarget = wall;

        return StartDetour(spot, _grid.GetCenter(spot));
    }

    private bool StartDetour(int goal, Vector2 end)
    {
        _detourCell = goal;
        _detourEnd = end;
        bool isPlanned = PlanPath(goal, end);
        _errand = isPlanned ? Errand.Detour : _errand;

        return isPlanned;
    }

    private bool IsDetourWanted()
    {
        if (_detourTarget is null)
            return false;

        if (_detourTarget.Vid.MaxHp > 0)
            return _detourTarget.IsAlive;

        return _pickups.Pickups.Contains(_detourTarget) && IsWanted(_detourTarget.Vid.Id);
    }

    private void EndDetour()
    {
        if (_detourTarget is not null && IsDetourWanted())
        {
            _unreachable.Add(_detourTarget);
        }
        else if (_detourTarget is { Vid.Id: >= KnownObject.Shotgun and <= KnownObject.MagmaMinigun })
        {
            _caches.Add(new WeaponCache(_detourTarget.Vid.Id - KnownObject.GetWeaponPickup(0), _detourTarget.Position.AsVector2()));
        }

        _detourCell = -1;
        _detourTarget = null;
        LeaveTour();
    }
}
