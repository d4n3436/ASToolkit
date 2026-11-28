using ASToolkit.Analysis.Survey;
using ASToolkit.Generation.Mission;
using ASToolkit.Analysis.Levels;
using ASToolkit.Analysis.Rooms;

namespace ASToolkit.Generation.Layout;

/// <summary>
/// Represents an area of a layout.
/// </summary>
public sealed class PlanRegion
{
    /// <summary>
    /// Gets the region ID, which is the index of the region in the plan.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the role of the region.
    /// </summary>
    public required RegionKind Kind { get; init; }

    /// <summary>
    /// Gets the rectangles the region covers.
    /// </summary>
    public required IReadOnlyList<UnitRect> Rects { get; init; }

    /// <summary>
    /// Gets the units of the region.
    /// </summary>
    public required IReadOnlySet<Cell> Units { get; init; }

    /// <summary>
    /// Gets the index of the station the region belongs to, which for a station is its own.
    /// </summary>
    public required int Station { get; init; }

    /// <summary>
    /// Gets the region this region hangs off, or null for a station.
    /// </summary>
    public int? Host { get; init; }

    /// <summary>
    /// Gets a value indicating whether the region is a hall segment.
    /// </summary>
    public bool IsHall { get; init; }

    /// <summary>
    /// Gets a value indicating whether the region is shaped like a hall or corridor, at least <see cref="LevelPlace.HallRatio"/> times as long as it is wide.
    /// </summary>
    public bool IsLong
    {
        get
        {
            int extentU = Units.Max(unit => unit.U) - Units.Min(unit => unit.U) + 1;
            int extentV = Units.Max(unit => unit.V) - Units.Min(unit => unit.V) + 1;
            return Math.Max(extentU, extentV) >= LevelPlace.HallRatio * Math.Min(extentU, extentV);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the region lies behind the level's gate.
    /// </summary>
    public bool IsGated { get; init; }

    /// <summary>
    /// Gets the mission phase the region first belongs to.
    /// </summary>
    public int Phase { get; init; }

    /// <summary>
    /// Gets the index of the region in the order in which the critical walk first enters regions, or the index of the host for a side room.
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// Gets the mission role of the region's room, or null for a region without one.
    /// </summary>
    public MissionRole? Role { get; init; }

    /// <summary>
    /// Gets the room type drawn for the region, or null for a region that is not a room.
    /// </summary>
    public RoomType? Type { get; init; }
}
