using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ASToolkit.Formats;

/// <summary>
/// Represents one entry of the action stack a placed sprite has in its payload.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 16)]
public readonly struct StackAction
{
    /// <summary>
    /// The action.
    /// </summary>
    [FieldOffset(0)]
    public readonly int Act;

    /// <summary>
    /// The first argument.
    /// </summary>
    [FieldOffset(4)]
    public readonly int Var1;

    /// <summary>
    /// The second argument.
    /// </summary>
    [FieldOffset(8)]
    public readonly int Var2;

    /// <summary>
    /// The third argument.
    /// </summary>
    [FieldOffset(12)]
    public readonly int Var3;

    /// <summary>
    /// Initializes a new instance of the <see cref="StackAction"/> structure.
    /// </summary>
    /// <param name="act">The action.</param>
    /// <param name="var1">The first argument.</param>
    /// <param name="var2">The second argument.</param>
    /// <param name="var3">The third argument.</param>
    public StackAction(int act, int var1, int var2, int var3)
    {
        Act = act;
        Var1 = var1;
        Var2 = var2;
        Var3 = var3;
    }

    /// <summary>
    /// Gets the action code in the low byte of the action.
    /// </summary>
    public ActionCode Code => (ActionCode)(Act & byte.MaxValue);

    /// <summary>
    /// Attempts to read the action stack at the start of a payload.
    /// </summary>
    /// <param name="payload">The payload bytes.</param>
    /// <param name="actions">The actions of the stack, in payload order.</param>
    /// <returns><see langword="true"/> if the payload contains the whole stack; otherwise, <see langword="false"/>.</returns>
    public static bool TryReadStack(ReadOnlySpan<byte> payload, out ReadOnlySpan<StackAction> actions)
    {
        actions = default;
        if (payload.Length < sizeof(int))
        {
            return false;
        }

        int count = MemoryMarshal.Cast<byte, int>(payload[..sizeof(int)])[0];
        if (count < 0 || (long)count * Unsafe.SizeOf<StackAction>() > payload.Length - sizeof(int))
        {
            return false;
        }

        actions = MemoryMarshal.Cast<byte, StackAction>(payload.Slice(sizeof(int), count * Unsafe.SizeOf<StackAction>()));
        return true;
    }
}
