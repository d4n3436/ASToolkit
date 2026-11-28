using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Survey;

namespace ASToolkit.Analysis.Reference;

/// <summary>
/// Represents the fight parameters fitted to a style's original levels.
/// </summary>
public sealed record EncounterModel
{
    private const float DefaultSpacing = 20;
    private const int DefaultSpawnerSize = 10;
    private const float DefaultLeadShare = 0.63f;
    private const float DefaultGeneratorsPerSite = 1;
    private const float DefaultGeneratorsPerRoom = 1;
    private const float DefaultClimaxShare = 0.4f;
    private const float DefaultFightsPerScreen = 1;
    private const float DefaultSpawnerSpacing = 120;
    private const float DefaultSpawnerReach = 3000;
    private const float LowQuantile = 0.1f;
    private const float HighQuantile = 0.9f;
    private const float DefaultClimaxPosition = 0.3f;
    private const float DefaultStandingDensity = 0.0003f;
    private const int SizeBands = 3;
    private const float DefaultAreaExponent = 1;

    /// <summary>
    /// Represents the size of the screen the fight measures are taken on, in pixels.
    /// </summary>
    public static readonly SizeF Screen = new(1280, 720);

    /// <summary>
    /// Gets the median spacing of the monsters of a standing group, in pixels.
    /// </summary>
    public required FittedValue<float> Spacing { get; init; }

    /// <summary>
    /// Gets the standing monsters per px² of the original levels' rooms and halls by wall set, empty ones included, in ascending order.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, IReadOnlyList<IReadOnlyList<float>>> PlaceCrowds { get; init; }

    /// <summary>
    /// Gets the power of a room's floor that its fights' hit points grow with.
    /// </summary>
    public required FittedValue<float> AreaExponent { get; init; }

    /// <summary>
    /// Gets the counts of monsters the spawners of the original ambushes release, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<int>> SpawnerSizes { get; init; }

    /// <summary>
    /// Gets the ambushes released from spawn closets per regular room of a basement level.
    /// </summary>
    public required FittedValue<float> ClosetsPerRoom { get; init; }

    /// <summary>
    /// Gets the endless generators per dynamite site by wall set.
    /// </summary>
    public required IReadOnlyDictionary<WallSet, FittedValue<float>> GeneratorsPerSite { get; init; }

    /// <summary>
    /// Gets the fence generators of a room that holds any.
    /// </summary>
    public required FittedValue<float> GeneratorsPerRoom { get; init; }

    /// <summary>
    /// Gets the fights a level holds per screen of its floor.
    /// </summary>
    public required FittedValue<float> FightsPerScreen { get; init; }

    /// <summary>
    /// Gets the minimum distance in pixels between two spawners of one fight.
    /// </summary>
    public required FittedValue<float> SpawnerSpacing { get; init; }

    /// <summary>
    /// Gets the maximum distance in pixels from a spawner to its trigger.
    /// </summary>
    public required FittedValue<float> SpawnerReach { get; init; }

    /// <summary>
    /// Gets the median share of a phase's hit points that its largest fight holds.
    /// </summary>
    public required FittedValue<float> ClimaxShare { get; init; }

    /// <summary>
    /// Gets the positions of the original phases' largest fights along their phases, from 0 at the entrance to 1 at the end, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<float>> ClimaxPositions { get; init; }

    /// <summary>
    /// Gets the number of encounters each fight of the original levels holds, in ascending order.
    /// </summary>
    public required FittedValue<IReadOnlyList<int>> EncountersPerFight { get; init; }

    /// <summary>
    /// Gets the median share of a fight's hit points that its largest encounter holds, over the fights of more than one encounter.
    /// </summary>
    public required FittedValue<float> LeadShare { get; init; }

    /// <summary>
    /// Gets the standing encounters too small to count as fights that a level holds per screen of its floor.
    /// </summary>
    public required FittedValue<float> SkirmishesPerScreen { get; init; }

    /// <summary>
    /// Gets the median share of a level's hit points that its encounters too small to count as fights hold.
    /// </summary>
    public required FittedValue<float> SkirmishShare { get; init; }

