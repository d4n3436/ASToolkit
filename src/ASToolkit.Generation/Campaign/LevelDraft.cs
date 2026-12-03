using ASToolkit.Formats;

namespace ASToolkit.Generation.Campaign;

internal sealed class LevelDraft
{
    public int FloorPixels { get; set; }

    public int Rooms { get; set; }

    public float SpawnedShare { get; set; }

    public int SecretClosets { get; set; }

    public int DynamiteSites { get; set; }

    public Dictionary<ItemCategory, int> PickupCounts { get; set; } = [];
}
