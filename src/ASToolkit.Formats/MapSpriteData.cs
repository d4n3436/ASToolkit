namespace ASToolkit.Formats;

/// <summary>
/// Represents the variable data of a map sprite.
/// </summary>
/// <param name="Handle">The sprite's handle.</param>
/// <param name="Payload">The payload.</param>
public readonly record struct MapSpriteData(int Handle, ReadOnlyMemory<byte> Payload);
