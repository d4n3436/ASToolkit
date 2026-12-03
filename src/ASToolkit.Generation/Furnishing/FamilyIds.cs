using ASToolkit.Formats;

namespace ASToolkit.Generation.Furnishing;

internal sealed record FamilyIds(Dictionary<KnownObject, float> Ids, float MixShare, float MinorityShare);
