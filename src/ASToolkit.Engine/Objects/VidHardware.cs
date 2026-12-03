using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using ASToolkit.Core;
using ASToolkit.Engine.IO;
using ASToolkit.Formats;

namespace ASToolkit.Engine;

/// <summary>
/// Represents the shared data and frames of an object ID whose sprites are drawn from textures, loaded either from the surfaces of a sprite file or from the prerendered ground that built terrain sprites are drawn into.
/// </summary>
public sealed class VidHardware : Vid
{
    /// <summary>
    /// Represents the name of the built hardware ground's object ID.
    /// </summary>
    public const string GroundName = "Self Created Hardware Prerendered Ground ";

    /// <summary>
    /// Represents the sprite file flags of the built hardware ground.
    /// </summary>
    public const VidType GroundType = VidType.Runs8Bit | VidType.ZBuffer | VidType.Hardware | VidType.FrameVector;

    private const int TileSize = 256;
    private const ushort EmptyDepth = 0x400;
    private const int DepthBias = 0x400;
    private const float DepthUnit = 0.00012207031f;
    private const float DepthBase = 0.015625f;
    private const float FrontDepth = 0.9999999f;
    private const int WaveTimeShift = 3;
    private const int WaveTableMask = 0xff;
    private const VidType BlendedRuns = VidType.Blended | VidType.Runs8Bit;
    private const int PaletteBytes = 0x300;
    private const int StreamBufferSize = 0x20008;
    private const int LowBlueBits = 3;
    private const int BlueMask = 0x1f;
    private const int HighChannelMask = 0xf8;
    private const int Rgb555Mask = 0x7fe0;

    private static readonly Vector3 GroundObjectSize = new(256, 256, 1);
    private readonly List<HardwareTile> _tiles = [];
    private readonly HighColorFormat _format;
    private Texture?[] _surfaces = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="VidHardware"/> class.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="id">The object ID.</param>
    /// <param name="weapons">The weapon table.</param>
    /// <param name="file">The sprite file.</param>
    /// <param name="format">The layout of the 16-bit colors that palette surfaces are converted to.</param>
    public VidHardware(Map map, KnownObject id, AlienShooterWeaponRecord[] weapons, in VidResource file, HighColorFormat format)
        : base(map, id, weapons, file)
    {
        _format = format;
    }

    [EngineRoutine(0x00419750)]
    internal VidHardware(Map map, KnownObject id, Size size, AlienShooterWeaponRecord[] weapons)
        : base(map, weapons)
    {
        Size = GroundObjectSize;
        Id = id;
        RecordId = id;
        Name = GroundName;
        FileType = GroundType;
        FrameSize = size;
        Layer = ObjectLayer.Ground;
        _format = HighColorFormat.Rgb565;

        int i = 0;
        int texture = 0;
        for (int top = 0, remainingHeight = size.Height; top < size.Height; top += TileSize, remainingHeight -= TileSize)
        {
            for (int left = 0, remainingWidth = size.Width; left < size.Width; left += TileSize, remainingWidth -= TileSize)
            {
                if (i != 0)
                {
                    CollectionsMarshal.AsSpan(_tiles)[i - 1].Next = i;
                }

                _tiles.Add(new HardwareTile(texture, new Size(Math.Min(TileSize, remainingWidth), Math.Min(TileSize, remainingHeight)), new Point(left, top)));
                texture += 2;
                i++;
            }
        }

        SurfaceCount = (short)texture;
        _surfaces = new Texture[texture];
        for (int surface = 0; surface < texture; surface += 2)
        {
            var tileSize = _tiles[surface / 2].Size;
            _surfaces[surface] = new Texture(tileSize, VidPixelFormat.R5G6B5, TextureFlags.None, _map.Session);
            var depths = new Texture(tileSize, VidPixelFormat.D16, TextureFlags.SystemMemory, _map.Session);
            depths.Lock(null, out _).Fill(EmptyDepth);
            _surfaces[surface + 1] = depths;
        }
    }

    [EngineRoutine(0x004196a0)]
    private VidHardware(VidHardware source)
        : base(source)
    {
        _format = source._format;
        _tiles = source._tiles;
        _surfaces = source._surfaces;
        SurfaceCount = source.SurfaceCount;
    }

