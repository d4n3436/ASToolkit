using System.Collections.Concurrent;
using System.Text;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Bot;
using ASToolkit.Engine;
using ASToolkit.Engine.IO;
using ASToolkit.Formats;
using ASToolkit.Generation.Pipeline;

namespace ASToolkit.Tests.Generation;

internal sealed class GeneratedMapLoader
{
    private const int MaxLoaders = 6;
    private const string MapName = "level.map";
    private const string LoadedPath = "maps\\level.map";
    private const SpeedFlags Flags = SpeedFlags.SkipDrawing | SpeedFlags.SkipPictures | SpeedFlags.ReuseConvertedPictures;

    private static readonly ConcurrentBag<GeneratedMapLoader> Idle = [];
    private static readonly SemaphoreSlim Slots = new(MaxLoaders);
    private static readonly ConcurrentDictionary<ConvertedPictureKey, ReadOnlyMemory<byte>> ConvertedPictures = [];

    private Map? _map;

    public static GeneratedMapLoader Rent()
    {
        Slots.Wait();

        return Idle.TryTake(out var loader) ? loader : new GeneratedMapLoader();
    }

    public void Return()
    {
        Idle.Add(this);
        Slots.Release();
    }

    public WalkGrid OpenGrid(string game, ObjectTable objects, PipelineLevel level)
    {
        if (_map is null)
        {
            string folder = Directory.CreateTempSubdirectory().FullName;
            string path = Path.Combine(folder, MapName);
            File.WriteAllBytes(path, level.Map.ToBytes());
            _map = Playthrough.LoadMap(game, objects, path, Flags, ConvertedPictures);
            Directory.Delete(folder, true);
        }
        else
        {
            ((MemoryWriteOverlay)_map.Session.FileSystem).Set(LoadedPath, level.Map.ToBytes());
            _map.RequestLoad(Encoding.ASCII.GetBytes(LoadedPath));
            _map.TactAt(1);
        }

        return new WalkGrid(_map);
    }
}
