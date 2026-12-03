using System.Drawing;

namespace ASToolkit.Generation.Exterior;

internal readonly record struct PlacedScene(ScenePiece[] Pieces, PointF Anchor);
