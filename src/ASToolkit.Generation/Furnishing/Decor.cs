using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct Decor(KnownObject Id, PointF Point, float Z, Angle Direction, ReadOnlyMemory<byte> Payload);
