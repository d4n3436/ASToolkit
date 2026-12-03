using ASToolkit.Analysis.Scripting;
using ASToolkit.Bot;
using ASToolkit.Formats;
using ASToolkit.Tests.Engine;
using Xunit;

namespace ASToolkit.Tests;

internal static class TestGameFolder
{
    private const string EnvironmentVariable = "ALIEN_SHOOTER_TEST_GAME";

    private static readonly Lazy<ObjectTable> LoadedObjects = new(() => ObjectTable.Load(Path.Combine(RequireFolder(), "objects.res")));
    private static readonly Lazy<GameTable> LoadedTable = new(() => GameTable.LoadCommon(RequireFolder()));
    private static readonly Lazy<OriginalLevels> LoadedOriginals = new(() => OriginalLevels.Load(RequireFolder()));
    private static readonly Lazy<GameFileCache> LoadedFiles = new(() => new GameFileCache(RequireFolder()));
    private static readonly Lazy<OriginalGameFolder> LoadedOriginalFiles = new(() => new OriginalGameFolder(Files));

    public static ObjectTable Objects
    {
        get
        {
            RequireFolder();
            return LoadedObjects.Value;
        }
    }

    public static GameTable Table => LoadedTable.Value;

    public static GameFileCache Files
    {
        get
        {
            RequireFolder();
            return LoadedFiles.Value;
        }
    }

    public static OriginalGameFolder OriginalFiles
    {
        get
        {
            RequireFolder();
            return LoadedOriginalFiles.Value;
        }
    }

    public static OriginalLevels Originals
    {
        get
        {
            RequireFolder();
            return LoadedOriginals.Value;
        }
    }

    public static string RequireFolder()
    {
        string? folder = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Skip($"{EnvironmentVariable} is not set to a game folder.");
        }

        return folder;
    }
}
