using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct FloorPiece(PointF Point, KnownObject Id, Angle Direction, RectangleF Box);
