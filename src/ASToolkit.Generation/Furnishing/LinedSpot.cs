using System.Drawing;
using ASToolkit.Formats;

using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct LinedSpot(PointF Point, Angle Direction, float Weight, Point Cell, WallSides Faces, float Along);