    /// <summary>
    /// Fits the model to the original levels.
    /// </summary>
    /// <param name="levels">The original levels of the style.</param>
    /// <param name="allLevels">The original levels of every style, which measures with too few samples in <paramref name="levels"/> back off to.</param>
    /// <returns>The fitted model.</returns>
    public static EncounterModel Fit(IReadOnlyList<ReferenceLevel> levels, IReadOnlyList<ReferenceLevel> allLevels)
    {
        var encounters = levels.SelectMany(level => level.Survey.Encounters).ToArray();
        float[] spacings = encounters.Where(encounter => encounter is { Kind: EncounterKind.PlacedGroup, Count: > 1 }).Select(encounter => (float)encounter.Spacing).ToArray();
        int[] sizes = encounters.Where(encounter => encounter.Kind == EncounterKind.Ambush).Select(encounter => Math.Max(1, encounter.Count / Math.Max(1, encounter.Spawners))).Order().ToArray();
        var basement = levels.Where(level => level.Survey.WallSet == WallSet.Basement).ToArray();
        int closets = basement.Sum(level => level.Survey.Encounters.Count(encounter => encounter is { Kind: EncounterKind.Ambush, Source: SpawnSource.SpawnCloset }));
        var beats = levels.Select(level => new BeatMeasurer(level.Survey, new ProgressionMeasurer(level.Survey).Measure())).ToArray();
        var climaxes = beats.SelectMany(GetClimaxes).ToArray();
        var grouped = beats.SelectMany(measurer => measurer.GroupFights()).ToArray();
        int fights = grouped.Length;
        int[] perFight = grouped.Select(fight => fight.Count).Order().ToArray();
        var skirmishes = levels.Select(GetSkirmishes).ToArray();
        float[] leads = grouped
            .Where(fight => fight.Count > 1 && fight.Sum(encounter => encounter.HitPoints) > 0)
            .Select(fight => fight.Max(encounter => encounter.HitPoints) / (float)fight.Sum(encounter => encounter.HitPoints))
            .ToArray();
        
        float screens = levels.Sum(level => level.Survey.Places.Sum(place => place.AreaPixels)) / (Screen.Width * Screen.Height);
        var spawners = levels.SelectMany(GetSpawners).ToArray();
        float[] gaps = spawners.Where(spawner => spawner.Spacing is not null).Select(spawner => spawner.Spacing!.Value).ToArray();
        float[] reaches = spawners.Select(spawner => spawner.Reach).ToArray();
        var generators = Rate(levels.Sum(CountGenerators), levels.Sum(CountSites), DefaultGeneratorsPerSite);
        var fenceGenerators = levels.SelectMany(level => level.Survey.Landmarks.Where(landmark => landmark.Kind == LandmarkKind.Generator)).ToArray();
        return new EncounterModel
        {
            Spacing = Median(spacings, DefaultSpacing),
            PlaceCrowds = FitPlaceCrowds(levels, allLevels),
            AreaExponent = FitAreaExponent(levels),
            SpawnerSizes = sizes.Length < LinearFit.MinSamples ? new FittedValue<IReadOnlyList<int>>([DefaultSpawnerSize], sizes.Length, IsBackedOff: true) : new FittedValue<IReadOnlyList<int>>(sizes, sizes.Length, IsBackedOff: false),
            ClosetsPerRoom = Rate(closets, basement.Sum(level => level.Atlas.CountRegularRooms()), 0),
            GeneratorsPerSite = levels
                .GroupBy(level => level.Survey.WallSet)
                .ToDictionary(group => group.Key, group => Rate(group.Sum(CountGenerators), group.Sum(CountSites), generators.Value)),
            GeneratorsPerRoom = Rate(fenceGenerators.Length, levels.Sum(level => level.Survey.Landmarks.Where(landmark => landmark.Kind == LandmarkKind.Generator).Select(landmark => landmark.Place).Distinct().Count()), DefaultGeneratorsPerRoom),
            FightsPerScreen = levels.Count < LinearFit.MinSamples ? new FittedValue<float>(DefaultFightsPerScreen, levels.Count, IsBackedOff: true) : new FittedValue<float>(fights / screens, levels.Count, IsBackedOff: false),
            SpawnerSpacing = Quantile(gaps, LowQuantile, DefaultSpawnerSpacing),
            SpawnerReach = Quantile(reaches, HighQuantile, DefaultSpawnerReach),
            ClimaxShare = Median(climaxes.Select(climax => climax.Share).ToArray(), DefaultClimaxShare),
            EncountersPerFight = perFight.Length < LinearFit.MinSamples ? new FittedValue<IReadOnlyList<int>>([1], perFight.Length, IsBackedOff: true)
                : new FittedValue<IReadOnlyList<int>>(perFight, perFight.Length, IsBackedOff: false),
            LeadShare = Median(leads, DefaultLeadShare),
            SkirmishesPerScreen = levels.Count < LinearFit.MinSamples ? new FittedValue<float>(0, levels.Count, IsBackedOff: true)
                : new FittedValue<float>(skirmishes.Sum(level => level.Count) / screens, levels.Count, IsBackedOff: false),
            SkirmishShare = Median(skirmishes.Select(level => level.Share).ToArray(), 0),
            ClimaxPositions = climaxes.Length < LinearFit.MinSamples ? new FittedValue<IReadOnlyList<float>>([DefaultClimaxPosition], climaxes.Length, IsBackedOff: true)
                : new FittedValue<IReadOnlyList<float>>(climaxes.Select(climax => climax.Position).Order().ToArray(), climaxes.Length, IsBackedOff: false)
        };
    }

