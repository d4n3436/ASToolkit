using System.Drawing;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct Rule(
    Operation Operation, Pick Name = default, Pick Host = default, Pick To = default, Axis Axis = Axis.X, int Number = 0, Rectangle Area = default, Size Min = default, Size Max = default, Size Times = default, Size Via = default,
    RoomType Type = RoomType.Passage, RoomKind Kind = RoomKind.Room, RoomRole Role = RoomRole.None, JoinMark Mark = JoinMark.None, Sides Sides = Sides.Any,
    int Phase = -1, int Odds = 100, int Chance = 0, int Count = 0, int Clear = 0, bool IsLast = false, bool IsSealed = false, bool IsGrown = false, int Depth = 0, bool HasJogs = false);
