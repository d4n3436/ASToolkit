using System.Collections.Concurrent;
using ASToolkit.Engine;
using ASToolkit.Engine.IO;
using ASToolkit.Engine.Scripts;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

/// <summary>
/// Represents a cache of the files of a game folder, shared by the sessions of a run.
/// </summary>
/// <remarks>The files are never written; maps that use the cache write to a <see cref="MemoryWriteOverlay"/> over it.</remarks>
public sealed class GameFileCache : IGameFileSystem
{
    private readonly GameFolder _gameFolder;
    private readonly ConcurrentDictionary<string, ReadOnlyMemory<byte>?> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="GameFileCache"/> class over a game folder.
    /// </summary>
    /// <param name="gameFolder">The folder that has the game's executable.</param>
    public GameFileCache(string gameFolder)
    {
        Folder = gameFolder;
        _gameFolder = new GameFolder(gameFolder);
    }

    /// <summary>
    /// Gets the game folder.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// Gets the sprite files converted from pictures, used under <see cref="SpeedFlags.ReuseConvertedPictures"/>.
    /// </summary>
    public ConcurrentDictionary<ConvertedPictureKey, ReadOnlyMemory<byte>> ConvertedPictures { get; } = [];

    /// <summary>
    /// Gets the surfaces decoded from hardware sprite files, used under <see cref="SpeedFlags.ReuseDecodedSurfaces"/>.
    /// </summary>
    public ConcurrentDictionary<string, VidTexture[]> DecodedSurfaces { get; } = [];

    /// <summary>
    /// Gets the compiled level scripts, used under <see cref="SpeedFlags.ReuseCompiledScripts"/>.
    /// </summary>
    public ConcurrentDictionary<string, Script> CompiledScripts { get; } = [];

    /// <inheritdoc/>
    public bool TryRead(string path, out ReadOnlyMemory<byte> data)
    {
        var file = _files.GetOrAdd(path.Replace('/', '\\'), static (key, gameFolder) => gameFolder.TryRead(key, out var read) ? read : (ReadOnlyMemory<byte>?)null, _gameFolder);
        data = file ?? default;
        return file.HasValue;
    }

    /// <inheritdoc/>
    public DateTime? GetWriteTime(string path) => _gameFolder.GetWriteTime(path);
}