    private static FittedValue<float> FitAreaExponent(IReadOnlyList<ReferenceLevel> levels)
    {
        var centered = levels
            .SelectMany(level =>
            {
                var rooms = level.Survey.Places
                    .Select(place => (Area: MathF.Log(place.AreaPixels), HitPoints: level.Survey.Encounters
                        .Where(encounter => encounter.Place == place.Id && encounter.Kind is EncounterKind.PlacedGroup or EncounterKind.Ambush)
                        .Sum(encounter => encounter.HitPoints)))
                    .Where(room => room.HitPoints > 0)
                    .Select(room => new Vector2(room.Area, MathF.Log(room.HitPoints)))
                    .ToArray();

                var mean = rooms.Length == 0 ? Vector2.Zero : rooms.Aggregate(Vector2.Zero, (sum, room) => sum + room) / rooms.Length;
                return rooms.Select(room => room - mean);
            })
            .ToArray();

        float spread = centered.Sum(room => room.X * room.X);
        return centered.Length < LinearFit.MinSamples || spread == 0
            ? new FittedValue<float>(DefaultAreaExponent, centered.Length, IsBackedOff: true)
            : new FittedValue<float>(centered.Sum(room => room.X * room.Y) / spread, centered.Length, IsBackedOff: false);
    }

    private static (int Count, float Share) GetSkirmishes(ReferenceLevel level)
    {
        var fights = level.Survey.Encounters.Where(encounter => encounter.Kind is EncounterKind.Ambush or EncounterKind.PlacedGroup or EncounterKind.Boss && encounter.HitPoints > 0).ToArray();
        int total = fights.Sum(encounter => encounter.HitPoints);
        var small = fights.Where(encounter => encounter.Kind == EncounterKind.PlacedGroup && encounter.HitPoints < BeatMeasurer.MinFightShare * total).ToArray();
        return (small.Length, total == 0 ? 0 : small.Sum(encounter => encounter.HitPoints) / (float)total);
    }

    private static IEnumerable<(float Share, float Position)> GetClimaxes(BeatMeasurer measurer) =>
        measurer.Measure()
            .Where(beat => beat.Kind is BeatKind.Fight or BeatKind.Ambush or BeatKind.Boss && beat.HitPoints > 0)
            .GroupBy(beat => beat.Phase)
            .Where(phase => phase.Count() >= 2)
            .Select(phase => (phase.Max(beat => beat.HitPoints) / (float)phase.Sum(beat => beat.HitPoints), phase.MaxBy(beat => beat.HitPoints).Position));

    private static IEnumerable<(float? Spacing, float Reach)> GetSpawners(ReferenceLevel level)
    {
        var spawners = level.Map.Sprites
            .Where(sprite => sprite.Id == KnownObject.Spawner)
            .Select(sprite => (Point: new PointF(sprite.Position.X, sprite.Position.Y), SpawnerProgram.Parse(sprite.Payload)?.Trigger))
            .Where(spawner => spawner.Trigger is not null)
            .ToArray();

        foreach (var spawner in spawners)
        {
            var mates = spawners.Where(other => other.Trigger == spawner.Trigger && other.Point != spawner.Point).ToArray();
            yield return (mates.Length == 0 ? null : mates.Min(other => GetDistance(other.Point, spawner.Point)), GetDistance(spawner.Point, spawner.Trigger!.Value.Center));
        }
    }

