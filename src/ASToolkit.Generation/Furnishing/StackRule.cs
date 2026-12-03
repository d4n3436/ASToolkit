using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record StackRule(float Share, Dictionary<PieceFamily, float> On, float Z, PointF[] Offsets);
