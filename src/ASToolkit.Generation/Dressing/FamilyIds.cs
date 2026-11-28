using ASToolkit.Formats;

namespace ASToolkit.Generation.Dressing;

internal sealed record FamilyIds(Dictionary<KnownObject, float> Ids, float MixShare, float MinorityShare);
