using System.Drawing;
using System.Numerics;

namespace ASToolkit.Core;

/// <summary>
/// Provides extension members for the points and sizes of <see cref="System.Drawing"/>.
/// </summary>
public static class DrawingExtensions
{
    extension(PointF point)
    {
        /// <summary>
        /// Measures the straight-line distance to another point.
        /// </summary>
        /// <param name="other">The other point.</param>
        /// <returns>The distance between the two points.</returns>
        public float DistanceTo(PointF other) => MathF.Sqrt((point.X - other.X) * (point.X - other.X) + (point.Y - other.Y) * (point.Y - other.Y));

        /// <summary>
        /// Deconstructs the point into its coordinates.
        /// </summary>
        /// <param name="x">The x coordinate.</param>
        /// <param name="y">The y coordinate.</param>
        public void Deconstruct(out float x, out float y)
        {
            x = point.X;
            y = point.Y;
        }
    }

    extension(Vector2 point)
    {
        /// <summary>
        /// Measures the distance to a line segment.
        /// </summary>
        /// <param name="from">The start of the segment.</param>
        /// <param name="to">The end of the segment.</param>
        /// <returns>The distance to the nearest point of the segment.</returns>
        public float MeasureDistanceToSegment(Vector2 from, Vector2 to)
        {
            var along = to - from;
            float length = along.LengthSquared();
            float t = length <= 0 ? 0 : Math.Clamp(Vector2.Dot(point - from, along) / length, 0, 1);

            return Vector2.Distance(from + t * along, point);
        }
    }

    extension(Point point)
    {
        /// <summary>
        /// Converts the point to a vector.
        /// </summary>
        /// <returns>The vector with the point's coordinates.</returns>
        public Vector2 ToVector2() => new(point.X, point.Y);

        /// <summary>
        /// Deconstructs the point into its coordinates.
        /// </summary>
        /// <param name="x">The x coordinate.</param>
        /// <param name="y">The y coordinate.</param>
        public void Deconstruct(out int x, out int y)
        {
            x = point.X;
            y = point.Y;
        }
    }

    extension(SizeF size)
    {
        /// <summary>
        /// Deconstructs the size into its width and height.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        public void Deconstruct(out float width, out float height)
        {
            width = size.Width;
            height = size.Height;
        }
    }

    extension(Size size)
    {
        /// <summary>
        /// Gets the center of an area of this size, measured from its top left corner and rounded toward zero.
        /// </summary>
        public Point Center => (Point)(size / 2);

        /// <summary>
        /// Deconstructs the size into its width and height.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        public void Deconstruct(out int width, out int height)
        {
            width = size.Width;
            height = size.Height;
        }
    }
}
