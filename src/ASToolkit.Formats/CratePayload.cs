using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ASToolkit.Formats;

/// <summary>
/// Represents the payload of a crate that lists its pickups.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 16)]
public readonly struct CratePayload
{
    /// <summary>
    /// Represents the size in bytes of the payload of an empty crate.
    /// </summary>
    public const int EmptySize = 12;

    /// <summary>
    /// Gets the number of pickups in the item list.
    /// </summary>
    [FieldOffset(4)]
    public readonly int ItemCount;

    /// <summary>
    /// Gets the object ID of the first pickup.
    /// </summary>
    [FieldOffset(8)]
    public readonly KnownObject Item;

    /// <summary>
    /// Initializes a new instance of the <see cref="CratePayload"/> structure.
    /// </summary>
    /// <param name="item">The pickup contained in the crate.</param>
    public CratePayload(KnownObject item)
    {
        ItemCount = 1;
        Item = item;
    }

    /// <summary>
    /// Returns the payload bytes of an empty crate.
    /// </summary>
    /// <returns>The payload bytes.</returns>
    public static byte[] CreateEmpty() => new byte[EmptySize];

    /// <summary>
    /// Returns the payload bytes of a crate containing a pickup.
    /// </summary>
    /// <param name="item">The pickup contained in the crate.</param>
    /// <returns>The payload bytes.</returns>
    public static byte[] Create(KnownObject item)
    {
        var payload = new CratePayload(item);

        return MemoryMarshal.AsBytes(new ReadOnlySpan<CratePayload>(in payload)).ToArray();
    }

    /// <summary>
    /// Returns the object ID of the pickup inside a crate payload.
    /// </summary>
    /// <param name="payload">The payload bytes of the crate.</param>
    /// <returns>The object ID of the pickup, or 0 for an empty crate.</returns>
    public static KnownObject GetItem(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < Unsafe.SizeOf<CratePayload>())
            return 0;

        ref readonly var crate = ref MemoryMarshal.AsRef<CratePayload>(payload);

        return crate.ItemCount == 1 ? crate.Item : 0;
    }
}