    private static float GetDistance(PointF first, PointF second) => MathF.Sqrt((first.X - second.X) * (first.X - second.X) + (first.Y - second.Y) * (first.Y - second.Y));

    /// <summary>
    /// Returns the standing monsters per px² of the original places of one class, empty ones included, in ascending order.
    /// </summary>
    /// <param name="wallSet">The wall set of the level.</param>
    /// <param name="isHall">Whether the place is a hall or corridor rather than a room.</param>
    /// <param name="areaPixels">The floor of the place in px².</param>
    /// <returns>The densities.</returns>
    public IReadOnlyList<float> GetStandingDensities(WallSet wallSet, bool isHall, float areaPixels) =>
        (PlaceCrowds.TryGetValue(wallSet, out var crowds) ? crowds : PlaceCrowds.Values.First())[GetClass(isHall, areaPixels)];

    private static int GetClass(bool isHall, float areaPixels) =>
        (isHall ? SizeBands : 0) + (areaPixels < LevelPlace.MidAreaPixels ? 0 : areaPixels < LevelPlace.LargeAreaPixels ? 1 : 2);

    private static IReadOnlyDictionary<WallSet, IReadOnlyList<IReadOnlyList<float>>> FitPlaceCrowds(IReadOnlyList<ReferenceLevel> levels, IReadOnlyList<ReferenceLevel> allLevels)
    {
        var own = GetPlaceCrowds(levels);
        var all = GetPlaceCrowds(allLevels);
        return own
            .Select(place => place.WallSet)
            .Distinct()
            .ToDictionary(wallSet => wallSet, wallSet => (IReadOnlyList<IReadOnlyList<float>>)Enumerable.Range(0, 2 * SizeBands)
                .Select(index =>
                {
                    float[][] tiers = [GetDensities(own, wallSet, index), GetDensities(all, wallSet, index), GetDensities(all, null, index)];
                    return (IReadOnlyList<float>)(tiers.FirstOrDefault(densities => densities.Length >= LinearFit.MinSamples) ?? [DefaultStandingDensity]);
                })
                .ToArray());

        static float[] GetDensities((WallSet WallSet, int Class, float Density)[] places, WallSet? wallSet, int index) => places
            .Where(place => (wallSet is null || place.WallSet == wallSet) && place.Class == index)
            .Select(place => place.Density)
            .Order()
            .ToArray();
    }

    private static (WallSet WallSet, int Class, float Density)[] GetPlaceCrowds(IReadOnlyList<ReferenceLevel> levels) => levels
        .SelectMany(level => level.Survey.Places
            .Where(place => place.Kind is not (PlaceKind.SecretCloset or PlaceKind.SpawnCloset))
            .Select(place => (level.Survey.WallSet, GetClass(place.Kind is PlaceKind.Hall or PlaceKind.Corridor, place.AreaPixels),
                level.Survey.Encounters.Where(encounter => encounter.Place == place.Id && encounter.Kind == EncounterKind.PlacedGroup).Sum(encounter => encounter.Count) / (float)place.AreaPixels)))
        .ToArray();

    private static FittedValue<float> Quantile(float[] samples, float quantile, float parent)
    {
        if (samples.Length < LinearFit.MinSamples)
        {
            return new FittedValue<float>(parent, samples.Length, IsBackedOff: true);
        }

        Array.Sort(samples);
        return new FittedValue<float>(samples[(int)(quantile * (samples.Length - 1))], samples.Length, IsBackedOff: false);
    }

    private static int CountGenerators(ReferenceLevel level) =>
        level.Survey.Encounters.Where(encounter => encounter.Kind == EncounterKind.EndlessGenerators).Sum(encounter => encounter.Count);

    private static int CountSites(ReferenceLevel level) => level.Survey.Landmarks.Count(landmark => landmark.Kind == LandmarkKind.DynamiteSite);

    private static FittedValue<float> Median(float[] samples, float parent)
    {
        if (samples.Length < LinearFit.MinSamples)
        {
            return new FittedValue<float>(parent, samples.Length, IsBackedOff: true);
        }

        Array.Sort(samples);
        return new FittedValue<float>(samples[samples.Length / 2], samples.Length, IsBackedOff: false);
    }

    private static FittedValue<float> Rate(int count, int per, float parent) =>
        per < LinearFit.MinSamples ? new FittedValue<float>(parent, per, IsBackedOff: true) : new FittedValue<float>(count / (float)per, per, IsBackedOff: false);
}
