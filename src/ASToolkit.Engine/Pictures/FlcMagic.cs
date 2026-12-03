namespace ASToolkit.Engine;

/// <summary>
/// Specifies the file type field of an FLC animation file header.
/// </summary>
public enum FlcMagic : ushort
{
    /// <summary>
    /// The file is an FLI animation, whose speed is counted in 1/70 seconds and whose first frame follows the header.
    /// </summary>
    Fli = 0xaf11,

    /// <summary>
    /// The file is an FLC animation, with its speed in milliseconds and the offset of its first frame.
    /// </summary>
    Flc = 0xaf12
}
