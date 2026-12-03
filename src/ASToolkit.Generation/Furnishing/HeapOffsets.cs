using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record HeapOffsets(PieceFamily From, PieceFamily To, PointF[] Offsets);
