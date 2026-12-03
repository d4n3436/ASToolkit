using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Core;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const float FloodReach = 2000;
    private const float EscapeReach = 240;
    private const float FreeReach = 60;
    private const float RecoveryReach = 512;
    private const float StartTolerance = 0.25f;
    private const float ScoreSpacing = 24;
    private const float SteeringReach = 48;
    private const float SideStepGrain = 4;
    private const float SideStepClearance = 16;
    private const float SideStepAim = 128;
    private const int BlockedMovementTime = 80;
    private const int NavigationPatience = 2000;
    private const int SteerPatience = 500;
    private const int SideStepHold = 1000;
    private const int PathLookahead = 16;
    private const int DetourSlack = 5000;
    private const int CompassSides = 8;

    private static readonly Vector2[] CompassSteps = Enumerable.Range(0, CompassSides)
        .Select(side => new Vector2(MathF.Cos(side * MathF.Tau / CompassSides), MathF.Sin(side * MathF.Tau / CompassSides)))
        .ToArray();

    private readonly Queue<Vector2> _path = [];
    private readonly List<Vector2> _way = [];
    private Vector2? _reachedGoal;
    private Vector2 _progressPosition;
    private Vector2 _sideStep;
    private Vector3 _lastStartPoint;
    private int _lastStartCell;
    private int _lastStartVersion = -1;
    private int _progressTime;
    private int _blockedMovementTime;
    private int _pathEnds;
    private int _sideStepEnds;

    private bool HasReached(Vector2 target) => _reachedGoal == target || Hero.IsTouching(target, _map.EmptyVid.Half);

    private bool CanWalk(Vector3 from, Vector2 to) => _grid.GetCell(to) >= 0 && _map.CanMove(_grid.Walker, from, to, anticipateDoors: true);

    private void ObserveMovement(Vector2 previous)
    {
        float size = Hero.Vid.Size.X;
        _blockedMovementTime = _goal is not null && HeroAt == previous ? _blockedMovementTime + _map.FrameTime : 0;

        if (_goal is null || Vector2.DistanceSquared(HeroAt, _progressPosition) >= size * size)
        {
            _progressPosition = HeroAt;
            _progressTime = _map.CurrentTime;
        }

        bool isStalled = _map.CurrentTime - _progressTime >= NavigationPatience;

        if (_blockedMovementTime < BlockedMovementTime && !isStalled)
            return;

        if (isStalled && _detourCell >= 0)
        {
            EndDetour();
        }

        _path.Clear();
        LeaveTour();

        if (!isStalled || !PlanRecovery())
        {
            EndErrand(Errand.Recovery);
        }

        _blockedMovementTime = 0;
        _progressTime = isStalled ? _map.CurrentTime : _progressTime;
    }

    private bool PlanRecovery()
    {
        FloodWithin(EscapeReach);
        float reach = Hero.Vid.Size.X * 2;

        var best = new BestCell(0);

        foreach (int cell in _search.Reached)
        {
            var center = _grid.GetCenter(cell);

            if (IsScored(center))
                best.Offer(cell, (center - HeroAt).LengthSquared() <= reach * reach && _map.CanMove(Hero.Vid, Hero.Position, center) ? Vector2.Dot(center - HeroAt, Hero.Direction.Vector) : float.MinValue);
        }

        bool isPlanned = PlanCell(best.Cell);

        if (isPlanned)
        {
            BeginErrand(Errand.Recovery, isOffTour: true);
        }

        return isPlanned;
    }

    private int FloodPlayer(int maxSteps)
    {
        int cell = FindPlayerCell(Hero.Position);
        _search.SearchFrom(cell, _grid.ClosedGates, maxSteps);

        return cell;
    }

    private void FloodWithin(float reach) => FloodPlayer((int)(reach / WalkGrid.CellSize));

    private int FindPlayerCell(Vector3 point)
    {
        if (_lastStartVersion == _grid.Version && Vector3.DistanceSquared(_lastStartPoint, point) < StartTolerance)
            return _lastStartCell;

        _lastStartCell = -1;
        for (float reach = FreeReach; reach <= RecoveryReach && _lastStartCell < 0; reach *= 2)
        {
            _lastStartCell = _grid.FindPassableCell(point.AsVector2(), reach, _grid.ClosedGates, new ClearMoveCellFilter(_map, _grid, point));
        }

        _lastStartPoint = point;
        _lastStartVersion = _grid.Version;

        return _lastStartCell;
    }

    private int FindCellNear(Vector2 point, float reach = FreeReach, NearCellMode mode = NearCellMode.Any, Vector2 skipped = default) =>
        _grid.FindPassableCell(point, reach, _grid.ClosedGates, new NearCellFilter(_grid, _search, mode, point, HeroAt, skipped));

    private int FindReachedCellNear(Vector2 point, float reach = FreeReach) => FindCellNear(point, reach, NearCellMode.Reached);

    private static bool IsScored(Vector2 center) => center.X % ScoreSpacing == 0 && center.Y % ScoreSpacing == 0;

    private bool PlanCell(int cell) => cell >= 0 && PlanPath(cell, _grid.GetCenter(cell));

    private bool PlanTrigger(Vector2 point, float reach)
    {
        int cell = _search.FindReachedNear(point, reach);

        return cell >= 0 && PlanPath(cell, point, approachEnd: true);
    }

    private bool PlanPath(int goal, Vector2 end, bool approachEnd = false)
    {
        _path.Clear();

        if (goal < 0 || !_search.TryGetPath(goal, _way))
            return false;

        _search.SimplifyPath(_way, _grid.ClosedGates);
        foreach (var point in _way)
        {
            _path.Enqueue(point);
        }

        var last = _grid.GetCenter(goal);
        _path.Enqueue(approachEnd || CanWalk(new Vector3(last, _map.GetGroundZForMoveTo(Hero.Vid, last)), end) ? end : last);
        float length = _way.Count == 0 ? 0 : Vector2.Distance(HeroAt, _way[0]);
        for (int i = 1; i < _way.Count; i++)
        {
            length += Vector2.Distance(_way[i - 1], _way[i]);
        }

        _pathEnds = _map.CurrentTime + (int)(length / Hero.MaxSpeed) + DetourSlack;

        return true;
    }

    private void FollowPath()
    {
        if (_map.CurrentTime > _pathEnds)
        {
            _path.Clear();
        }

        while (_path.Count > 0 && HasReached(_path.Peek()))
        {
            _path.Dequeue();
        }

        if (_path.Count > 1 && IsWakeTick)
        {
            SkipAheadOnPath();
        }

        if (_path.Count > 0)
        {
            var point = _path.Peek();
            _goal = SteerClear(_path.Count > 1 ? point + Vector2.Normalize(point - HeroAt) * SteeringReach : point);
        }
    }

    private void SkipAheadOnPath()
    {
        var previous = HeroAt;
        int index = 0;
        int skip = 0;
        foreach (var point in _path)
        {
            if (index >= PathLookahead || Vector2.Dot(point - previous, previous - HeroAt) < 0 || !CanWalk(Hero.Position, point))
                break;

            skip = index++;
            previous = point;
        }

        while (skip-- > 0)
        {
            _path.Dequeue();
        }
    }

    private Vector2 SteerClear(Vector2 goal)
    {
        var start = Hero.Position;
        var toward = goal - HeroAt;

        if (toward.LengthSquared() < 1 || _worstThreat is not null)
            return goal;

        if (_map.CurrentTime < _sideStepEnds)
            return _sideStep;

        toward = Vector2.Normalize(toward);

        if (_map.CurrentTime - _progressTime < SteerPatience || CanMoveClear(start, toward, SideStepClearance))
            return goal;

        var best = FindBestStep(StepClearance.Wide, StepRating.Alignment, toward, float.MinValue) ??
            FindBestStep(StepClearance.Narrow, StepRating.Alignment, toward, float.MinValue);

        if (best is null)
            return goal;

        _sideStep = HeroAt + best.Value * SteeringReach;
        _sideStepEnds = _map.CurrentTime + SideStepHold;

        return _sideStep;
    }

    private bool CanStandAfterStep(Vector3 start, Vector2 step)
    {
        for (float distance = SideStepGrain; distance <= SideStepClearance; distance += SideStepGrain)
        {
            if (!_map.CanStand(Hero.Vid, start + (step * distance).AsVector3()))
                return false;
        }

        return true;
    }

    private bool CanMoveClear(Vector3 start, Vector2 step, float length) => _map.CanMove(Hero.Vid, start, start.AsVector2() + step * length);

    private bool IsStepOpen(StepClearance clearance, Vector2 step) => clearance switch
    {
        StepClearance.Standing => CanStandAfterStep(Hero.Position, step),
        StepClearance.Wide => CanMoveClear(Hero.Position, step, SideStepClearance),
        _ => CanMoveClear(Hero.Position, step, SideStepGrain)
    };

    private float RateStep(StepRating rating, Vector2 step, Vector2 toward) => rating switch
    {
        StepRating.Alignment => Vector2.Dot(step, toward),
        StepRating.FewerPoolHits => -CountPoolHits(step),
        _ => MeasureFirstHit(step)
    };

    private Vector2? FindBestStep(StepClearance clearance, StepRating rating, Vector2 toward, float floor, Vector2 heading = default, float tieFrom = float.PositiveInfinity)
    {
        Vector2? best = null;
        for (int side = 0; side < CompassSides; side++)
        {
            var step = CompassSteps[side];

            if (!IsStepOpen(clearance, step))
                continue;

            float value = RateStep(rating, step, toward);

            if (value > floor || value.IsExactly(floor) && value >= tieFrom && best is not null && Vector2.Dot(step, heading) > Vector2.Dot(best.Value, heading))
            {
                floor = value;
                best = step;
            }
        }

        return best;
    }
}
