namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a line of a level quantity over the level number with a term for levels of the concrete set.
/// </summary>
/// <param name="Intercept">The value of the line before the first level.</param>
/// <param name="Slope">The change of the line per level.</param>
/// <param name="ConcreteTerm">The shift of the line on levels of the concrete set.</param>
/// <param name="Spread">The standard deviation of the levels around the line.</param>
public readonly record struct WallSetLine(float Intercept, float Slope, float ConcreteTerm, float Spread)
{
    /// <summary>
    /// Returns the value given by the line to a level.
    /// </summary>
    /// <param name="level">The level number.</param>
    /// <param name="isConcrete">Whether the level uses the concrete set.</param>
    /// <returns>The value of the line for the level.</returns>
    public float GetValueAt(int level, bool isConcrete) => Intercept + Slope * level + (isConcrete ? ConcreteTerm : 0);
}
