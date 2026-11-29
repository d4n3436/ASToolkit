using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Geometry;

internal readonly record struct WallSpot(PointF Offset, float Z, Angle Direction);
