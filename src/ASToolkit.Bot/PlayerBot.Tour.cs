using System.Numerics;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Engine;

namespace ASToolkit.Bot;

internal sealed partial class PlayerBot
{
    private const float RejoinWindow = 2000;
    private const int MinPocketCells = 1260;
    private const float StuckReach = 512;
    private const int RejoinInterval = 240;
    private readonly bool _hasBreaker;
    private readonly bool _hasGenerator;
    private int _nextRejoinAt;
    private int _pocketVersion = -1;
    private int _pocketStart;
    private int _pocketOutside;
    private ClosedGates _pocketGates;

    private Vector2[] _tour = [];
    private Vector2[] _tourTargets = [];
    private float[] _tourProgress = [];
    private Vector2? _pocketGoal;
    private int _cursor;
    private int _farthest;

    public bool HasFinished => _tour.Length > 1 && _cursor == _tour.Length - 1;

    public bool CanContinue => _cursor < _tour.Length - 1;

    public float FarthestProgress => GetProgress(_farthest);

    private void BuildTour()
    {
        _tour = _analysis.Legs
            .SelectMany(leg => leg.Points.Skip(1))
            .Prepend(_analysis.Start)
            .ToArray();

        _tourTargets = _tour.ToArray();
        _tourProgress = new float[_tour.Length];
        for (int i = 1; i < _tour.Length; i++)
        {
            _tourProgress[i] = _tourProgress[i - 1] + Vector2.Distance(_tour[i], _tour[i - 1]);
        }

        float total = Math.Max(1, _tourProgress[^1]);
        for (int i = 0; i < _tour.Length; i++)
        {
            _tourProgress[i] /= total;
            int free = FindCellNear(_tour[i]);
            _tour[i] = free >= 0 ? _grid.GetCenter(free) : _tour[i];
        }
    }

    private float GetProgress(int cursor) => _tourProgress.Length < 2 ? 1 : _tourProgress[cursor];

    private float GetTourLength(int from, int to)
    {
        float length = 0;
        for (int i = from + 1; i <= to && i < _tour.Length; i++)
        {
            length += Vector2.Distance(_tour[i], _tour[i - 1]);
        }

        return length;
    }

    private void AdvanceTourCursor(int cursor)
    {
        _cursor = cursor;
        _farthest = Math.Max(_farthest, cursor);
    }

