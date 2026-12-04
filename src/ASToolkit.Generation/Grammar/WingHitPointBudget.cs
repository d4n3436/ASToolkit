using System.Drawing;
using ASToolkit.Formats;
using ASToolkit.Generation.Stages;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct WingHitPointBudget(EncounterModel Encounters, WallSet WallSet, float UnitPixels, int StrongestHitPoints, float HitPointsPerUnit)
{
    public float MeasureRoomHitPoints(Rectangle bounds, int area)
    {
        float pixels = area * UnitPixels;
        bool isLong = Math.Max(bounds.Width, bounds.Height) >= Flow.LongAspect * Math.Min(bounds.Width, bounds.Height);
        return (int)(pixels * Encounters.GetStandingDensities(WallSet, isLong, pixels)[^1]) * StrongestHitPoints;
    }
}
