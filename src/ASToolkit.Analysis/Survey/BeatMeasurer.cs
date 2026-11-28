using ASToolkit.Analysis.Levels;

namespace ASToolkit.Analysis.Survey;

/// <summary>
/// Provides the beats of a surveyed level from its fights, landmarks, pickups and phases.
/// </summary>
public sealed class BeatMeasurer
{
    /// <summary>
    /// Represents the route distance in pixels within which encounters of the same phase count as one fight.
    /// </summary>
    public const int FightReach = 1000;

    /// <summary>
    /// Represents the smallest share of a level's hit points an encounter holds to count as a fight.
    /// </summary>
    public const float MinFightShare = 0.02f;

    private const int IntensityWindow = 1600;

    private readonly LevelSurvey _survey;
    private readonly LevelProgression _progression;
    private readonly (int Start, int End)[] _spans;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeatMeasurer"/> class.
    /// </summary>
    /// <param name="survey">The survey of the level.</param>
    /// <param name="progression">The progression of the level.</param>
    public BeatMeasurer(LevelSurvey survey, LevelProgression progression)
    {
        _survey = survey;
        _progression = progression;
        _spans = progression.Phases.Select(GetSpan).ToArray();
    }

    /// <summary>
    /// Returns the beats of the level in tour order.
    /// </summary>
    /// <returns>The beats of the level.</returns>
    public LevelBeat[] Measure()
    {
        if (_progression.Phases.Count == 0)
        {
            return [];
        }

        var fights = _survey.Encounters
            .Where(encounter => encounter.HitPoints > 0)
            .ToArray();

        var beats = new List<LevelBeat>();
        foreach (var fight in GroupFights())
        {
            var largest = fight.MaxBy(encounter => encounter.HitPoints)!;
            var kind = fight.Any(encounter => encounter.Kind == EncounterKind.Boss) ? BeatKind.Boss
                : fight.Any(encounter => encounter.Kind != EncounterKind.PlacedGroup) ? BeatKind.Ambush
                : BeatKind.Fight;

            beats.Add(Create(kind, largest.Kind == EncounterKind.Ambush ? largest.TriggerPlace ?? largest.Place : largest.Place, fight[0].Route, fight.Sum(encounter => encounter.HitPoints), 0));
        }

        foreach (var landmark in _survey.Landmarks)
        {
            BeatKind? kind = landmark.Kind switch
            {
                LandmarkKind.Breaker or LandmarkKind.Generator or LandmarkKind.DynamiteCharges => BeatKind.Key,
                LandmarkKind.Checkpoint => BeatKind.Checkpoint,
                LandmarkKind.MountedCannon or LandmarkKind.BlackoutTrigger => BeatKind.SetPiece,
                LandmarkKind.DynamiteSite or LandmarkKind.ExitTrigger or LandmarkKind.RouteEnd => BeatKind.Goal,
                _ => null
            };
            if (kind is not null)
            {
                beats.Add(Create(kind.Value, landmark.Place, landmark.Route, 0, 0));
            }
        }

        foreach (var phase in _progression.Phases.Skip(1))
        {
            var first = phase.Places
                .Select(GetPlace)
                .Where(place => place.FirstVisit is not null)
                .MinBy(place => place.FirstVisit);

            if (first is not null)
            {
                beats.Add(Create(BeatKind.Lock, first.Id, first.FirstVisit!.Value, 0, 0));
            }
        }

        foreach (var item in _survey.Items.Where(item => item.Category == ItemCategory.Weapon))
        {
            beats.Add(Create(BeatKind.Weapon, item.Place, item.Route, 0, 1));
        }

        foreach (var pile in _survey.Items.Where(item => item.Category is not (null or ItemCategory.Weapon or ItemCategory.Dynamite)).GroupBy(item => item.Place))
        {
            bool stash = pile.Key >= 1 && GetPlace(pile.Key).Kind == PlaceKind.SecretCloset;
            beats.Add(Create(stash ? BeatKind.Stash : BeatKind.Reward, pile.Key, pile.Min(item => item.Route), 0, pile.Count()));
        }

        return beats
            .Select(beat => beat with { Intensity = (float)fights.Where(fight => Math.Abs(fight.Route - beat.Route) * 2 <= IntensityWindow).Sum(fight => fight.HitPoints) / IntensityWindow })
            .OrderBy(beat => beat.Route)
            .ThenBy(beat => beat.Kind)
            .ToArray();
    }

    /// <summary>
    /// Returns the fights of the level in tour order, grouping the encounters of one phase met within one stretch of the tour and leaving out groups too
    /// small to count.
    /// </summary>
    /// <returns>The fights of the level, each a group of encounters.</returns>
    public IReadOnlyList<IReadOnlyList<LevelEncounter>> GroupFights()
    {
        var fights = _survey.Encounters
            .Where(encounter => encounter.Kind is EncounterKind.Ambush or EncounterKind.PlacedGroup or EncounterKind.Boss && encounter.HitPoints > 0)
            .ToArray();

        int least = (int)(MinFightShare * fights.Sum(encounter => encounter.HitPoints));
        var groups = new List<List<LevelEncounter>>();
        foreach (var encounter in fights.Where(encounter => encounter.HitPoints >= least || encounter.Kind == EncounterKind.Boss).OrderBy(encounter => encounter.Route))
        {
            if (groups.Count > 0 && encounter.Route - groups[^1][0].Route <= FightReach && GetPhase(encounter) == GetPhase(groups[^1][0]))
            {
                groups[^1].Add(encounter);
            }
            else
            {
                groups.Add([encounter]);
            }
        }

        return groups;
    }

    private int GetPhase(LevelEncounter encounter) => _progression.Phases.Count == 0 ? 0
        : _progression.GetPhase(encounter.Kind == EncounterKind.Ambush ? encounter.TriggerPlace ?? encounter.Place : encounter.Place) ?? FindPhaseAt(encounter.Route);

    private (int Start, int End) GetSpan(LevelPhase phase)
    {
        var visits = _survey.Route
            .Where(visit => phase.Places.Contains(visit.Place))
            .ToArray();

        return visits.Length == 0 ? (0, 0) : (visits.Min(visit => visit.Enter), visits.Max(visit => visit.Leave));
    }

    private LevelPlace GetPlace(int id) => _survey.Places[id - 1];

    private LevelBeat Create(BeatKind kind, int place, int route, int hitPoints, int items)
    {
        int i = _progression.GetPhase(place) ?? FindPhaseAt(route);
        var phase = _progression.Phases[i];
        (int start, int end) = _spans[i];
        float position = end > start ? Math.Clamp((route - start) / (float)(end - start), 0, 1) : 0;
        int depth = phase.Path.Contains(place) ? 0 : phase.Branches.Select(branch => branch.Depths.GetValueOrDefault(place)).DefaultIfEmpty(0).Max();
        return new LevelBeat(kind, i, place, route, position, 0, hitPoints, items, depth);
    }

    private int FindPhaseAt(int route)
    {
        int found = 0;
        for (int i = 0; i < _spans.Length; i++)
        {
            if (_spans[i].Start <= route && _spans[i].End > _spans[i].Start)
            {
                found = i;
            }
        }

        return found;
    }
}
