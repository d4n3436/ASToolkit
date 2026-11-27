using ASToolkit.Analysis.Levels;
using ASToolkit.Core;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Design;

/// <summary>
/// Represents one measure of a set of levels' design, compared between the original levels and generated ones.
/// </summary>
/// <param name="Group">The part of the design the row measures.</param>
/// <param name="Name">The name of the row.</param>
/// <param name="Measure">The function that measures the row over a set of levels, returning null when none of them has anything to measure.</param>
public sealed record DesignRow(DesignGroup Group, string Name, Func<IReadOnlyList<DesignMeasures>, float?> Measure)
{
    private const float RareFrameShare = 0.05f;
    private const int MinFrameSamples = 5;

    private static readonly KnownObject[] TallFurniture = [KnownObject.Cabinet, KnownObject.Table, KnownObject.Shelves, KnownObject.BigComputer];
    private static readonly KnownObject[] FacedFurniture = [KnownObject.Cabinet, KnownObject.Table, KnownObject.Container, KnownObject.Shelves];

    /// <summary>
    /// Returns the rows of the design measures.
    /// </summary>
    /// <param name="originals">The measures of the original levels, which set the directions that count as rare against a wall.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<DesignRow> GetRows(IReadOnlyList<DesignMeasures> originals)
    {
        var rows = new List<DesignRow>();
        Share(DesignGroup.Decor, "chairs within 60 px of a table", measure => measure.ChairsAtTables);
        Share(DesignGroup.Decor, "tables with a chair within 60 px", measure => measure.TablesWithChairs);
        Share(DesignGroup.Decor, "test tubes within 60 px of a table", measure => measure.TubesOnTables);
        Share(DesignGroup.Decor, "lab equipment within 60 px of a table", measure => measure.LabEquipmentOnTables);
        Share(DesignGroup.Decor, "scattered paper within 60 px of a table", measure => measure.PaperOnTables);
        Share(DesignGroup.Decor, "computers away from walls", measure => measure.ComputersAwayFromWalls);
        Share(DesignGroup.Decor, "basement big computers with a chair within 200 px", measure => measure.BigComputersWithChairs);
        Share(DesignGroup.Decor, "corpses on blood (40 px)", measure => measure.CorpsesOnBlood);
        Share(DesignGroup.Decor, "office and lab decor in passages", measure => measure.OfficeDecorInPassages);
        Share(DesignGroup.Decor, "office and lab decor in storage rooms", measure => measure.OfficeDecorInStorage);
        foreach (var id in TallFurniture)
        {
            Share(DesignGroup.Decor, $"{id} against far walls only", measure => CountWalls(measure, id, sample => sample.FarOnly));
            Share(DesignGroup.Decor, $"{id} against near walls only", measure => CountWalls(measure, id, sample => sample.NearOnly));
        }

        var rare = FindRareFrames(originals);
        foreach (var id in FacedFurniture)
        {
            Share(DesignGroup.Decor, $"{id} in a frame used under 5% against its wall", measure => CountRareFrames(measure, id, rare));
        }

        Share(DesignGroup.Decor, "solid floor pieces within 30 px of a doorway", measure => measure.SolidNearDoorways);
        Share(DesignGroup.Decor, "hittable floor pieces within 30 px of a doorway", measure => measure.HittableNearDoorways);
        Share(DesignGroup.Decor, "monitors within 40 px of a doorway", measure => measure.MonitorsNearDoorways);
        Share(DesignGroup.Decor, "solid or hittable floor pieces standing inside another", measure => measure.PiecesInsideOthers);
        Share(DesignGroup.Decor, "monitors within 25 px of a cabinet or shelves", measure => measure.MonitorsOnTallFurniture);
        Share(DesignGroup.Decor, "monitors standing on a piece", measure => measure.MonitorsOnSupports);
        Share(DesignGroup.Decor, "boxes on shelves, a cabinet or a table", measure => measure.BoxesOnFurniture);
        Share(DesignGroup.Decor, "test tubes, lab equipment and computers standing on a piece", measure => measure.DeskTopsOnSupports);
        Share(DesignGroup.Decor, "shelves with another shelf within 70 px", measure => measure.ShelvesGrouped);
        rows.Add(new DesignRow(DesignGroup.Decor, "longest cabinet run", levels => levels.Count == 0 ? null : levels.Max(measure => measure.LongestCabinetRun)));
        Share(DesignGroup.Decor, "missiles in triplets", measure => measure.MissilesInTriplets);
        Share(DesignGroup.Decor, "pad groups mirrored about their middle", measure => measure.MirroredPads);
        Median(DesignGroup.Decor, "wall inscriptions within 230 px of the cannon, median of levels", measure => measure.CannonStripes);

        Share(DesignGroup.Pickups, "loose money against a wall", measure => measure.MoneyAgainstWalls);
        Share(DesignGroup.Pickups, "loose money in a corner", measure => measure.MoneyInCorners);
        Share(DesignGroup.Pickups, "loose health against a wall", measure => measure.HealthAgainstWalls);
        Share(DesignGroup.Pickups, "loose ammo against a wall", measure => measure.AmmoAgainstWalls);
        Share(DesignGroup.Pickups, "loose armor against a wall", measure => measure.ArmorAgainstWalls);
        Share(DesignGroup.Pickups, "pickup piles of two or more (45 px)", measure => measure.PickupPiles);
        Share(DesignGroup.Pickups, "health placed after a fight", measure => measure.HealthAfterFights);
        Share(DesignGroup.Pickups, "ammo placed before a fight", measure => measure.AmmoBeforeFights);
        Share(DesignGroup.Pickups, "loose money over 200 px of walk off the route", measure => measure.MoneyOffRoute);
        Share(DesignGroup.Pickups, "health in crates", measure => measure.HealthInCrates);
        Share(DesignGroup.Pickups, "ammo in crates", measure => measure.AmmoInCrates);
        Share(DesignGroup.Pickups, "armor in crates", measure => measure.ArmorInCrates);
        Median(DesignGroup.Pickups, "loose pickups per pile (45 px), median of levels", measure => measure.PileSize);
        Share(DesignGroup.Pickups, "loose pickups under a solid or hittable piece", measure => measure.PickupsUnderPieces);

        Median(DesignGroup.Architecture, "room length over width, median of levels", measure => measure.RoomProportion);
        rows.Add(new DesignRow(DesignGroup.Architecture, "levels with repeated room layouts",
            levels => new MeasureShare(levels.Count(measure => measure.RepeatedRooms > 0), levels.Count).Value));
        Median(DesignGroup.Architecture, "basement door-graph cycles, median of levels", measure => measure.Graph?.Cycles);
        Median(DesignGroup.Architecture, "basement wall lines of 3+ cells per 1,000 cells, median of levels", measure => measure.Architecture?.WallLinesPerThousandCells);
        Median(DesignGroup.Architecture, "basement corridor share of the floor, median of levels", measure => measure.Architecture?.CorridorShare);
        Median(DesignGroup.Architecture, "basement outline notches per side, median of levels", measure => measure.Architecture?.NotchesPerSide);
        Median(DesignGroup.Architecture, "basement square rooms, median of levels", measure => measure.Graph?.SquareShare);
        Median(DesignGroup.Architecture, "basement small rooms with no notch, median of levels", measure => measure.Graph?.SmallRectangleShare);
        Median(DesignGroup.Architecture, "basement mid rooms with no notch, median of levels", measure => measure.Graph?.MidRectangleShare);
        Median(DesignGroup.Architecture, "basement large rooms with no notch, median of levels", measure => measure.Graph?.LargeRectangleShare);
        Median(DesignGroup.Architecture, "basement notches open outside, median of levels", measure => measure.Graph?.OutsideNotchShare);
        Median(DesignGroup.Architecture, "basement bare rooms, median of levels", measure => measure.Graph?.BareRooms);

        Median(DesignGroup.Areas, "basement floor share of the bounding box, median of levels", measure => measure.Architecture?.Compactness);
        Median(DesignGroup.Areas, "basement median hall area (px²), median of levels", measure => measure.Architecture?.HallArea);
        Median(DesignGroup.Areas, "basement median room area (px²), median of levels", measure => measure.Architecture?.RoomArea);
        Median(DesignGroup.Areas, "basement median closet and nook area (px²), median of levels", measure => measure.Architecture?.ClosetArea);
        Median(DesignGroup.Areas, "basement main body share of the floor, median of levels", measure => measure.Graph?.MainBodyShare);
        Median(DesignGroup.Areas, "basement largest branch share of the floor, median of levels", measure => measure.Graph?.LargestBranchShare);
        Median(DesignGroup.Areas, "open floor around the cannon (px), median of levels", measure => measure.CannonOpenPixels);
        Median(DesignGroup.Areas, "floor off the tour, median of levels", measure => measure.Signature.OffRouteShare);

        Share(DesignGroup.Progression, "dynamite sites on screen 0.2 of the tour before they are reached", measure => measure.SitesPassedEarly);
        Share(DesignGroup.Progression, "gates whose lock the tour reaches before the key", measure => measure.LocksSeenBeforeKeys);
        Share(DesignGroup.Progression, "locked-door and fence gates with the key in a phase before their lock", measure => measure.KeysBeforeLocks);
        Median(DesignGroup.Progression, "basement hub rooms from the start, median of levels", measure => measure.Graph?.HubHops);
        Median(DesignGroup.Progression, "basement deepest objective in rooms off the main body, median of levels", measure => measure.Graph?.ObjectiveDepths.DefaultIfEmpty(0).Max());
        Median(DesignGroup.Progression, "basement first-section rooms re-entered after the gate, median of levels", measure => measure.Graph?.SectionReentries);
        Median(DesignGroup.Progression, "tour share re-walked, median of levels", measure => measure.Signature.RevisitShare);
        Median(DesignGroup.Progression, "walk from the start to the cannon (px), median of levels", measure => measure.CannonWalk);

        Median(DesignGroup.Beats, "largest fight's position along its phase, median of levels", measure => measure.ClimaxPosition);
        Share(DesignGroup.Beats, "phase climaxes with fewer hit points in the next tenth of the tour", measure => measure.ReliefAfterClimaxes);
        Median(DesignGroup.Beats, "tour gap between fights with 5% of the hit points, median of levels", measure => measure.FightGap);
        Median(DesignGroup.Beats, "basement ambush hit points into rooms the tour has left, median of levels", measure => measure.Graph?.AbandonedAmbushShare);
        Median(DesignGroup.Beats, "fifth of the tour with the most hit points, median of levels", measure => FindPeakFifth(measure.Signature.HitPointsByFifth));
        Share(DesignGroup.Beats, "hit points within 1,200 px of the cannon", measure => measure.CannonHitPoints);

        Median(DesignGroup.Pacing, "first fight, share of the tour, median of levels", measure => measure.Signature.FirstFight);
        Median(DesignGroup.Pacing, "spawned monsters per 1,000 spawned hit points, median of levels", measure => measure.SpawnedPerThousand);
        Median(DesignGroup.Pacing, "largest spawner (monsters), median of levels", measure => measure.LargestSpawner);
        return rows;

        void Share(DesignGroup group, string name, Func<DesignMeasures, MeasureShare> get) =>
            rows.Add(new DesignRow(group, name, levels => levels.Aggregate(default(MeasureShare), (sum, measure) => sum + get(measure)).Value));

        void Median(DesignGroup group, string name, Func<DesignMeasures, float?> get) =>
            rows.Add(new DesignRow(group, name, levels => GetMedian(levels.Select(get).OfType<float>())));
    }

