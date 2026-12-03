using System.Drawing;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct WallRun(bool IsFlipped, int Line, int Shift, Point Span);
