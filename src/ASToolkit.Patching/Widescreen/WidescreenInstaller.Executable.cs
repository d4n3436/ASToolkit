using System.Runtime.InteropServices;

namespace ASToolkit.Patching;

public static partial class WidescreenInstaller
{
    private const int ImageBase = 0x400000;
    private const int WidthsOffset = 0x7f5b0;
    private const int HeightsOffset = 0x7f630;
    private const int DepthsOffset = 0x7f6b0;
    private const int ListBytes = 0x80;
    private const int MaxResolutions = 16;

    private static readonly ExecutableWord[] BorderlessWindow =
    [
        new(0x409de7, 0xef360000, 0xf0000000),
        new(0x409ded, 0x90ca0000, 0x90000000)
    ];

    private static ReadOnlySpan<int> Widths => [640, 800, 1024, 1280, 1280, 1280, 1366, 1440, 1600, 1680, 1920, 2560];

    private static ReadOnlySpan<int> Heights => [480, 600, 768, 720, 800, 1024, 768, 900, 900, 1050, 1080, 1440];

    private static void PatchExecutable(Span<byte> exe)
    {
        if (!IsStock(exe))
        {
            throw new InvalidDataException("AlienShooter.exe is not the unmodified GOG 1.2 executable.");
        }

        WriteList(exe.Slice(WidthsOffset, ListBytes), Widths);
        WriteList(exe.Slice(HeightsOffset, ListBytes), Heights);
        WriteList(exe.Slice(DepthsOffset, ListBytes), [32]);
        foreach (var word in BorderlessWindow)
        {
            MemoryMarshal.AsRef<uint>(exe[(word.Address - ImageBase)..]) = word.Replacement;
        }
    }

    private static bool IsStock(ReadOnlySpan<byte> exe)
    {
        if (exe.Length < DepthsOffset + ListBytes)
        {
            return false;
        }

        ReadOnlySpan<int> widths = [640, 800, 1024];
        if (!MemoryMarshal.Cast<byte, int>(exe.Slice(WidthsOffset, widths.Length * sizeof(int))).SequenceEqual(widths))
        {
            return false;
        }

        foreach (var word in BorderlessWindow)
        {
            if (MemoryMarshal.AsRef<uint>(exe[(word.Address - ImageBase)..]) != word.Original)
            {
                return false;
            }
        }

        return true;
    }

    private static void WriteList(Span<byte> list, ReadOnlySpan<int> values)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Length, MaxResolutions);
        list.Clear();
        values.CopyTo(MemoryMarshal.Cast<byte, int>(list));
    }
}
