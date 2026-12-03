using ASToolkit.Formats;

namespace ASToolkit.Generation.Stages;

internal sealed record PlannedFight(int Order, int Room, int HitPoints, IReadOnlyList<IReadOnlyList<KnownObject>> Groups, IReadOnlyList<int> Rooms, FightTrigger? Trigger, int? Closet,
    int Wave = 0, bool IsSkirmish = false);