    internal override bool IsDepthWriter => FileType.HasFlag(VidType.ZBuffer);

    internal short SurfaceCount { get; private set; }

    private static ReadOnlySpan<byte> TextureText => "texture"u8;

    /// <summary>
    /// Draws a built terrain sprite into every tile it touches.
    /// </summary>
    /// <param name="sprite">The sprite.</param>
    [EngineRoutine(0x00419b80)]
    public override void AddVidToTextures(Sprite sprite)
    {
        var vid = sprite.Vid;
        if (!FileType.HasFlag(VidType.Runs8Bit) || !FileType.HasFlag(VidType.ZBuffer) || Directions != 1 || vid.Properties.HasFlag(ObjectProperties.InvisibleForEnemy))
            return;

        var center = new Point((int)sprite.Position.X, (int)(sprite.Position.Y - sprite.Position.Z));
        var half = vid.FrameSize / 2;
        var tiles = CollectionsMarshal.AsSpan(_tiles);
        int i = 0;
        while (i < tiles.Length)
        {
            ref readonly var tile = ref tiles[i];
            var tileHalf = tile.Size / 2;
            if (Math.Abs(tile.Origin.X - center.X + tile.Offset.X + tileHalf.Width) < half.Width + tileHalf.Width && Math.Abs(tile.Origin.Y - center.Y + tile.Offset.Y + tileHalf.Height) < half.Height + tileHalf.Height)
            {
                vid.DrawToVid(sprite, tile, _surfaces[tile.Texture]!, _surfaces[tile.Texture + 1]!);
            }

            if (tile.Next == 0)
                return;

            i = tile.Next;
        }
    }

    /// <inheritdoc/>
    [EngineRoutine(0x0041a730)]
    public override void SetLayer()
    {
        var properties = Properties;
        if (properties.HasFlag(ObjectProperties.Ground))
        {
            Layer = ObjectLayer.Ground2;
        }
        else if (SpriteType == OldSpriteType.Region)
        {
            Layer = ObjectLayer.Region;
        }
        else if (SurfaceCount == 0)
        {
            Layer = ObjectLayer.Menu;
        }
        else if (FileType.HasFlag(VidType.ZBuffer))
        {
            Layer = FileType.HasFlag(VidType.Blended) ? ObjectLayer.AlphaGround : ObjectLayer.Ground;
        }
        else if (RecordId == KnownObject.Cursor)
        {
            Layer = ObjectLayer.Cursor;
        }
        else if (FileType.HasFlag(VidType.Blended))
        {
            Layer = properties.HasFlag(ObjectProperties.Wave) ? ObjectLayer.AlphaGround : ObjectLayer.Alpha;
        }
        else
        {
            Layer = ObjectLayer.Hardware;
        }
    }

