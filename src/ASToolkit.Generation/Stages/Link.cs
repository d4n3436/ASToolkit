using System.Numerics;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Stages;

internal sealed record Link(int Id, int From, int To, Door Door, bool IsChoke, Vector2 Point, int Radius, int Cover);
