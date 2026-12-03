using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using ASToolkit.Engine.IO;

namespace ASToolkit.Engine;

/// <summary>
/// Represents the pixels of the current frame of a picture file.
/// </summary>
public class PictureImage : IDisposable
{
    /// <summary>
    /// Represents the number of bits in a byte.
    /// </summary>
    protected const int BitsPerByte = 8;

    /// <summary>
    /// Represents the playback speed of a picture if its file doesn't specify one.
    /// </summary>
    protected const int DefaultSpeed = 0x47;

    private const int FirstDigitScanOffset = 2;
    private const int MaxNumberLength = 11;
    private const int StackNameLength = 256;
    private const int PaletteSize = 256;

    private readonly uint[] _palette = new uint[PaletteSize];
    private byte[] _pixels = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PictureImage"/> class without pixels.
    /// </summary>
    /// <param name="fileSystem">The file system the picture files are in.</param>
    public PictureImage(IGameFileSystem fileSystem)
        : this(fileSystem, null)
    {
    }

    [EngineRoutine(0x00426dd0)]
    internal PictureImage(IGameFileSystem fileSystem, MyError? error)
    {
        FileSystem = fileSystem;
        Error = error;
        Name = string.Empty;
        Speed = DefaultSpeed;
    }

    [EngineRoutine(0x00426e50)]
    internal PictureImage(IGameFileSystem fileSystem, MyError? error, Size size, int bytesPerPixel)
        : this(fileSystem, error)
    {
        Resize(size, bytesPerPixel);
    }

    /// <summary>
    /// Gets the path of the first picture file, in lower case.
    /// </summary>
    public string Name { get; internal set; }

    /// <summary>
    /// Gets or sets the number of frames.
    /// </summary>
    public int FrameCount { get; set; }

    /// <summary>
    /// Gets or sets the index of the current frame.
    /// </summary>
    public int FrameIndex { get; set; }

    /// <summary>
    /// Gets the playback speed of the picture, used when it's converted to a sprite file.
    /// </summary>
    public int Speed { get; protected set; }

    /// <summary>
    /// Gets the size of the picture, in pixels.
    /// </summary>
    public Size Size { get; private set; }

