using System.Drawing;

using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct WallLine(WallSides Face, Point[] Cells);
