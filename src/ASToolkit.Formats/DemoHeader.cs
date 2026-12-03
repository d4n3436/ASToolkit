using System.Runtime.InteropServices;

namespace ASToolkit.Formats;

/// <summary>
/// Represents the header of a demo record.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
public readonly struct DemoHeader
{
    /// <summary>
    /// The seed of the random number generator.
    /// </summary>
    [FieldOffset(0)]
    public readonly int Seed;

    /// <summary>
    /// The starting game time of the level, in milliseconds.
    /// </summary>
    [FieldOffset(4)]
    public readonly int Time;

    /// <summary>
    /// Initializes a new instance of the <see cref="DemoHeader"/> structure.
    /// </summary>
    /// <param name="seed">The seed of the random number generator.</param>
    /// <param name="time">The starting game time of the level, in milliseconds.</param>
    public DemoHeader(int seed, int time)
    {
        Seed = seed;
        Time = time;
    }
}