    /// <summary>
    /// Draws the tiles of a sprite frame and, if the ground has depths, copies them into the depth buffer.
    /// </summary>
    /// <param name="screen">The screen to draw to.</param>
    /// <param name="sprite">The sprite.</param>
    [EngineRoutine(0x0041a7f0)]
    public override void Draw(Screen screen, Sprite sprite)
    {
        if (_tiles.Count == 0)
            return;

        var first = _tiles[sprite.Frame];
        if (first.Size.Height == 0 || IsHidden || _map.IsDrawingSkipped && !FileType.HasFlag(VidType.ZBuffer))
            return;

        var position = sprite.Position;
        int x = (int)(position.X - _map.Shift.X);
        int y = (int)(position.Y - position.Z - _map.Shift.Y);
        int z = (int)position.Z;
        float scaleX = Scale.X;
        float scaleY = Scale.Y;
        ref readonly var weapon = ref Weapon;
        if (HasScaleKeyframes)
        {
            scaleX *= weapon.Interpolate(weapon.ScaleXKeys, (int)sprite.KeyframePosition, sprite.KeyframePosition);
            scaleY *= weapon.Interpolate(weapon.ScaleYKeys, (int)sprite.KeyframePosition, sprite.KeyframePosition);
        }

        if (HasOffsetKeyframes)
        {
            x += (int)weapon.Interpolate(weapon.OffsetXKeys, (int)sprite.KeyframePosition, sprite.KeyframePosition);
            y += (int)weapon.Interpolate(weapon.OffsetYKeys, (int)sprite.KeyframePosition, sprite.KeyframePosition);
            z += (int)weapon.Interpolate(weapon.OffsetZKeys, (int)sprite.KeyframePosition, sprite.KeyframePosition);
        }

        int iterations = 1;
        var properties = Properties;
        if (properties.HasFlag(ObjectProperties.Blur) && first.Size.Width != 0)
        {
            int columns = Math.Abs((int)(sprite.PreviousPosition.X - position.X)) / first.Size.Width;
            int rows = Math.Abs((int)(sprite.PreviousPosition.Y - sprite.PreviousPosition.Z - position.Y + position.Z)) / first.Size.Height;
            iterations = Math.Max(columns, rows) * 2 + 1;
        }

        bool hasDepth = FileType.HasFlag(VidType.ZBuffer);
        var gamma = GetGamma(sprite);
        var graphics = _map.Session.Graphics;
        if (!FileType.HasFlag(VidType.Blended))
        {
            graphics.SetRenderState(RenderState.AlphaBlendEnable, 0);
        }
        else if (FileType.HasFlag(VidType.Runs8Bit))
        {
            graphics.SetAlphaBlend(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
        }
        else
        {
            graphics.SetAlphaBlend(BlendFactor.DestinationColor, BlendFactor.One);
        }
        for (int iteration = 0; iteration < iterations; iteration++)
        {
            if (properties.HasFlag(ObjectProperties.Blur))
            {
                x = (int)(position.X - _map.Shift.X + (sprite.PreviousPosition.X - position.X) * iteration / iterations);
                y = (int)(position.Y - position.Z - _map.Shift.Y + (sprite.PreviousPosition.Y - sprite.PreviousPosition.Z - position.Y + position.Z) * iteration / iterations);
                z = (int)((sprite.PreviousPosition.Z - position.Z) * iteration / iterations + position.Z);
            }

            if (!properties.HasFlag(ObjectProperties.AlwaysTop) && !hasDepth &&
                (x < screen.Viewport.Left || x >= screen.Viewport.Right || y < screen.Viewport.Top || y >= screen.Viewport.Bottom || screen.Depth[screen.DepthWidth * y + x] > z * 8 + DepthBias))
                continue;

            var origin = new Point(x, y);
            var scale = new Vector2(scaleX, scaleY);

            for (var tile = first; ; tile = _tiles[tile.Next])
            {
                int left = (int)((tile.Origin.X - FrameSize.Center.X) * scale.X) + origin.X;
                int top = (int)((tile.Origin.Y - FrameSize.Center.Y) * scale.Y) + origin.Y;
                if (left + tile.Size.Width >= screen.Viewport.Left && left < screen.Viewport.Right && top + tile.Size.Height >= screen.Viewport.Top && top < screen.Viewport.Bottom)
                {
                    var corner = new Point(left, top);

                    int width = hasDepth ? Math.Min(tile.Size.Width, screen.Viewport.Right - corner.X) : tile.Size.Width;
                    int height = hasDepth ? Math.Min(tile.Size.Height, screen.Viewport.Bottom - corner.Y) : tile.Size.Height;

                    var destination = Rectangle.FromLTRB(corner.X, corner.Y, corner.X + (int)(width * scale.X), corner.Y + (int)(height * scale.Y));
                    var source = new Rectangle(tile.Offset.X, tile.Offset.Y, width, height);
                    if (hasDepth)
                    {
                        var depth = _surfaces[tile.Texture + 1]!;
                        Graphics.CopyDepth(screen, destination, source, depth);
                    }

                    float topDepth = z * DepthUnit + DepthBase;
                    if (properties.HasFlag(ObjectProperties.Wave) && !TopZ.IsExactlyZero())
                    {
                        topDepth = new Angle((byte)(_map.CurrentTime >> WaveTimeShift & WaveTableMask)).Sine * TopZ * DepthUnit * 0.5f + topDepth;
                    }

                    float bottomDepth;
                    bool isSorted = !properties.HasFlag(ObjectProperties.AlwaysTop) && !hasDepth;
                    if (isSorted && Size.Z <= Size.Y)
                    {
                        bottomDepth = topDepth;
                    }
                    else if (isSorted)
                    {
                        bottomDepth = topDepth - height * DepthUnit;
                        topDepth = height * DepthUnit + topDepth;
                    }
                    else
                    {
                        bottomDepth = FrontDepth;
                        topDepth = FrontDepth;
                    }

                    if (!_map.IsDrawingSkipped)
                    {
                        _surfaces[tile.Texture]!.DrawQuad(screen, destination, source, gamma, topDepth, bottomDepth);
                    }
                }

                if (tile.Next == 0)
                    break;
            }
        }
    }

    [EngineRoutine(0x00412750)]
    internal override Vid CreateMirror() => new VidHardware(this);

    [EngineRoutine(0x00419ad0)]
    internal override void Destruct()
    {
        if (NextMirror == this)
        {
            _tiles.Clear();
            for (int surface = SurfaceCount - 1; surface >= 0; surface--)
            {
                if (surface < _surfaces.Length)
                {
                    _surfaces[surface]?.Destruct();
                }
            }

            _surfaces = [];
            SurfaceCount = 0;
        }

        base.Destruct();
    }

    [EngineRoutine(0x00419d20)]
    internal override void Load(in VidResource file, ReadOnlyMemory<byte> data)
    {
        FrameSize = file.Size;
        SurfaceCount = file.SurfaceCount;
        if (!file.HasSurfaceChunk)
        {
            Report(LogError.Load, 0, "SURF"u8);
        }

        if (SurfaceCount == 0 || _map.IsPictureDecodingSkipped && !FileType.HasFlag(VidType.ZBuffer))
            return;

        _surfaces = new Texture[SurfaceCount];
        var surfaces = _map.ReuseDecodedSurfaces ? DecodeSurfacesOnce(file) : file.DecodeSurfaces();
        byte[] buffer = new byte[StreamBufferSize];
        Span<byte> paletteBytes = stackalloc byte[PaletteBytes];
        bool hasDepth = FileType.HasFlag(VidType.ZBuffer);
        for (int i = 0; i < SurfaceCount; i++)
        {
            _map.Session.Graphics.DrawLoadBar(_map.Vid(0));
            if (i >= surfaces.Length)
            {
                Report(LogError.Create, 0, TextureText);
                return;
            }

            var surface = surfaces[i];
            bool hasPalette = FileType.HasFlag(VidType.Palette);
            VidPixelFormat format;
            if (FileType.HasFlag(VidType.SurfaceVariant))
            {
                format = FileType.HasFlag(BlendedRuns) ? VidPixelFormat.Dxt3 : VidPixelFormat.Dxt1;
            }
            else if (hasPalette)
            {
                format = VidPixelFormat.P8;
            }
            else
            {
                format = FileType.HasFlag(BlendedRuns) ? VidPixelFormat.A4R4G4B4 : VidPixelFormat.R5G6B5;
            }

            var created = new Texture(surface.Size, format, TextureFlags.None, _map.Session);
            if (created.IsEmpty)
            {
                Report(LogError.Create, 0, TextureText);
                return;
            }

            format = created.Format;
            var size = created.Size;
            var texels = created.Lock(null, out _);

            surface.Palette.Span.CopyTo(paletteBytes);
            var colors = MemoryMarshal.Cast<byte, VidPackedColor>(paletteBytes);
            if (hasPalette)
            {
                Report(LogError.Text, format == VidPixelFormat.P8 ? 1 : 0, "palette %i"u8);
            }

            if (hasPalette && format == VidPixelFormat.P8)
            {
                uint[] palette = new uint[colors.Length];
                for (int entry = 0; entry < palette.Length; entry++)
                {
                    palette[entry] = Graphics.PackColor(colors[entry].Red, colors[entry].Green, colors[entry].Blue);
                }

                created.SetPalette(palette);
            }

            if (surface.Failure == VidSurfaceFailure.Decode)
            {
                Report(LogError.Load, i, "Can't decode"u8);
            }

            int area = surface.Size.Width * surface.Size.Height;
            var stream = surface.Data.Span;
            if (!hasPalette && surface.StreamSize < area * sizeof(ushort))
            {
                Report(LogError.Text, 0, "Load DXT"u8);
                stream.CopyTo(MemoryMarshal.AsBytes(texels));
            }
            else
            {
                int length = Math.Max(stream.Length, area * sizeof(ushort));
                if (buffer.Length < length)
                {
                    buffer = new byte[length];
                }

                stream.CopyTo(buffer);
                var textureSize = surface.Size;
                int pitch = size.Width;

                int width = textureSize.Width;
                var pixels = MemoryMarshal.Cast<byte, ushort>(buffer);
                for (int row = 0; row < textureSize.Height; row++)
                {
                    var target = texels.Slice(row * pitch, width);
                    if (hasPalette && format == VidPixelFormat.P8)
                    {
                        var indexes = buffer.AsSpan(row * width, width);
                        for (int x = 0; x < width; x++)
                        {
                            target[x] = indexes[x];
                        }

                        continue;
                    }

                    if (hasPalette)
                    {
                        var indexes = buffer.AsSpan(row * width, width);
                        for (int x = 0; x < width; x++)
                        {
                            var color = colors[indexes[x]];
                            target[x] = (ushort)(color.Green << _format.GreenShift & _format.GreenMask | (color.Red & HighChannelMask) << _format.RedShift | color.Blue >> LowBlueBits & BlueMask);
                        }

                        continue;
                    }

                    var line = pixels.Slice(row * width, width);
                    if (format is VidPixelFormat.R5G6B5 or VidPixelFormat.A4R4G4B4)
                    {
                        line.CopyTo(target);
                        continue;
                    }

                    for (int x = 0; x < width; x++)
                    {
                        target[x] = (ushort)(line[x] >> 1 & Rgb555Mask | line[x] & BlueMask);
                    }
                }
            }

            _surfaces[i] = created;

            if (hasDepth)
            {
                i++;
                if (i >= surfaces.Length)
                    continue;

                var depthSurface = surfaces[i];
                var surfaceSize = surface.Size;
                var depths = new Texture(surfaceSize, VidPixelFormat.D16, TextureFlags.SystemMemory, _map.Session);
                var depthSize = depths.Size;
                if (depths.IsEmpty)
                {
                    Report(LogError.Create, 0, TextureText);
                }
                else if (depthSurface.StreamSize != surfaceSize.Height * depthSize.Width * sizeof(ushort))
                {
                    Report(LogError.Load, depthSurface.StreamSize, "ZBuffer: invalid size"u8);
                }
                else
                {
                    if (depthSurface.Failure == VidSurfaceFailure.DepthDecode)
                    {
                        Report(LogError.Load, depthSurface.DecodedSize, "Can't decode z"u8);
                    }

                    depthSurface.Data.Span.CopyTo(MemoryMarshal.AsBytes(depths.Lock(null, out _)));
                }

                _surfaces[i] = depths;
            }
        }

        if (file.FrameRecords.Length == 0)
        {
            Report(LogError.Load, 0, "DATA"u8);
        }

        if (file.Type.HasFlag(VidType.CurrentVersion) && file.TextureFrameCount == 0)
        {
            Report(LogError.Load, 0, "tex_coor"u8);
        }

        for (int i = 0; i < file.TextureFrameCount; i++)
        {
            file.TryGetTextureFrame(i, out var frame);
            if (frame.Surface < 0 || frame.Surface >= _surfaces.Length || _surfaces[frame.Surface] is null || _surfaces[frame.Surface]!.IsEmpty)
            {
                _tiles.Clear();
                return;
            }

            _tiles.Add(new HardwareTile(frame.Surface, frame.Source.Size, frame.Origin, frame.Source.Location) { Next = frame.Next });
        }
    }

    // port-only
    private VidTexture[] DecodeSurfacesOnce(in VidResource file) => _map.Session.DecodedSurfaces.GetOrAdd(Path, static (_, source) => source.DecodeSurfaces(), file);
}
