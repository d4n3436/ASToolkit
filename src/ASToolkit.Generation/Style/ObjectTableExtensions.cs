using ASToolkit.Formats;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Provides extension members for <see cref="ObjectTable"/> that classify how objects block the player.
/// </summary>
public static class ObjectTableExtensions
{
    extension(ObjectTable objects)
    {
        /// <summary>
        /// Returns how an object blocks the player, walk-through for an object that isn't in the table.
        /// </summary>
        /// <param name="id">The object ID.</param>
        /// <returns>How the object blocks the player.</returns>
        public BlockingClass GetBlocking(KnownObject id)
        {
            if (!objects.Contains(id))
            {
                return BlockingClass.WalkThrough;
            }

            ref readonly var gameObject = ref objects[id];
            return gameObject.IsSolid ? BlockingClass.Solid : gameObject.IsHittable ? BlockingClass.Hittable : BlockingClass.WalkThrough;
        }
    }
}