    /// <summary>
    /// Finds the range of the row's value over levels measured one at a time, such as the original levels.
    /// </summary>
    /// <param name="levels">The measures of the levels.</param>
    /// <param name="band">The lowest and highest value of a single level.</param>
    /// <returns><see langword="true"/> if at least one level has a value; otherwise, <see langword="false"/>.</returns>
    public bool TryGetBand(IReadOnlyList<DesignMeasures> levels, out ValueRange<float> band)
    {
        float[] values = levels.Select(level => Measure([level])).OfType<float>().ToArray();
        band = values.Length == 0 ? default : new ValueRange<float>(values.Min(), values.Max());
        return values.Length > 0;
    }

    private static float? GetMedian(IEnumerable<float> values)
    {
        float[] sorted = values.Order().ToArray();
        return sorted.Length == 0 ? null : sorted[sorted.Length / 2];
    }

    private static float? FindPeakFifth(IReadOnlyList<int> fifths) =>
        fifths.Count == 0 || fifths.Sum() == 0 ? null : fifths.Select((hitPoints, index) => (hitPoints, index)).MaxBy(fifth => fifth.hitPoints).index + 1;

    private static MeasureShare CountWalls(DesignMeasures measure, KnownObject id, Func<WallSample, bool> predicate)
    {
        var samples = measure.Walls.Where(sample => sample.Id == id).ToArray();
        return new MeasureShare(samples.Count(predicate), samples.Length);
    }

