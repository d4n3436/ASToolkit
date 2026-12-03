using System.Collections.Concurrent;
using System.Drawing;
using System.Text;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Engine;
using ASToolkit.Engine.IO;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

/// <summary>
/// Represents a player that plays levels and campaigns with the bot.
/// </summary>
public sealed class Playthrough
{
    private const int MaxAttempts = 3;
    private const string MapsFolder = "maps";
    private const string ScriptExtension = ".lgc";
    private const string ProgramFile = "AlienShooter.exe";
    private const string DemoExtension = ".dem";
    private const int ViewSeed = 1;
    private const int SeedLevels = 64;

    private const int BitDepth = 32;

    private static readonly Size[] AcceptedSizes = [ProfileScreenSize];
    private static readonly int[] AcceptedBitDepths = [BitDepth];
    private static readonly DisplayMode[] BotAdapterModes = [new(ProfileScreenSize, VidPixelFormat.X8R8G8B8)];

    private readonly string _gameFolder;
    private readonly MemoryWriteOverlay _files;
    private readonly ObjectTable _objects;
    private readonly GameTable _table;
    private readonly Dictionary<GameLevel, LevelSetup> _setups = [];
    private readonly ConcurrentDictionary<ConvertedPictureKey, ReadOnlyMemory<byte>> _convertedPictures = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="Playthrough"/> class.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <param name="table">The common table of the game.</param>
    public Playthrough(string gameFolder, ObjectTable objects, GameTable table)
    {
        _gameFolder = gameFolder;
        var fileSystem = new GameFolder(gameFolder);
        _files = new MemoryWriteOverlay(fileSystem);
        _objects = objects;
        _table = table;
    }

    /// <summary>
    /// Gets the display settings used by the bot to start the game.
    /// </summary>
    public static GraphicsInit DisplaySettings => new(AcceptedSizes, AcceptedBitDepths, ProfileScreenSize, BitDepth, true);

    /// <summary>
    /// Gets the display modes the bot's display adapter offers.
    /// </summary>
    public static ReadOnlyMemory<DisplayMode> AdapterModes => BotAdapterModes;

    /// <summary>
    /// Gets the screen size of the bot's player profile.
    /// </summary>
    public static Size ProfileScreenSize => new(1280, 720);

    /// <summary>
    /// Gets the work skipped by the maps of the playthrough to run faster.
    /// </summary>
    public SpeedFlags SpeedFlags { get; init; }

    /// <summary>
    /// Gets the frame lengths in milliseconds, repeated in order.
    /// </summary>
    public IReadOnlyList<int> FrameTimes { get; init; } = FramePacer.DisplayFrameTimes;

    private static ReadOnlySpan<byte> DefaultLevelScript => """
        #define MUSIC0 "music\\mus01.ogg"
        #define MUSIC1 "music\\mus02.ogg"
        #include "maps\export.lgc"
        #include "maps\common.lgc"
        #include "maps\common_compaign.lgc"
        main()
        {
          iff(1)
            InitGame();
          if( GameTact() )
            return;
          CompaignGameTact();
        }
        """u8;

    /// <summary>
    /// Returns the path of the game's executable in a game folder, with backslashes as separators.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <returns>The path of AlienShooter.exe in the folder.</returns>
    public static string GetProgramPath(string gameFolder) => ToGamePath(Path.Combine(gameFolder, ProgramFile));

    /// <summary>
    /// Loads a map file with the level script beside it, or the campaign's default script if there isn't one, and runs its first frame.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <param name="mapFile">The path of the map file, inside or outside the game folder.</param>
    /// <param name="speedFlags">The work to skip to run faster.</param>
    /// <returns>The map after its first frame.</returns>
    /// <exception cref="FileNotFoundException">The map file does not exist.</exception>
    public static Map LoadMap(string gameFolder, ObjectTable objects, string mapFile, SpeedFlags speedFlags = SpeedFlags.None) =>
        LoadMap(gameFolder, objects, mapFile, speedFlags, []);

