using System.Numerics;
using ASToolkit.Engine;

namespace ASToolkit.Analysis.Navigation;

internal sealed class ObstacleWatch
{
    public ObstacleWatch(Sprite sprite, bool isPresent)
    {
        Sprite = sprite;
        Position = sprite.Position;
        IsPresent = isPresent;
    }

    public Sprite Sprite { get; }

    public Vector3 Position { get; set; }

    public bool IsPresent { get; set; }
}
