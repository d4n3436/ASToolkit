namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents a straight line fitted by least squares to samples, such as the logarithm of monster hit points by level, with the standard
/// deviation of the samples around it for drawing values near the line.
/// </summary>
/// <param name="Intercept">The value of the line at zero.</param>
/// <param name="Slope">The change of the line per unit.</param>
/// <param name="Spread">The standard deviation of the samples around the line.</param>
/// <param name="Max">The highest value of the samples.</param>
public readonly record struct LinearFit(float Intercept, float Slope, float Spread, float Max = float.PositiveInfinity)
{
    /// <summary>
    /// Returns the value of the line at a point.
    /// </summary>
    /// <param name="x">The point.</param>
    /// <returns>The value of the line at the point.</returns>
    public float Evaluate(float x) => Intercept + Slope * x;
}
