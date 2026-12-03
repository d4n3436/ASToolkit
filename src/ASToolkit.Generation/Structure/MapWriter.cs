using System.Drawing;
using System.Numerics;
using ASToolkit.Formats;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Structure;

internal sealed class MapWriter
{
    private const int MapVersion = 12;
    private const int MapTick = 1999;
    private const float LightLength = 0.025f;
    private const float MapMargin = 300;

    private readonly ArmyTable _armies;
    private readonly HashSet<PlacedSpriteKey> _placed = [];
    private int _handle = 0x10000000;

    public MapWriter(ArmyTable armies)
    {
        _armies = armies;
    }

    public static ReadOnlyMemory<byte> MonsterPayload { get; } = SpawnerProgram.Empty.ToPayload();

    public List<MergedMapSprite> Sprites { get; } = [];

    private static ReadOnlySpan<byte> PlayerStartPayload => [0, 0, 0, 0, 2, 0, 0, 0, 5, 1, 0, 0, 5, 1, 0, 0, 0, 0, 0, 0];

    public int Add(KnownObject id, Vector2 position, float z = 0, Angle direction = default, bool isUnique = true, ReadOnlyMemory<byte> payload = default, Army? army = null)
    {
        if (!_placed.Add(new PlacedSpriteKey(id, (long)MathF.Round(position.X), (long)MathF.Round(position.Y), (long)MathF.Round(z))) && isUnique)
        {
            return -1;
        }

        _handle += 0x10;
        Sprites.Add(new MergedMapSprite(_handle, id, new Vector3(position, z), direction, army ?? _armies.GetArmy(id), !payload.IsEmpty ? payload.ToArray() : id == KnownObject.PlayerLegs ? PlayerStartPayload.ToArray() : new byte[8]));
        return Sprites.Count - 1;
    }

    public MapResourceBuilder ToMap(Vector2 scroll, Gamma ambient)
    {
        float maxX = Sprites.Max(sprite => sprite.Position.X);
        float maxY = Sprites.Max(sprite => sprite.Position.Y);
        return new MapResourceBuilder
        {
            Sprites = Sprites,
            Size = new SizeF(MathF.Ceiling((maxX + MapMargin) / 100) * 100, MathF.Ceiling((maxY + MapMargin) / 100) * 100),
            Scroll = scroll,
            Graphics = new MapGraphics(MapEnvironment.None, ambient, Angle.East, LightLength),
            Version = MapVersion,
            Tick = MapTick
        };
    }
}
