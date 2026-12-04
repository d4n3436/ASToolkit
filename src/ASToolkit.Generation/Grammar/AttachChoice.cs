using System.Drawing;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct AttachChoice(double Key, int Host, Rectangle At, int Side, Size Size, int Gap, int Offset);
