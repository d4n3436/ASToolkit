namespace ASToolkit.Core;

/// <summary>
/// Provides extension members for <see cref="Random"/>.
/// </summary>
public static class RandomExtensions
{
    extension(Random rng)
    {
        /// <summary>
        /// Returns an integer drawn uniformly from an inclusive range.
        /// </summary>
        /// <param name="range">The range, with both bounds included.</param>
        /// <returns>The drawn integer.</returns>
        public int NextInclusive(ValueRange<int> range) => rng.Next(range.Min, range.Max + 1);

        /// <summary>
        /// Draws an entry with a chance proportional to its weight.
        /// </summary>
        /// <param name="weights">The weights of the entries.</param>
        /// <returns>The index of the drawn entry, or -1 if <paramref name="weights"/> is empty.</returns>
        public int NextWeighted(ReadOnlySpan<float> weights)
        {
            double total = 0;
            foreach (float weight in weights)
            {
                total += weight;
            }

            float roll = rng.NextSingle() * (float)total;
            for (int i = 0; i < weights.Length - 1; i++)
            {
                roll -= weights[i];

                if (roll < 0)
                    return i;
            }

            return weights.Length - 1;
        }

        /// <summary>
        /// Draws a key of a dictionary with a chance proportional to its weight.
        /// </summary>
        /// <typeparam name="T">The type of the keys.</typeparam>
        /// <param name="weights">The weights of the keys.</param>
        /// <returns>The drawn key.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="weights"/> is empty.</exception>
        public T NextWeighted<T>(Dictionary<T, float> weights) where T : notnull
        {
            double total = 0;
            foreach (float weight in weights.Values)
            {
                total += weight;
            }

            float roll = rng.NextSingle() * (float)total;
            int index = 0;
            foreach (var pair in weights)
            {
                if (index == weights.Count - 1)
                    return pair.Key;

                roll -= pair.Value;
                if (roll < 0)
                    return pair.Key;

                index++;
            }

            throw new ArgumentOutOfRangeException(nameof(weights), "There are no weights to draw from.");
        }

        /// <summary>
        /// Returns a draw from the standard normal distribution.
        /// </summary>
        /// <returns>The drawn value.</returns>
        public float NextNormal() => MathF.Sqrt(-2 * MathF.Log(1 - rng.NextSingle())) * MathF.Cos(2 * MathF.PI * rng.NextSingle());

        /// <summary>
        /// Returns a draw from the gamma distribution of a shape and unit scale.
        /// </summary>
        /// <param name="shape">The shape of the distribution.</param>
        /// <returns>The drawn value.</returns>
        public float NextGamma(float shape)
        {
            if (shape < 1)
            {
                return rng.NextGamma(shape + 1) * MathF.Pow(1 - rng.NextSingle(), 1 / shape);
            }

            float d = shape - 1f / 3, c = 1 / MathF.Sqrt(9 * d);
            while (true)
            {
                float x = rng.NextNormal(), v = MathF.Pow(1 + c * x, 3);
                if (v > 0 && MathF.Log(1 - rng.NextSingle()) < x * x / 2 + d - d * v + d * MathF.Log(v))
                {
                    return d * v;
                }
            }
        }
    }
}
