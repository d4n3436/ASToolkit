using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using ASToolkit.Formats;

namespace ASToolkit.Patching;

public static partial class RandomAddOnInstaller
{
    /// <summary>
    /// Represents the button number tested by the script.
    /// </summary>
    public const int ButtonNumber = 5;

    private const int Directions = 10;
    private const float Pitch = 26;
    private const int ElementSize = 28;
    private const float BottomLimit = 470;
    private const int HandleStep = 0x100;
    private const float LabelMaxOffsetX = 5;
    private const float LabelMaxOffsetY = 3;

    private static byte[] PatchMenu(ReadOnlyMemory<byte> original, string labelKey)
    {
        int version = new MenuResource(original).Header.Version;
        var file = ResContainerBuilder.Parse(original);
        var records = file.GetChunk("SPR ").Records;
        var buttons = new List<int>();
        int template = -1;
        for (int recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            if (records[recordIndex].Length <= ElementSize || GetSprite(records[recordIndex]).Id != KnownObject.MenuButton)
            {
                continue;
            }

            buttons.Add(recordIndex);
            int number = GetSprite(records[recordIndex]).Direction.GetDirectionIndex(Directions);
            if (number == ButtonNumber)
            {
                throw new InvalidDataException($"The menu already has button {ButtonNumber}.");
            }

            if (number is 3 or 4 && (template < 0 || GetSprite(records[recordIndex]).Position.Y > GetSprite(records[template]).Position.Y))
            {
                template = recordIndex;
            }
        }

        if (template < 0)
        {
            throw new InvalidDataException("The menu does not have an add-on button to copy.");
        }

        int labelIndex = FindLabel(records, records[template], version);
        float templateY = GetSprite(records[template]).Position.Y;
        float newY = templateY + Pitch;
        int handle = records.Where(record => record.Length >= ElementSize).Max(record => GetSprite(record).Handle) + HandleStep;

        byte[] button = (byte[])records[template].Clone();
        var copied = GetSprite(button);
        MemoryMarshal.AsRef<OldMapSprite>(button) = new(handle, copied.Id, WithY(copied.Position, newY), GetFirstDirection(ButtonNumber), copied.Army);
        byte[] label = ReplaceText(records[labelIndex], version, labelKey);
        var labelSprite = GetSprite(label);
        MemoryMarshal.AsRef<OldMapSprite>(label) = new(handle + HandleStep, labelSprite.Id, WithY(labelSprite.Position, labelSprite.Position.Y + Pitch), labelSprite.Direction, labelSprite.Army);

        float previous = newY;
        foreach (int below in buttons.Where(index => GetSprite(records[index]).Position.Y > templateY).OrderBy(index => GetSprite(records[index]).Position.Y).ToArray())
        {
            float shift = Math.Max(0, previous + Pitch - GetSprite(records[below]).Position.Y);
            MoveSprite(records[FindLabel(records, records[below], version)], shift);
            MoveSprite(records[below], shift);
            previous = GetSprite(records[below]).Position.Y;
        }

        if (previous > BottomLimit)
        {
            throw new InvalidDataException($"The new button would push the menu to y {previous}, past the limit of {BottomLimit}.");
        }

        records.Insert(Math.Max(template, labelIndex) + 1, button);
        records.Insert(Math.Max(template, labelIndex) + 2, label);
        return file.Build();
    }

    private static OldMapSprite GetSprite(ReadOnlySpan<byte> record) => MemoryMarshal.AsRef<OldMapSprite>(record);

    private static Vector3 WithY(Vector3 position, float y) => new(position.X, y, position.Z);

    private static Angle GetFirstDirection(int number) => new((byte)((number * Angle.FullTurn + Directions - 1) / Directions));

    private static void MoveSprite(Span<byte> record, float shift)
    {
        var sprite = GetSprite(record);
        MemoryMarshal.AsRef<OldMapSprite>(record) = new(sprite.Handle, sprite.Id, WithY(sprite.Position, sprite.Position.Y + shift), sprite.Direction, sprite.Army);
    }

    private static int FindLabel(List<byte[]> records, ReadOnlyMemory<byte> button, int version)
    {
        var center = GetSprite(button.Span).Position;
        int best = -1;
        float distance = float.MaxValue;
        for (int recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            if (records[recordIndex].Length <= ElementSize)
            {
                continue;
            }

            var sprite = GetSprite(records[recordIndex]);
            if (sprite.Id != KnownObject.LargeFont || new MenuElement(records[recordIndex], version).Text.IsEmpty
                || Math.Abs(sprite.Position.X - center.X) > LabelMaxOffsetX)
            {
                continue;
            }

            float gap = Math.Abs(sprite.Position.Y - center.Y);
            if (gap <= LabelMaxOffsetY && gap < distance)
            {
                (best, distance) = (recordIndex, gap);
            }
        }

        return best >= 0 ? best : throw new InvalidDataException("Could not find a label for a menu button.");
    }

    private static byte[] ReplaceText(ReadOnlyMemory<byte> label, int version, string key)
    {
        int textStart = label.Length - new MenuElement(label, version).Text.Length - 1;
        byte[] result = new byte[textStart + key.Length + 1];
        label.Span[..textStart].CopyTo(result);
        Encoding.ASCII.GetBytes(key, result.AsSpan(textStart));
        return result;
    }
}