    private static Dictionary<(KnownObject Id, WallSides Side), HashSet<Angle>> FindRareFrames(IReadOnlyList<DesignMeasures> originals)
    {
        var rare = new Dictionary<(KnownObject, WallSides), HashSet<Angle>>();
        var groups = originals.SelectMany(measure => measure.Walls).Where(sample => sample.Single != WallSides.None).GroupBy(sample => (sample.Id, sample.Single));
        foreach (var group in groups)
        {
            int total = group.Count();
            if (total < MinFrameSamples)
                continue;

            var frames = group.GroupBy(sample => sample.Direction).ToDictionary(frame => frame.Key, frame => frame.Count());
            rare[group.Key] = Enumerable.Range(0, Angle.FullTurn).Select(dir => new Angle((byte)dir)).Where(dir => frames.GetValueOrDefault(dir) < RareFrameShare * total).ToHashSet();
        }

        return rare;
    }

    private static MeasureShare CountRareFrames(DesignMeasures measure, KnownObject id, Dictionary<(KnownObject Id, WallSides Side), HashSet<Angle>> rare)
    {
        var samples = measure.Walls.Where(sample => sample.Id == id && rare.ContainsKey((id, sample.Single))).ToArray();
        return new MeasureShare(samples.Count(sample => rare[(id, sample.Single)].Contains(sample.Direction)), samples.Length);
    }
}
