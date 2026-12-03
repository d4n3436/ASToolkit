using ASToolkit.Formats;

namespace ASToolkit.Generation.Stages;

internal sealed record LevelBudget(int TargetHitPoints, Dictionary<KnownObject, int> Items, int DynamiteSites, int EndlessGenerators);
