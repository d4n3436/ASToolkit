using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const int WakeInterval = 80;
    private const int DecisionInterval = 16;
    private const int TerrainInterval = 240;
    private const float IdleCursorReach = 200;

    private readonly FramePacer _pacer;
    private readonly Map _map;
    private readonly RouteAnalysis _analysis;
    private readonly WalkGrid _grid;
    private readonly PathSearch _search;
    private readonly Gunnery _gunnery;
    private readonly PlayerState _state;
    private readonly PickupTracker _pickups;
    private readonly InputDriver _input;
    private Sprite? _player;
    private PlayerCommand _command;
    private Vector2? _goal;
    private Vector2 _aimCursor;
    private int _weapon = Sprite.Pistols;
    private Errand _errand;
    private Errand _resumeErrand;
    private int _nextTerrainAt;
    private bool _lastDoorsLocked;
    private bool _lastFencesUp;

    public PlayerBot(Map map, FramePacer pacer, RouteAnalysis analysis, WalkGrid grid, PathSearch search, ControlSettings controls)
    {
        _map = map;
        _pacer = pacer;
        _state = new PlayerState(map);
        _pickups = new PickupTracker(map);
        _analysis = analysis;
        _grid = grid;
        _search = search;
        _gunnery = new Gunnery(map);
        _input = new InputDriver(map, controls);
        _hasBreaker = analysis.Objectives.Any(objective => objective.Kind == ObjectiveKind.Breaker);
        _hasGenerator = analysis.Objectives.Any(objective => objective.Kind == ObjectiveKind.Generator);
        _lastDoorsLocked = map.DoorsLocked;
        _lastFencesUp = map.FencesUp;
        _holes = map.UpdatedSprites
            .Where(sprite => sprite.Vid.Id is KnownObject.SmallMonsterHole or KnownObject.BigMonsterHole)
            .Select(sprite => sprite.Position.AsVector2())
            .ToArray();

        BuildTour();
    }

    public bool HasStarted => _player is not null;

    private Sprite Hero => _map.Flagman(0)!;

    private Vector2 HeroAt => Hero.Position.AsVector2();

    private bool IsWakeTick => _map.CurrentTime % WakeInterval < _map.FrameTime;

    private bool IsInCannon => Hero.Vid.Id == KnownObject.MannedCannon;

    private bool IsProtected
    {
        get
        {
            foreach (var link in Hero.EnumerateLinks())
            {
                if (link.Vid.Id is KnownObject.InvulnerabilityEffect or KnownObject.RescueMedkitEffect)
                    return true;
            }

            return false;
        }
    }

    public void PlayTick()
    {
        if (_map.Flagman(0) is null)
        {
            if (HasStarted)
            {
                _input.PressCommand(_command);
            }

            _map.StepAimed(_pacer, _input.Cursor);

            return;
        }

        if (!HasStarted)
        {
            _player = Hero;
            _aimCursor = PlayerCommand.GetCursor(_player.Position);
            _rubbleReach = (_map.FindVid(KnownObject.RubblePile)?.Half ?? Vector2.Zero) + _player.Vid.Half;
        }

        if (_map.CurrentTime % DecisionInterval < _map.FrameTime)
        {
            _command = ChooseCommand();
        }

        var command = _command;
        var dodge = IsInCannon ? null : FindDodge(command.Destination);

        if (dodge is not null)
        {
            command = command with { Destination = dodge };
        }

        var previous = HeroAt;
        bool hasStarted = _input.PressCommand(command);
        _reachedGoal = hasStarted ? null : _input.Arrival ?? _reachedGoal;
        _map.StepAimed(_pacer, _input.Cursor);

        if (_map.Flagman(0) is not null)
        {
            ObserveMovement(previous);
        }
    }

    private static bool IsBaseErrand(Errand errand) => errand is Errand.Tour or Errand.Rejoin or Errand.Detour;

    private PlayerCommand ChooseCommand()
    {
        _goal = null;
        SynchronizeWithMap();

        if (IsWakeTick || _aimTarget is { IsAlive: false } || _mine is { IsAlive: false })
        {
            FindTargets();
            ScanHazards();
        }

        var mine = _mine is { IsAlive: true } ? _mine : null;
        var target = _isMineNear ? mine : null;
        target ??= _aimTarget ?? mine ?? (_chained.Count == 0 ? FindBreach() ?? FindLootCrate() : null);
        var threat = _worstThreat is { IsAlive: true } ? _worstThreat : null;
        float intrusion = threat is null ? float.MinValue : GetKeptDistance(threat) - HeroAt.NearLength(threat.Position.AsVector2());

        if (target is not null && Hero.Link is { IsReloading: false })
        {
            _weapon = target == _aimTarget || target == _breachWall ? _gunnery.SelectWeapon(target) : Sprite.Pistols;
        }
        else if (target is null)
        {
            _weapon = _gunnery.SelectIdleWeapon();
        }

        ChooseErrand(target, threat, intrusion);
        PerformErrand();

        if (target is not null)
        {
            _aimCursor = PlayerCommand.GetCursor(_gunnery.GetAimPoint(target, _weapon));
        }
        else if (_goal is not null && HeroAt.NearLength(_goal.Value) >= 1)
        {
            _aimCursor = PlayerCommand.GetCursor(Hero.Position) + Vector2.Normalize(_goal.Value - HeroAt) * IdleCursorReach;
        }

        return new PlayerCommand(_goal, _aimCursor, target is not null, _weapon);
    }

    private Sprite? FindArmedBlastNear()
    {
        foreach (var explosive in _map.ArmedDynamite)
        {
            if (HeroAt.NearLength(explosive.Position.AsVector2()) < BlastSafetyReach)
                return explosive;
        }

        return null;
    }

    private void BeginErrand(Errand errand, bool isOffTour = false)
    {
        if (isOffTour)
        {
            _resumeErrand = Errand.Rejoin;
        }
        else if (IsBaseErrand(_errand))
        {
            _resumeErrand = _errand;
        }

        _errand = errand;
    }

    private void EndErrand(Errand errand)
    {
        _errand = _errand == errand ? _resumeErrand : _errand;
    }

    private void LeaveTour()
    {
        _resumeErrand = Errand.Rejoin;
        _errand = IsBaseErrand(_errand) ? Errand.Rejoin : _errand;
    }

    private void ChooseErrand(Sprite? target, Sprite? threat, float intrusion)
    {
        var blast = FindArmedBlastNear();

        if (IsInCannon)
        {
            BeginErrand(Errand.Operate);
        }
        else if (blast is not null)
        {
            if (_errand != Errand.Blast || _path.Count == 0 || IsWakeTick)
            {
                PlanBlastEscape(blast.Position.AsVector2());
            }
        }
        else if (SeekCannon() || _errand == Errand.Recovery || SeekHealth())
        {
            return;
        }
        else if (threat is not null && (intrusion > 0 || GetHeldRange(threat) > 0 && intrusion > -HeldBand))
        {
            ChooseRetreat(threat, intrusion);
        }
        else if (_isMineNear && target == _mine)
        {
            HoldAtMine();
        }
        else if (!CanContinue)
        {
            BeginErrand(Errand.Hunt);

            if ((_path.Count == 0 || _map.CurrentTime > _pathEnds) && _map.CurrentTime >= _nextHuntAt)
            {
                PlanHunt();
            }
        }
        else if (!PlantNearby())
        {
            ChooseTourErrand(target, threat);
        }
    }

    private void ChooseRetreat(Sprite threat, float intrusion)
    {
        if (_errand != Errand.Retreat || _path.Count == 0)
        {
            PlanEscape();
        }

        if (_path.Count > 0)
        {
            BeginErrand(Errand.Retreat, isOffTour: true);
        }
        else
        {
            bool isAdvancing = intrusion > 0 || GetHeldRange(threat) <= 0 || !CanShootFrom(threat, HeroAt);
            BeginErrand(isAdvancing ? Errand.Advance : Errand.Hold);
        }
    }

    private void HoldAtMine()
    {
        BeginErrand(Errand.Hold);
        _path.Clear();
        _mineHeldSince = _mineHeldSince == 0 ? _map.CurrentTime : _mineHeldSince;

        if (_map.CurrentTime - _mineHeldSince > MineHoldPatience)
        {
            _unreachable.Add(_mine!);
        }
    }

    private void ChooseTourErrand(Sprite? target, Sprite? threat)
    {
        _errand = IsBaseErrand(_errand) ? _errand : _resumeErrand;

        if (_errand == Errand.Rejoin)
        {
            if (_map.CurrentTime >= _nextRejoinAt)
            {
                PlanRejoin();
            }
        }
        else if (IsBreaching(target))
        {
            BeginErrand(Errand.Hold);
        }
        else if (_errand == Errand.Detour && _path.Count == 0)
        {
            EndDetour();
            PlanDetour();
        }
        else if (_path.Count == 0 && threat is null && IsWakeTick)
        {
            PlanDetour();
        }
    }

    private void PerformErrand()
    {
        switch (_errand)
        {
            case Errand.Operate:
                OperateCannon();
                break;
            case Errand.Hold:
                break;
            case Errand.Advance:
                WalkTowardNextTourPoint();
                break;
            case Errand.Rejoin:
                FollowPath();
                _goal ??= _pocketGoal;
                break;
            case Errand.Tour or Errand.Detour:
                if (_path.Count > 0)
                {
                    FollowPath();
                }
                else
                {
                    WalkTowardNextTourPoint();
                }

                break;
            default:
                FollowPath();
                _errand = _path.Count == 0 ? _resumeErrand : _errand;
                break;
        }
    }

    private void SynchronizeWithMap()
    {
        bool respawned = _map.Flagman(0) != _player;
        _player = Hero;

        if (respawned)
        {
            _path.Clear();
            _errand = Errand.Rejoin;
            _resumeErrand = Errand.Rejoin;
            _aimTarget = null;
            _worstThreat = null;
            _detourTarget = null;
            _detourCell = -1;
            _progressTime = _map.CurrentTime;
        }

        if (!respawned && !IsWakeTick)
            return;

        bool isTerrainDue = _map.CurrentTime >= _nextTerrainAt;
        bool terrainChanged = isTerrainDue && _grid.RefreshChangedCells();
        _nextTerrainAt = isTerrainDue ? _map.CurrentTime + TerrainInterval : _nextTerrainAt;
        bool doorsLocked = _map.DoorsLocked;
        bool fencesUp = _map.FencesUp;
        bool gatesChanged = _lastDoorsLocked != doorsLocked || _lastFencesUp != fencesUp;

        if (!gatesChanged && !terrainChanged)
            return;

        _unreachable.Clear();
        _lastDoorsLocked = doorsLocked;
        _lastFencesUp = fencesUp;
        _path.Clear();
        LeaveTour();

        if (gatesChanged)
        {
            SnapCursorToNearestTourPoint();
        }
    }
}
