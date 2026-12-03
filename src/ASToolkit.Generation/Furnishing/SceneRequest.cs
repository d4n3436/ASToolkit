using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal readonly record struct SceneRequest(int Room, KnownObject Anchor, Vector2? At, Angle Direction, int[] Fallbacks);