    private void SnapCursorToNearestTourPoint()
    {
        int best = _cursor;
        float bestDistance = _tour[_cursor].NearLength(HeroAt);
        for (int i = _cursor + 1; i < _tour.Length && GetTourLength(_cursor, i) <= RejoinWindow; i++)
        {
            float distance = _tour[i].NearLength(HeroAt);

            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        AdvanceTourCursor(best);
    }

    private void WalkTowardNextTourPoint()
    {
        while (true)
        {
            int next = Math.Min(_cursor + 1, _tour.Length - 1);

            if (HasReached(_tour[next]) || IsBesideCannon(_tour[next]))
            {
                AdvanceTourCursor(next);

                if (_cursor == _tour.Length - 1)
                    return;

                continue;
            }

            if (CanWalk(Hero.Position, _tour[next]))
            {
                _goal = _tour[next];

                return;
            }

            FloodWithin(FloodReach);
            int goal = FindReachedCellNear(_tourTargets[next]);
            _tour[next] = goal >= 0 ? _grid.GetCenter(goal) : _tour[next];

            if (PlanPath(goal, _tour[next]))
            {
                FollowPath();
            }
            else
            {
                LeaveTour();
            }

            return;
        }
    }

    private void PlanRejoin()
    {
        _nextRejoinAt = _map.CurrentTime + RejoinInterval;
        _pocketGoal = null;
        int start = FindPlayerCell(Hero.Position);

        if (_pocketVersion == _grid.Version && _pocketStart == start && _pocketGates == _grid.ClosedGates)
        {
            StayInPocket(start, isKnownPocket: true);
            return;
        }

        bool isComplete = _detourCell >= 0 || _map.DoorsLocked && _hasBreaker || _map.FencesUp && _hasGenerator || _map.DynamiteSites.Count > 0;
        FloodPlayer(isComplete ? int.MaxValue : (int)(FloodReach / WalkGrid.CellSize));

        if (_search.Reached.Length < MinPocketCells && !isComplete)
        {
            FloodPlayer(int.MaxValue);
            isComplete = true;
        }

        if (_search.Reached.Length < MinPocketCells)
        {
            StayInPocket(start, isKnownPocket: false);
            return;
        }

        if (_detourCell >= 0)
        {
            if (IsDetourWanted() && PlanPath(_detourCell, _detourEnd))
            {
                _errand = Errand.Detour;

                return;
            }

            EndDetour();
        }

        if (PlanBreaker() || IsGeneratorDue() && PlanGenerator() || PlanDynamite(isTourReachRequired: true))
        {
            _errand = Errand.Tour;

            return;
        }

        int first = _cursor;
        while (first < _tourTargets.Length - 1 && _grid.GetCell(_tourTargets[first]) < 0)
        {
            first++;
        }

        int bestIndex = FindRejoinIndex(first, out int bestGoal);

        if (bestIndex < 0 && !isComplete)
        {
            FloodPlayer(int.MaxValue);
            bestIndex = FindRejoinIndex(first, out bestGoal);
        }

        if (bestIndex >= 0)
        {
            AdvanceTourCursor(bestIndex);
            _tour[_cursor] = _grid.GetCenter(bestGoal);
            if (PlanPath(bestGoal, _tour[_cursor]))
            {
                _errand = Errand.Tour;
            }

            return;
        }

        if (PlanBreach())
        {
            _errand = Errand.Tour;

            return;
        }

        _cursor = _tour.Length - 1;
    }

    private void StayInPocket(int start, bool isKnownPocket)
    {
        if (!isKnownPocket)
        {
            var skipped = Hero.Vid.Half + _map.EmptyVid.Half;
            _pocketOutside = FindCellNear(HeroAt, StuckReach, NearCellMode.OutsidePocket, skipped);
            _pocketVersion = _grid.Version;
            _pocketStart = start;
            _pocketGates = _grid.ClosedGates;
        }

        _pocketGoal = _pocketOutside >= 0 ? SteerClear(_grid.GetCenter(_pocketOutside)) : null;
    }

    private int FindRejoinIndex(int first, out int bestGoal)
    {
        int bestIndex = -1;
        bestGoal = -1;
        for (int ahead = first; ahead < _tourTargets.Length && (bestIndex < 0 || GetTourLength(first, ahead) <= RejoinWindow); ahead++)
        {
            int goal = FindReachedCellNear(_tourTargets[ahead]);

            if (goal >= 0 && !HasReached(_grid.GetCenter(goal)) && (bestGoal < 0 || _search.GetSteps(goal) < _search.GetSteps(bestGoal)))
            {
                bestIndex = ahead;
                bestGoal = goal;
            }
        }

        return bestIndex;
    }

    private bool IsReachedOnTour(Vector2 site)
    {
        if (HasFinished)
            return true;

        RouteObjective? nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (var objective in _analysis.Objectives)
        {
            float distance = Vector2.DistanceSquared(objective.Position, site);
            if (objective.Kind == ObjectiveKind.DynamiteSite && distance < nearestDistance)
            {
                nearest = objective;
                nearestDistance = distance;
            }
        }

        return nearest is null || nearest.Progress <= FarthestProgress;
    }

    private bool IsGeneratorDue()
    {
        foreach (var objective in _analysis.Objectives)
        {
            if (objective.Kind == ObjectiveKind.Generator && GetTourLength(_cursor, GetTourIndex(objective.Progress)) <= RejoinWindow)
                return true;
        }

        return false;
    }

    private int GetTourIndex(float progress)
    {
        int index = Array.FindIndex(_tourProgress, tourProgress => tourProgress >= progress);

        return index < 0 ? _tour.Length - 1 : index;
    }
}