    /// <summary>
    /// Loads a map file with the level script beside it, or the campaign's default script if there isn't one, and runs its first frame, reusing pictures other maps converted.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <param name="mapFile">The path of the map file, inside or outside the game folder.</param>
    /// <param name="speedFlags">The work to skip to run faster.</param>
    /// <param name="convertedPictures">The converted pictures shared between the maps that set <see cref="SpeedFlags.ReuseConvertedPictures"/>.</param>
    /// <returns>The map after its first frame.</returns>
    /// <exception cref="FileNotFoundException">The map file does not exist.</exception>
    public static Map LoadMap(string gameFolder, ObjectTable objects, string mapFile, SpeedFlags speedFlags, ConcurrentDictionary<ConvertedPictureKey, ReadOnlyMemory<byte>> convertedPictures)
    {
        if (!File.Exists(mapFile))
            throw new FileNotFoundException($"Could not find map file '{mapFile}'.", mapFile);

        var files = new MemoryWriteOverlay(new GameFolder(gameFolder));
        string relative = Path.GetRelativePath(gameFolder, mapFile);
        bool isInside = !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
        string mapPath = ToGamePath(isInside ? relative : Path.Combine(MapsFolder, Path.GetFileName(mapFile)));
        string scriptFile = Path.ChangeExtension(mapFile, ScriptExtension);
        string scriptPath = Path.ChangeExtension(mapPath, ScriptExtension);
        files.Set(mapPath, File.ReadAllBytes(mapFile));
        files.Set(scriptPath, File.Exists(scriptFile) ? File.ReadAllBytes(scriptFile) : DefaultLevelScript.ToArray());
        var map = CreateMapSteam(files, gameFolder, CreateProfile(gameFolder, showStateBar: false), objects, speedFlags, convertedPictures);
        map.Input.PostMessage(WindowMessageId.ActivateApp, 1, 0);
        map.RequestLoad(Encoding.ASCII.GetBytes(mapPath));
        map.TactAt(ViewSeed);

        return map;
    }

    /// <summary>
    /// Creates a map with the game's objects loaded and no level.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <returns>The map.</returns>
    public static Map CreateEmptyMap(string gameFolder, ObjectTable objects) =>
        CreateMapSteam(new MemoryWriteOverlay(new GameFolder(gameFolder)), gameFolder, CreateProfile(gameFolder, showStateBar: false), objects, default, []);

    /// <summary>
    /// Creates an in-memory registry with the bot's player profile.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="showStateBar">Whether the level scripts show the state bar.</param>
    /// <returns>The registry.</returns>
    public static RegistryFile CreateProfile(string gameFolder, bool showStateBar)
    {
        var file = new RegistryFile();
        var registry = new Registry(Registry.ReadDefaultPath(new GameFolder(gameFolder), GetProgramPath(gameFolder)), file);
        registry.Set("PlayerSex", "male");
        registry.Set("StateBar", showStateBar ? "1" : "0");
        registry.Set("DifficultyLevel", "1");
        registry.Set("Blood", "1");
        registry.SetNumber("ScreenX", ProfileScreenSize.Width);
        registry.SetNumber("ScreenY", ProfileScreenSize.Height);

        return file;
    }

    /// <summary>
    /// Creates an in-memory registry with the player's state at the start of a level.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="level">The level.</param>
    /// <param name="loadout">The equipment brought into the level by the player.</param>
    /// <returns>The registry.</returns>
    public static RegistryFile CreateRegistry(string gameFolder, GameLevel level, PlayerLoadout loadout)
    {
        var file = CreateProfile(gameFolder, showStateBar: true);
        ApplyLoadout(new Registry(Registry.ReadDefaultPath(new GameFolder(gameFolder), GetProgramPath(gameFolder)), file), level, loadout);

        return file;
    }

    /// <summary>
    /// Sets a script for a level to run instead of the level's script in the game folder.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="script">The text of the script.</param>
    public void SetLevelScript(GameLevel level, ReadOnlyMemory<byte> script)
    {
        _files.Set(Path.ChangeExtension(GetMapPath(level), ScriptExtension), script);
        _setups.Remove(level);
    }

    /// <summary>
    /// Sets a map for a level to play instead of the level's map in the game folder.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="map">The map.</param>
    public void SetLevelMap(GameLevel level, MapResourceBuilder map)
    {
        _files.Set(GetMapPath(level), map.ToBytes());
        _setups.Remove(level);
    }

    /// <summary>
    /// Plays a level along its tour.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="loadout">The weapons, ammunition, armor, implants and money brought into the level by the player.</param>
    /// <param name="seed">The seed of the random rolls.</param>
    /// <param name="record">Whether to record the run into a demo.</param>
    /// <returns>The outcome of the playthrough.</returns>
    public PlaythroughResult PlayLevel(GameLevel level, PlayerLoadout loadout, int seed, bool record = false)
    {
        Map? map = null;

        return PlayLevel(level, loadout, seed, record, ref map);
    }

