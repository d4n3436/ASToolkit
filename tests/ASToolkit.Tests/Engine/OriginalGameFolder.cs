using ASToolkit.Engine.IO;
using ASToolkit.Generation.Patching;

namespace ASToolkit.Tests.Engine;

internal sealed class OriginalGameFolder : IGameFileSystem
{
    private readonly GameFolder _folder;

    public OriginalGameFolder(string path)
    {
        _folder = new GameFolder(path);
    }

    public bool TryRead(string path, out ReadOnlyMemory<byte> data) => _folder.TryRead(path + ScriptEditor.BackupExtension, out data) || _folder.TryRead(path, out data);
}