    /// <summary>
    /// Gets the number of bytes of a pixel, from 1 for palette indexes to 4 for colors with an alpha channel.
    /// </summary>
    public int BytesPerPixel { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the picture has pixels.
    /// </summary>
    public bool HasPixels => _pixels.Length != 0;

    /// <summary>
    /// Gets the pixels row by row from the top, or an empty span if the picture doesn't have any.
    /// </summary>
    public Span<byte> Pixels => _pixels;

    /// <summary>
    /// Gets the palette of a picture with palette indexes, packed as red, green and blue.
    /// </summary>
    public Span<uint> Palette => _palette;

    internal MyError? Error { get; }

    /// <summary>
    /// Gets the file system the picture files are read from and written to.
    /// </summary>
    protected IGameFileSystem FileSystem { get; }

    /// <summary>
    /// Gets or sets the open picture file.
    /// </summary>
    protected Stream? Input { get; set; }

    /// <summary>
    /// Gets or sets the offset of the pixels in the open picture file.
    /// </summary>
    protected int DataOffset { get; set; }

    /// <summary>
    /// Releases the pixels and closes the picture file.
    /// </summary>
    [EngineRoutine(0x00426e10)]
    public void Dispose()
    {
        Reset();
        Name = string.Empty;
    }

    /// <summary>
    /// Sets the dimensions of the picture and clears its pixels.
    /// </summary>
    /// <param name="size">The size, in pixels.</param>
    /// <param name="bytesPerPixel">The number of bytes of a pixel.</param>
    [EngineRoutine(0x00426eb0)]
    public void Resize(Size size, int bytesPerPixel)
    {
        Size = size;
        BytesPerPixel = bytesPerPixel;
        int count = size.Height * bytesPerPixel * size.Width;
        if ((long)size.Height * bytesPerPixel * size.Width > Array.MaxLength)
        {
            _pixels = [];
            Report(LogError.Memory, "picture buffer"u8, count);
        }
        else
        {
            _pixels = new byte[count];
        }
    }

    /// <summary>
    /// Releases the pixels, closes the picture file and resets the dimensions.
    /// </summary>
    [EngineRoutine(0x00426f50)]
    public void Reset()
    {
        _pixels = [];
        CloseFile();
        FrameCount = 0;
        Size = Size.Empty;
    }

    /// <summary>
    /// Writes an area of the picture to a TGA file, as 24-bit colors or as 32-bit colors when the picture has four bytes per pixel.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="area">The area to write, where a width or height of -1 means the rest of the picture.</param>
    [EngineRoutine(0x00426f90)]
    public void SaveTga(string path, Rectangle area)
    {
        if (!HasPixels)
        {
            Report(LogError.Text, "SaveTGA-not picture"u8);
            return;
        }

        if (area.Height == -1)
        {
            area.Height = Size.Height;
        }

        if (area.Width == -1)
        {
            area.Width = Size.Width;
        }

        if (area.X + area.Width > Size.Width || area.Y + area.Height > Size.Height)
        {
            Report(LogError.Invalid, "size in SaveTGA"u8);
            return;
        }

        var file = path.Length == 0 ? null : FileSystem.OpenWrite(path, false);
        if (file is null)
        {
            Report(LogError.Open, Encoding.ASCII.GetBytes(path));
            return;
        }

        using (file)
        {
            const byte trueColorBits = 24;
            const byte tgaDescriptor = 1;
            const int trueColorMask = 0xffffff;
            const int trueColorPixelSize = 3;

            var header = new TgaHeader(TgaImageType.TrueColor, area.Size, BytesPerPixel == sizeof(uint) ? (byte)(BytesPerPixel * BitsPerByte) : trueColorBits, tgaDescriptor);
            file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<TgaHeader>(in header)));

            for (int y = area.Y + area.Height - 1; y >= area.Y; y--)
            {
                for (int x = area.X; x < area.X + area.Width; x++)
                {
                    uint pixel = GetColor(new Point(x, y));
                    if (BytesPerPixel == sizeof(uint))
                    {
                        file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<uint>(in pixel)));
                    }
                    else
                    {
                        pixel &= trueColorMask;
                        file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<uint>(in pixel))[..trueColorPixelSize]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Gets the raw value of a pixel.
    /// </summary>
    /// <param name="point">The point of the pixel.</param>
    /// <returns>The palette index, 16-bit color, 24-bit color or 32-bit color, or zero outside of the picture.</returns>
    [EngineRoutine(0x004271b0)]
    public uint GetPixel(Point point)
    {
        if (!HasPixels || !Contains(point))
            return 0;

        int offset = (point.Y * Size.Width + point.X) * BytesPerPixel;
        return BytesPerPixel switch
        {
            1 => Pixels[offset],
            2 => MemoryMarshal.AsRef<ushort>(Pixels[offset..]),
            3 => MemoryMarshal.AsRef<Pixel24>(Pixels[offset..]).Value,
            4 => MemoryMarshal.AsRef<uint>(Pixels[offset..]),
            _ => 0
        };
    }

    /// <summary>
    /// Sets the raw value of a pixel.
    /// </summary>
    /// <param name="point">The point of the pixel.</param>
    /// <param name="value">The palette index, 16-bit color, 24-bit color or 32-bit color.</param>
    [EngineRoutine(0x00427250)]
    public void SetPixel(Point point, uint value)
    {
        if (!HasPixels || !Contains(point))
            return;

        int offset = (point.Y * Size.Width + point.X) * BytesPerPixel;
        switch (BytesPerPixel)
        {
            case 1:
                Pixels[offset] = (byte)value;
                break;
            case 2:
                MemoryMarshal.AsRef<ushort>(Pixels[offset..]) = (ushort)value;
                break;
            case 3:
                Pixels[offset] = (byte)value;
                Pixels[offset + 1] = (byte)(value >> 8);
                Pixels[offset + 2] = (byte)(value >> 16);
                break;
            case 4:
                MemoryMarshal.AsRef<uint>(Pixels[offset..]) = value;
                break;
        }
    }

    /// <summary>
    /// Sets a pixel from a color, converted to the picture's pixel format.
    /// </summary>
    /// <param name="point">The point of the pixel.</param>
    /// <param name="color">The color packed as alpha, red, green and blue.</param>
    [EngineRoutine(0x00427330)]
    public void SetColor(Point point, uint color)
    {
        if (!HasPixels || !Contains(point))
            return;

        int offset = (point.Y * Size.Width + point.X) * BytesPerPixel;
        switch (BytesPerPixel)
        {
            case 1:
                Pixels[offset] = (byte)color;
                break;
            case 2:
                MemoryMarshal.AsRef<ushort>(Pixels[offset..]) = (ushort)(color >> 9 & 0x7c00 | color >> 6 & 0x3e0 | color >> 3 & 0x1f);
                break;
            case 3:
                Pixels[offset] = (byte)color;
                Pixels[offset + 1] = (byte)(color >> 8);
                Pixels[offset + 2] = (byte)(color >> 16);
                break;
            case 4:
                MemoryMarshal.AsRef<uint>(Pixels[offset..]) = color;
                break;
        }
    }

    /// <summary>
    /// Gets the color of a pixel.
    /// </summary>
    /// <param name="point">The point of the pixel.</param>
    /// <returns>The color packed as alpha, red, green and blue, or opaque black for a pixel outside of the picture.</returns>
    [EngineRoutine(0x00427440)]
    public uint GetColor(Point point)
    {
        if (!HasPixels || !Contains(point))
            return 0xff000000;

        uint pixel = GetPixel(point);
        return BytesPerPixel switch
        {
            1 => _palette[pixel],
            2 => ((((pixel & 0xffffff80 | 0xffff8000) << 3 | pixel & 0x3fc) << 3) | pixel & 0x1f) << 3,
            3 or 4 => pixel,
            _ => 0xff000000
        };
    }

    /// <summary>
    /// Determines whether a point is inside the picture.
    /// </summary>
    /// <param name="point">The point, in pixels from the top left corner.</param>
    /// <returns><see langword="true"/> if the point is inside the picture; otherwise, <see langword="false"/>.</returns>
    public bool Contains(Point point) => point.X >= 0 && point.Y >= 0 && point.X < Size.Width && point.Y < Size.Height;

    /// <summary>
    /// Goes back to the first frame.
    /// </summary>
    [EngineRoutine(0x004275b0)]
    public virtual void Rewind()
    {
        if (!HasPixels)
            return;

        Input?.Seek(DataOffset, SeekOrigin.Begin);
        FrameIndex = -1;
        Advance();
    }

    /// <summary>
    /// Goes to the next frame, and back to the first frame after the last one.
    /// </summary>
    [EngineRoutine(0x004275f0)]
    public virtual void Advance()
    {
        if (FrameCount == 0)
            return;

        FrameIndex++;
        if (FrameIndex >= FrameCount)
        {
            Rewind();
        }
    }

    /// <summary>
    /// Opens the picture file.
    /// </summary>
    /// <param name="name">The path of the picture file.</param>
    /// <returns><see langword="true"/> if the picture file was opened; otherwise, <see langword="false"/>.</returns>
    [EngineRoutine(0x00427610)]
    public virtual bool Load(string name)
    {
        Reset();
        if (name.Length == 0)
        {
            Report(LogError.Invalid, "filename"u8);
            return false;
        }

        byte[] lower = Encoding.ASCII.GetBytes(name);
        CRuntime.ToLowerInPlace(lower);
        Name = Encoding.ASCII.GetString(lower);
        Input = OpenFile(name);
        if (Input is null)
        {
            Report(LogError.Open);
            return false;
        }

        return true;
    }

    internal void Report(LogError code, ReadOnlySpan<byte> text = default, int value = 0) => Error?.Error($"PICTURE '{Name}'", code, value, text);

    /// <summary>
    /// Returns the path of the file of a frame, made from the path of the first file with its number replaced.
    /// </summary>
    /// <param name="name">The path of the first file.</param>
    /// <param name="index">The index of the frame.</param>
    /// <returns>The path of the file, or an empty string if the path doesn't have a number.</returns>
    [EngineRoutine(0x004070a0)]
    protected static string GetFrameName(string name, int index)
    {
        if (index == 0)
            return name;

        int last = name.Length - FirstDigitScanOffset;
        while (last >= 0 && !IsDigit(name[last]))
        {
            last--;
        }

        if (last < 0)
            return string.Empty;

        int first = last;
        while (first - 1 >= 0 && IsDigit(name[first - 1]))
        {
            first--;
        }

        if (first - 1 >= 0 && name[first - 1] == '-')
        {
            first--;
        }

        int width = last - first + 1;
        int value = 0;
        bool isNegative = name[first] == '-';
        for (int position = isNegative ? first + 1 : first; position < name.Length && char.IsAsciiDigit(name[position]); position++)
        {
            value = unchecked(value * 10 + (name[position] - '0'));
        }

        value = unchecked((isNegative ? -value : value) + index);
        Span<char> number = stackalloc char[Math.Max(width, MaxNumberLength)];
        value.TryFormat(number, out int numberLength);
        var digits = number[..numberLength];
        bool isMinus = digits[0] == '-';
        if (isMinus)
        {
            digits = digits[1..];
        }

        var buffer = name.Length <= StackNameLength ? stackalloc char[StackNameLength] : new char[name.Length];
        buffer = buffer[..name.Length];
        name.CopyTo(buffer);
        int zeros = Math.Max(width - digits.Length - (isMinus ? 1 : 0), 0);
        for (int position = 0; position < width; position++)
        {
            char character;
            if (isMinus && position == 0)
            {
                character = '-';
            }
            else
            {
                int digit = position - (isMinus ? 1 : 0) - zeros;
                character = digit < 0 ? '0' : digit < digits.Length ? digits[digit] : '\0';
            }

            buffer[first + position] = character;
        }

        int end = buffer.IndexOf('\0');
        return new string(end < 0 ? buffer : buffer[..end]);
    }

    /// <summary>
    /// Closes the open picture file.
    /// </summary>
    protected void CloseFile()
    {
        Input?.Dispose();
        Input = null;
    }

    /// <summary>
    /// Opens a picture file for reading.
    /// </summary>
    /// <param name="name">The path of the picture file, relative to the game folder.</param>
    /// <returns>The open file, or <see langword="null"/> if the file doesn't exist.</returns>
    protected Stream? OpenFile(string name)
    {
        if (!FileSystem.TryRead(name, out var data))
            return null;

        return MemoryMarshal.TryGetArray(data, out var segment) ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, false) : new MemoryStream(data.ToArray(), false);
    }

    /// <summary>
    /// Determines whether a picture file exists.
    /// </summary>
    /// <param name="name">The path of the picture file, relative to the game folder.</param>
    /// <returns><see langword="true"/> if the file exists; otherwise, <see langword="false"/>.</returns>
    protected bool Exists(string name) => FileSystem.Exists(name);

    private protected static bool IsDigit(char character) => character <= byte.MaxValue && CRuntime.IsDigit((byte)character);
}