    /// <summary>
    /// Creates the map of a recorded playthrough, loads the level the demo is for and plays the demo's first frame.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="loadout">The equipment brought into the level by the player.</param>
    /// <param name="demo">The demo the playthrough recorded.</param>
    /// <returns>The map after the level's load and the demo's first frame; stepping it plays the rest of the demo.</returns>
    public Map LoadReplay(GameLevel level, PlayerLoadout loadout, DemoResource demo) => LoadReplay(level, loadout, demo, null);

    /// <summary>
    /// Plays a campaign again up to the recorded run of a level, then loads that level's demo on the campaign's map and plays the demo's first frame.
    /// </summary>
    /// <param name="levels">The levels in campaign order.</param>
    /// <param name="endMoney">The reward for each given level, in the same order.</param>
    /// <param name="seed">The seed of the random rolls.</param>
    /// <param name="state">The state before the first shop, or null to begin a new campaign without shopping.</param>
    /// <param name="record">Whether the campaign recorded the levels for replay.</param>
    /// <param name="recordedLevel">The zero-based index of the level recorded by the campaign, or null if it recorded every level.</param>
    /// <param name="level">The zero-based index of the level to replay.</param>
    /// <param name="recorded">The result of the run of <paramref name="level"/> the campaign recorded.</param>
    /// <returns>The map after the level's load and the demo's first frame; stepping it plays the rest of the demo.</returns>
    /// <remarks>Earlier levels, shops and failed attempts are played again first, so the demo starts from the state at the start of its recording.</remarks>
    public Map LoadReplay(IReadOnlyList<GameLevel> levels, IReadOnlyList<int> endMoney, int seed, CampaignState? state, bool record, int? recordedLevel,
        int level, PlaythroughResult recorded)
    {
        var loadout = recorded.StartingLoadout ?? throw new ArgumentException("The playthrough does not include a starting loadout.", nameof(recorded));
        var demo = recorded.Demo ?? throw new ArgumentException("The playthrough does not include a recorded demo.", nameof(recorded));
        Map? map = null;
        PlayCampaign(levels, endMoney, seed, state, record, recordedLevel, new CampaignAttempt(level, recorded.Attempt), ref map);

        return LoadReplay(levels[level], loadout, demo, map);
    }

    /// <summary>
    /// Plays campaign levels in order and shops with each level's earnings before the next level.
    /// </summary>
    /// <param name="levels">The levels in campaign order.</param>
    /// <param name="endMoney">The reward for each given level, in the same order.</param>
    /// <param name="seed">The seed of the random rolls.</param>
    /// <param name="state">The state before the first shop, or null to begin a new campaign without shopping.</param>
    /// <param name="record">Whether to record the levels for replay.</param>
    /// <param name="recordedLevel">The zero-based index of the level to record, or null to record every level.</param>
    /// <returns>The result of each level played and the state after the last one completed.</returns>
    public CampaignResult PlayCampaign(IReadOnlyList<GameLevel> levels, IReadOnlyList<int> endMoney, int seed,
        CampaignState? state = null, bool record = false, int? recordedLevel = null)
    {
        Map? map = null;

        return PlayCampaign(levels, endMoney, seed, state, record, recordedLevel, null, ref map);
    }

    internal PlaySession StartSession(GameLevel level, PlayerLoadout loadout, int seed, bool record = false, Map? map = null)
    {
        var setup = PrepareSetup(level);

        if (map is null)
        {
            map = CreateMap(level, loadout);
        }
        else
        {
            ApplyLoadout(map.Registry, level, loadout);
        }

        if (record)
        {
            map.SaveDemo(Encoding.ASCII.GetBytes(Path.ChangeExtension(GetMapPath(level), DemoExtension)));
        }

        map.RequestLoad(Encoding.ASCII.GetBytes(setup.MapPath));
        map.TactAt((uint)seed);
        var grid = new WalkGrid(map);
        var search = new PathSearch(grid);

        if (!RouteAnalysis.TryCreate(grid, search, setup.File, setup.Script, level, out var route))
            throw new InvalidOperationException("The level has no route for the player to walk.");

        var bot = new PlayerBot(map, new FramePacer(FrameTimes), route, grid, search, map.Session.Controls);

        return new PlaySession(map, bot, route.Exit is null && !route.ShouldClearMonsters);
    }

