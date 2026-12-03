using System.Drawing;
using System.Numerics;

namespace ASToolkit.Analysis.Navigation;

internal sealed class PlannedObjective
{
    public required ObjectiveKind Kind { get; init; }

    public required int Cell { get; init; }

    public required Vector2 Position { get; init; }

    public float Reach { get; set; }

    public List<PointF> Points { get; init; } = [];

    public PlannedObjective? Need { get; init; }

    public int Hit { get; set; } = -1;

    public int Stand { get; set; } = -1;
}
