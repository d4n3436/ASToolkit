namespace ASToolkit.Formats;

/// <summary>
/// Provides extension members for <see cref="Angle"/>.
/// </summary>
public static class AngleExtensions
{
    extension(Random rng)
    {
        /// <summary>
        /// Returns a random direction.
        /// </summary>
        /// <returns>The drawn direction.</returns>
        public Angle NextAngle() => new((byte)rng.Next(Angle.FullTurn));
    }
}