    private static PlaythroughResult CreateResult(PlaySession session, PlayerLoadout loadout, bool record)
    {
        var map = session.Map;

        return new PlaythroughResult(loadout, map.Flagman(0)?.IsAlive == true && session.HasWon, map.CurrentTime, session.Bot.FarthestProgress, session.Log.Kills, session.Log.Respawns, session.Log.MinHealth,
            map.ReadScriptNumber("PlayerMoney"u8), ReadImplants(map), session.Log.TakenPickups, ReadItems(map), map.Flagman(0) is not null ? new PlayerState(map).GetRemainingAmmo() : [],
            session.Log.Timeline, record ? new DemoResource(map.FinishDemoRecording()) : null);
    }

    private static PlayerImplants ReadImplants(Map map) => new(
        map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.LifeImplant), map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.StrengthImplant),
        map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.SpeedImplant), map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.AccuracyImplant));

    private static Dictionary<KnownObject, int> ReadItems(Map map)
    {
        var items = new Dictionary<KnownObject, int>();
        int lives = map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.Lives);
        bool hasDrone = map.HasLivingMonster(KnownObject.FlyingDrone);

        if (lives > 0)
        {
            items[KnownObject.ExtraLife] = lives;
        }

        if (map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.Flashlight) != 0)
        {
            items[KnownObject.Flashlight] = 1;
        }

        if (map.Flagman(0)?.Items.Contains((int)KnownObject.Medkit) == true)
        {
            items[KnownObject.Medkit] = 1;
        }

        if (hasDrone)
        {
            items[KnownObject.Drone] = 1;
        }

        return items;
    }

    private static string GetMapPath(GameLevel level) => ToGamePath(Path.Combine(MapsFolder, Path.GetRelativePath("Maps", level.MapPath)));

    private static string ToGamePath(string path) => path.Replace('/', '\\');

    private static void ApplyLoadout(Registry registry, GameLevel level, PlayerLoadout loadout)
    {
        registry.Set("GameType", $"{(int)level.Type}");
        registry.Set("LevelNumber", $"{level.Number}");
        for (int slot = 0; slot < Sprite.WeaponSlots; slot++)
        {
            var weapon = KnownObject.GetWeaponPickup(slot);
            bool owned = slot == Sprite.Pistols || loadout.Ammo.ContainsKey(weapon);
            registry.Set("PlayerWeapon" + slot, owned ? "1" : "0");
            registry.Set("PlayerAmmo" + slot, $"{loadout.Ammo.GetValueOrDefault(weapon)}");
        }

        registry.Set("PlayerMoney", $"{loadout.Money}");
        int[] items = new int[PlayerItemSlot.Count];
        items[PlayerItemSlot.LifeImplant] = loadout.Implants.Life;
        items[PlayerItemSlot.StrengthImplant] = loadout.Implants.Strength;
        items[PlayerItemSlot.SpeedImplant] = loadout.Implants.Speed;
        items[PlayerItemSlot.AccuracyImplant] = loadout.Implants.Accuracy;

        if (loadout.Armor != 0)
        {
            items[PlayerItemSlot.GreenArmor + (loadout.Armor - KnownObject.GreenArmor)] = 1;
        }

        items[PlayerItemSlot.Lives] = loadout.Items.GetValueOrDefault(KnownObject.ExtraLife);
        items[PlayerItemSlot.Flashlight] = loadout.Items.GetValueOrDefault(KnownObject.Flashlight);
        items[PlayerItemSlot.RescueKit] = loadout.Items.GetValueOrDefault(KnownObject.Medkit);
        items[PlayerItemSlot.Drone] = loadout.Items.GetValueOrDefault(KnownObject.Drone);
        for (int i = 0; i < items.Length; i++)
        {
            registry.Set($"PlayerItem{i}", $"{items[i]}");
        }
    }

    private CampaignResult PlayCampaign(IReadOnlyList<GameLevel> levels, IReadOnlyList<int> endMoney, int seed,
        CampaignState? state, bool record, int? recordedLevel, CampaignAttempt? stop, ref Map? map)
    {
        var results = new List<PlaythroughResult>();
        bool shouldShopFirst = state is not null;
        state ??= CampaignState.CreateInitial();
        for (int level = 0; level < levels.Count; level++)
        {
            int money = state.Money;
            int reward = level < endMoney.Count ? endMoney[level] : 0;
            int firstSeed = (seed * SeedLevels + level) * MaxAttempts;
            var loadout = state.Loadout;

            if (level > 0 || shouldShopFirst)
            {
                map ??= CreateMap(levels[level], state.Loadout);
                loadout = new ShopBot(_objects, map, _table).BuyLoadout(ref money, state.Loadout.Ammo, state.Loadout.Implants, state.Loadout.Items, reward);
            }

            loadout = loadout with { Money = money };
            bool recordLevel = record && (recordedLevel is null || recordedLevel == level);
            if (stop == new CampaignAttempt(level, 0))
                return new CampaignResult(results, state, false);

            var result = PlayLevel(levels[level], loadout, firstSeed, recordLevel, ref map);
            for (int attempt = 1; attempt < MaxAttempts && !result.Survived; attempt++)
            {
                if (stop == new CampaignAttempt(level, attempt))
                    return new CampaignResult(results, state, false);

                result = PlayLevel(levels[level], loadout, firstSeed + attempt, recordLevel, ref map) with { Attempt = attempt };
            }

            results.Add(result);

            if (!result.Survived)
            {
                break;
            }

            var items = result.Items;

            if (items.ContainsKey(KnownObject.Dynamite))
            {
                var carriedItems = items.ToDictionary();
                carriedItems.Remove(KnownObject.Dynamite);
                items = carriedItems;
            }

            state = new CampaignState(result.Money + reward,
                new PlayerLoadout(0, result.Ammo, result.Implants) { Items = items });
        }

        return new CampaignResult(
            Levels: results,
            State: state,
            IsCompleted: results.Count == levels.Count && results.All(result => result.Survived));
    }

    private Map LoadReplay(GameLevel level, PlayerLoadout loadout, DemoResource demo, Map? map)
    {
        PrepareSetup(level);
        string demoPath = Path.ChangeExtension(GetMapPath(level), DemoExtension);
        _files.Set(demoPath, demo.Data);
        if (map is null)
        {
            map = CreateMap(level, loadout);
        }
        else
        {
            ApplyLoadout(map.Registry, level, loadout);
        }

        map.RequestLoad(Encoding.ASCII.GetBytes(demoPath));
        map.TactAt((uint)demo.Seed);

        return map;
    }

    private PlaythroughResult PlayLevel(GameLevel level, PlayerLoadout loadout, int seed, bool record, ref Map? map)
    {
        var play = StartSession(level, loadout, seed, record, map);
        map = play.Map;
        play.PlayToEnd();

        return CreateResult(play, loadout, record);
    }

    private MapSteam CreateMap(GameLevel level, PlayerLoadout loadout)
    {
        PrepareSetup(level);
        var map = CreateMapSteam(_files, _gameFolder, CreateRegistry(_gameFolder, level, loadout), _objects, SpeedFlags, SpeedFlags.HasFlag(SpeedFlags.ReuseConvertedPictures) ? _convertedPictures : []);
        map.Input.PostMessage(WindowMessageId.ActivateApp, 1, 0);

        return map;
    }

    private static MapSteam CreateMapSteam(IGameFileSystem files, string gameFolder, RegistryFile registry, ObjectTable objects, SpeedFlags speedFlags,
        ConcurrentDictionary<ConvertedPictureKey, ReadOnlyMemory<byte>> convertedPictures) =>
        new(new GameSession(files, GetProgramPath(gameFolder), AdapterModes, registry, new SteppedClock(), writeLog: false)
        {
            Objects = objects,
            SpeedFlags = speedFlags,
            ConvertedPictures = convertedPictures
        }, DisplaySettings, "");

    private LevelSetup PrepareSetup(GameLevel level)
    {
        if (!_setups.TryGetValue(level, out var setup))
        {
            setup = CreateSetup(level);
            _setups.Add(level, setup);
        }

        return setup;
    }

    private LevelSetup CreateSetup(GameLevel level)
    {
        string mapPath = GetMapPath(level);
        string scriptPath = Path.ChangeExtension(mapPath, ScriptExtension);

        if (!_files.TryRead(mapPath, out var mapData))
            throw new FileNotFoundException($"Could not find the map '{mapPath}'.", mapPath);

        if (!_files.TryRead(scriptPath, out var script))
        {
            script = DefaultLevelScript.ToArray();
            _files.Set(scriptPath, script);
        }

        return new LevelSetup(mapPath, MapResourceBuilder.Parse(mapData), LevelScriptReader.Parse(script, _gameFolder, _objects.ScriptVersion));
    }
}
