using ASToolkit.Formats;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Stages;

internal sealed record PlannedFight(int Order, int Room, int HitPoints, IReadOnlyList<IReadOnlyList<KnownObject>> Groups, IReadOnlyList<int> Rooms, FightTrigger? Trigger, Door? ClosetDoor, bool IsSkirmish = false);
