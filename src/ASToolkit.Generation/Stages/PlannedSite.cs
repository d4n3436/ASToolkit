using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Stages;

internal readonly record struct PlannedSite(Room Room, int[] Fallbacks);
