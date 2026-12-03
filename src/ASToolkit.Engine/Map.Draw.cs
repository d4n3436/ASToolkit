using System.Drawing;
using ASToolkit.Formats;

namespace ASToolkit.Engine;

public partial class Map
{
    private const float LayerHalf = 0.5f;
    private const int CullWidthMask = unchecked((int)0xfffff800);
    private const int CullHeightMask = unchecked((int)0xfffffc00);
    private static readonly Size CullHalfSize = new(0x400, 0x200);

    /// <summary>
    /// Draws the sprites of one layer, with the sprites of the cursor's link chain that belong to the layer drawn last.
    /// </summary>
    /// <param name="screen">The screen, or <see langword="null"/> to draw nothing.</param>
    /// <param name="layer">The layer, from ground to cursor.</param>
    [EngineRoutine(0x0040f7f0)]
    public void DrawLayer(Screen? screen, ObjectLayer layer)
    {
        if (screen is null)
            return;

        if (layer is ObjectLayer.Ground or ObjectLayer.Region)
        {
            for (var sprite = FirstDrawingSprite((int)layer, out int index); sprite is not null; sprite = NextDrawingSprite((int)layer, ref index))
            {
                if (!sprite.IsInvisible && (!IsDrawingSkipped || sprite.IsDrawnWhenSkipped))
                {
                    DrawSprite(screen, sprite);
                }
            }
        }
        else
        {
            var center = new Point((int)(screen.Size.Width * LayerHalf + Shift.X), (int)(screen.Size.Height * LayerHalf + Shift.Y));

            for (var sprite = FirstDrawingSprite((int)layer, out int index); sprite is not null; sprite = NextDrawingSprite((int)layer, ref index))
            {
                if (sprite.IsInvisible || IsDrawingSkipped && !sprite.IsDrawnWhenSkipped)
                    continue;

                var point = new Point((int)sprite.Position.X, (int)(sprite.Position.Y - sprite.Position.Z));
                bool isNear = ((point.X - center.X + CullHalfSize.Width) & CullWidthMask) == 0 && ((point.Y - center.Y + CullHalfSize.Height) & CullHeightMask) == 0;

                if (isNear || (int)sprite.Position.Y - center.Y >= CullHalfSize.Height)
                {
                    DrawSprite(screen, sprite);
                }
            }
        }

        if (!Mouse!.IsHardwareCursor && !Mouse.Vid.Properties.HasFlag(ObjectProperties.AlwaysTop))
        {
            DrawCursorChain(screen, layer);
        }
    }

    /// <summary>
    /// Draws the cursor and the sprites of its link chain, all of them or those of one layer.
    /// </summary>
    /// <param name="screen">The screen.</param>
    /// <param name="layer">The layer whose chain sprites are drawn, or null to draw the whole chain.</param>
    public void DrawCursorChain(Screen screen, ObjectLayer? layer)
    {
        DrawChainSprite(screen, Mouse!, layer);

        foreach (var link in Mouse!.EnumerateLinks())
        {
            DrawChainSprite(screen, link, layer);
        }
    }

    private void DrawChainSprite(Screen screen, Sprite sprite, ObjectLayer? layer)
    {
        if ((layer is null || sprite.Vid.Layer == layer) && !sprite.IsInvisible && (!IsDrawingSkipped || sprite.IsDrawnWhenSkipped))
        {
            DrawSprite(screen, sprite);
        }
    }

    private void DrawSprite(Screen screen, Sprite sprite) => sprite.Draw(screen);
}
