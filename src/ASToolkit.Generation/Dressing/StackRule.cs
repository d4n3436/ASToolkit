using System.Drawing;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Dressing;

internal sealed record StackRule(float Share, Dictionary<PieceFamily, float> On, float Z, PointF[] Offsets);
