using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Furnishing;

internal sealed record FurnishedRoom(int Id, IReadOnlyList<Point> Cells, IReadOnlySet<Point> Floor, RoomType? Type, bool IsHall, bool IsLong, bool IsDressed);
