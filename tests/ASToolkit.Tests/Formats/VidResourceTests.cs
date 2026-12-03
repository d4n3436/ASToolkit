using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ASToolkit.Formats;
using Xunit;

namespace ASToolkit.Tests.Formats;

public class VidResourceTests
{
    private const VidType DataRequired = VidType.Runs8Bit | VidType.CurrentVersion;
    private const VidType RunLengthOptional = VidType.Blended | VidType.ZBuffer | VidType.Palette;

    [Fact]
    public void GetFrame_PalettedCadr_SplitsRunsAtRowEndsAndOffsetsByTheRegion()
    {
        byte[] stream = [1, 2, 1, 2, 0, 3, 3, 4, 5, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(10, 10), BuildRecord(new Size(4, 3), new Point(2, 1), stream)));

        Assert.Equal(
            [(3, 1, 1), (4, 1, 2), (5, 1, 3), (2, 2, 4), (3, 2, 5)],
            ReadColors(sprite.GetFrame(0)).Select(pixel => (pixel.X, pixel.Y, (int)pixel.Color)).ToArray());
    }

    [Fact]
    public void GetFrame_CadrWithMesh_SkipsTheIndexesAndVertices()
    {
        byte[] stream = [0, 2, 7, 8, 0, 0];
        byte[] record = BuildRecord(new Size(2, 1), new Point(0, 0), stream, indexCount: 6, vertexCount: 4);
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(4, 4), record));

        Assert.Equal([(0, 0, 7), (1, 0, 8)], ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrWithFrameVector_ReadsTheHeaderAfterTheVector()
    {
        byte[] record = new byte[12].Concat(BuildRecord(new Size(2, 1), new Point(1, 2), [0, 2, 7, 8, 0, 0])).ToArray();
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette | VidType.FrameVector, VidPixelFormat.P8, new Size(4, 4), record));

        Assert.Equal([(1, 2, 7), (2, 2, 8)], ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrameVector_CadrWithFrameVector_ReadsTheVectorOfTheFrameAnAliasRepeats()
    {
        byte[] vector = MemoryMarshal.AsBytes([new Vector3(1.5f, -2f, 58f)]).ToArray();
        byte[] record = vector.Concat(BuildRecord(new Size(2, 1), new Point(1, 2), [0, 2, 7, 8, 0, 0])).ToArray();
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette | VidType.FrameVector, VidPixelFormat.P8, new Size(4, 4), record, [0, 0, 0, 0]));

        Assert.Equal(new Vector3(1.5f, -2f, 58f), sprite.GetFrameVector(1));
    }

    [Fact]
    public void GetFrameVector_CadrWithoutFrameVector_ReturnsZero()
    {
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(4, 4), BuildRecord(new Size(2, 1), new Point(1, 2), [0, 2, 7, 8, 0, 0])));

        Assert.Equal(Vector3.Zero, sprite.GetFrameVector(0));
    }

    [Fact]
    public void GetFrame_CadrWithBytesAfterTheTerminator_IgnoresThem()
    {
        byte[] stream = [0, 1, 9, 0, 0, 1, 2, 3, 4, 5];
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(4, 4), BuildRecord(new Size(1, 1), new Point(0, 0), stream)));

        Assert.Equal([(0, 0, 9)], ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrRegionPastTheCanvas_ClipsColumnsAndRows()
    {
        byte[] stream = [0, 4, 1, 2, 3, 4, 0, 4, 5, 6, 7, 8, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(3, 1), BuildRecord(new Size(4, 2), new Point(1, 0), stream)));

        Assert.Equal([(1, 0, 1), (2, 0, 2)], ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrWithDepth_ReadsTheDepthAfterTheColor()
    {
        byte[] stream = [0, 2, 5, 0x34, 0x12, 6, 0x78, 0x56, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette | VidType.ZBuffer, VidPixelFormat.P8, new Size(4, 4), BuildRecord(new Size(2, 1), new Point(0, 0), stream)));

        Assert.Equal([(0, 0, 0x1234), (1, 0, 0x5678)], ReadDepths(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrWithExtraByteAndDepth_ReadsTheDepthLast()
    {
        byte[] stream = [0, 1, 5, 0xAA, 0x34, 0x12, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette | VidType.ZBuffer | VidType.Material, VidPixelFormat.P8, new Size(4, 4), BuildRecord(new Size(1, 1), new Point(0, 0), stream)));

        Assert.Equal([(0, 0, 0x1234)], ReadDepths(sprite.GetFrame(0)));
        Assert.Equal([(0, 0, 5)], ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrAlias_ReturnsThePixelsOfTheEarlierFrame()
    {
        byte[] pixels = BuildRecord(new Size(2, 1), new Point(1, 1), [0, 2, 7, 8, 0, 0]);
        var sprite = new VidResource(BuildSprite(VidType.Surface | VidType.Palette, VidPixelFormat.P8, new Size(4, 4), pixels, [0, 0, 0, 0]));

        Assert.Equal([(1, 1, 7), (2, 1, 8)], ReadColors(sprite.GetFrame(1)));
    }

    [Fact]
    public void GetFrame_CadrWithR5G6B5Format_ReadsSixteenBitColors()
    {
        byte[] stream = [0, 2, 0x00, 0xF8, 0xE0, 0x07, 2, 1, 0x1F, 0x00, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface, VidPixelFormat.R5G6B5, new Size(4, 4), BuildRecord(new Size(3, 2), new Point(0, 0), stream)));

        Assert.Equal(VidPixelFormat.R5G6B5, sprite.Format);
        Assert.Equal(2, sprite.GetFrame(0).PixelSize);
        Assert.Equal(
            [(0, 0, 0xF800), (1, 0, 0x07E0), (1, 1, 0x001F)],
            ReadColors(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_CadrWithA8R8G8B8Format_ReadsThirtyTwoBitColors()
    {
        byte[] stream = [0, 1, 0x00, 0x00, 0xF8, 0xFF, 0, 1, 0xFF, 0xFF, 0xFF, 0x80, 0, 0];
        var sprite = new VidResource(BuildSprite(VidType.Surface, VidPixelFormat.A8R8G8B8, new Size(4, 4), BuildRecord(new Size(1, 2), new Point(0, 0), stream)));

        Assert.Equal(4, sprite.GetFrame(0).PixelSize);
        Assert.Equal(
            [(0, 0, 0xFFF80000u), (0, 1, 0x80FFFFFFu)],
            ReadColors32(sprite.GetFrame(0)));
    }

    [Fact]
    public void GetFrame_GameSprites_KeepEveryPixelInsideTheCanvas()
    {
        string folder = TestGameFolder.RequireFolder();
        int frames = 0;
        foreach (string path in Directory.EnumerateFiles(folder, "*.vid", SearchOption.AllDirectories))
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (!bytes.AsSpan().StartsWith("RES "u8))
            {
                continue;
            }

            var sprite = new VidResource(bytes);
            var flagBase = sprite.Type & ~RunLengthOptional;
            if (flagBase != DataRequired && flagBase != VidType.Surface)
            {
                continue;
            }

            Assert.Equal(sprite.HasPalette ? 1024 : 0, sprite.Palette.Length);
            for (int i = 0; i < sprite.FrameCount; i++)
            {
                var frame = sprite.GetFrame(i);
                int lastRow = frame.Area.Y - 1;
                foreach (var run in frame)
                {
                    Assert.True(run is { Count: > 0, Position.X: >= 0 } && run.Position.X + run.Count <= sprite.Size.Width, $"{path} frame {i} x {run.Position.X} count {run.Count}");
                    Assert.True(run.Position.Y >= lastRow && run.Position.Y >= frame.Area.Y && run.Position.Y < frame.Area.Y + frame.Area.Height, $"{path} frame {i} row {run.Position.Y}");
                    lastRow = run.Position.Y;
                }

                frames++;
            }
        }

        Assert.True(frames > 0);
    }

    private static IEnumerable<(int X, int Y, VidRun Run, int Index)> EnumeratePixels(VidFrame frame)
    {
        foreach (var run in frame)
        {
            for (int i = 0; i < run.Count; i++)
            {
                yield return (run.Position.X + i, run.Position.Y, run, i);
            }
        }
    }

    private static List<(int X, int Y, ushort Color)> ReadColors(VidFrame frame) => EnumeratePixels(frame).Select(pixel => (pixel.X, pixel.Y, pixel.Run.GetColor(pixel.Index))).ToList();

    private static List<(int X, int Y, uint Color)> ReadColors32(VidFrame frame) => EnumeratePixels(frame).Select(pixel => (pixel.X, pixel.Y, pixel.Run.GetColor32(pixel.Index))).ToList();

    private static List<(int X, int Y, short Depth)> ReadDepths(VidFrame frame) => EnumeratePixels(frame).Select(pixel => (pixel.X, pixel.Y, pixel.Run.GetDepth(pixel.Index))).ToList();

    private static byte[] BuildRecord(Size size, Point origin, byte[] stream, short indexCount = 0, short vertexCount = 0)
    {
        byte[] record = new byte[12 + 2 * indexCount + 4 * vertexCount + stream.Length];
        Write(record, 0, indexCount);
        Write(record, 2, vertexCount);
        Write(record, 4, (short)size.Width);
        Write(record, 6, (short)size.Height);
        Write(record, 8, (short)origin.X);
        Write(record, 10, (short)origin.Y);
        stream.CopyTo(record, 12 + 2 * indexCount + 4 * vertexCount);
        return record;
    }

    private static byte[] BuildSprite(VidType flags, VidPixelFormat format, Size canvas, params byte[][] cadrRecords)
    {
        bool paletted = flags.HasFlag(VidType.Palette);
        byte[] headRecord = new byte[14];
        Write(headRecord, 0x00, flags);
        Write(headRecord, 0x04, (short)cadrRecords.Length);
        Write(headRecord, 0x06, (short)canvas.Width);
        Write(headRecord, 0x08, (short)canvas.Height);
        Write(headRecord, 0x0A, format);

        var buffer = new List<byte>(8);
        buffer.AddRange("RES\0"u8);
        buffer.AddRange(new byte[4]);
        buffer.AddRange("VID\0"u8);
        AddChunk(buffer, "HEAD"u8, SingleRecordBody(headRecord));
        if (paletted)
        {
            byte[] palette = new byte[1040];
            byte[] pal = new byte[8 + palette.Length];
            Write(pal, 0x04, palette.Length);
            AddChunk(buffer, "PAL "u8, pal);
        }

        AddChunk(buffer, "CADR"u8, RecordBody(cadrRecords));
        Write(buffer, 4, buffer.Count - 8);
        return buffer.ToArray();
    }

    private static byte[] SingleRecordBody(byte[] record) => RecordBody([record]);

    private static byte[] RecordBody(byte[][] records)
    {
        var body = new List<byte>();
        body.AddRange(new byte[12]);
        Write(body, 0x00, 0x80000000u);
        Write(body, 0x08, records.Length);
        foreach (byte[] record in records)
        {
            body.AddRange(new byte[4]);
            Write(body, body.Count - 4, record.Length);
            body.AddRange(record);
        }

        return body.ToArray();
    }

    private static void AddChunk(List<byte> buffer, ReadOnlySpan<byte> tag, byte[] body)
    {
        buffer.AddRange(tag);
        buffer.AddRange(new byte[4]);
        int sizeOffset = buffer.Count - 4;
        buffer.AddRange(body);
        Write(buffer, sizeOffset, body.Length);
    }

    private static void Write<T>(byte[] data, int offset, T value) where T : unmanaged =>
        MemoryMarshal.AsRef<T>(data.AsSpan(offset)) = value;

    private static void Write<T>(List<byte> buffer, int offset, T value) where T : unmanaged
    {
        Span<byte> bytes = stackalloc byte[Unsafe.SizeOf<T>()];
        MemoryMarshal.AsRef<T>(bytes) = value;
        for (int i = 0; i < bytes.Length; i++)
        {
            buffer[offset + i] = bytes[i];
        }
    }
}
