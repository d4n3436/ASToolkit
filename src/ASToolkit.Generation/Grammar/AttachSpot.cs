using System.Drawing;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct AttachSpot(int Host, Rectangle Rect, Rectangle Neck, int Touching, Rectangle BreakerSpace);
