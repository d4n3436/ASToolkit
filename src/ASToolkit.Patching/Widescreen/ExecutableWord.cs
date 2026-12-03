namespace ASToolkit.Patching;

/// <summary>
/// Represents a 32-bit word of the executable and the value it is replaced with.
/// </summary>
/// <param name="Address">The virtual address of the word.</param>
/// <param name="Original">The value of the word in the unmodified executable.</param>
/// <param name="Replacement">The value to write.</param>
public readonly record struct ExecutableWord(int Address, uint Original, uint Replacement);
