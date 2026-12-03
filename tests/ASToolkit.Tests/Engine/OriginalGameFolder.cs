using System.Collections.Concurrent;
using ASToolkit.Engine.IO;
using ASToolkit.Engine.Scripts;
using ASToolkit.Patching;

namespace ASToolkit.Tests.Engine;

internal sealed class OriginalGameFolder : IGameFileSystem
{
    private readonly IGameFileSystem _files;

    public OriginalGameFolder(IGameFileSystem files)
    {
        _files = files;
    }

    public ConcurrentDictionary<string, Script> CompiledScripts { get; } = [];

    public bool TryRead(string path, out ReadOnlyMemory<byte> data) => _files.TryRead(path + ScriptEditor.BackupExtension, out data) || _files.TryRead(path, out data);

    public DateTime? GetWriteTime(string path) => _files.GetWriteTime(path);
}
