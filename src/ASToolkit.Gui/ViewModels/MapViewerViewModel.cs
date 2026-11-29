using System.Collections.ObjectModel;
using System.Numerics;
using ASToolkit.Engine;
using ASToolkit.Formats;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Bot;
using ASToolkit.Gui.Core;
using ASToolkit.Gui.Models;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASToolkit.Gui.ViewModels;

/// <summary>
/// Represents the map viewer of a game folder.
/// </summary>
public partial class MapViewerViewModel : ViewModelBase
{
    private const string ObjectsFile = "objects.res";
    private const string MapsFolder = "Maps";
    private const double HoverDistance = 6;
    private const int LayerCount = 15;

    private readonly Dictionary<string, MapOverlay> _overlays = new(StringComparer.OrdinalIgnoreCase);
    private QuestBook _quests = QuestBook.Empty;
    private string _summary = "";

    public Interaction<FolderPickerOpenOptions, IReadOnlyList<IStorageFolder>> SelectFolderInteraction { get; } = new();

    public ObservableCollection<string> Maps { get; } = [];

    public SpriteViewModel Sprite { get; } = new();

    /// <summary>
    /// Gets the object table of the open game folder, or null when no game folder is open.
    /// </summary>
    public ObjectTable? Objects { get; private set; }

    [ObservableProperty]
    public partial string? GameFolder { get; set; }

    [ObservableProperty]
    public partial string? SelectedMap { get; set; }

    [ObservableProperty]
    public partial Map? Map { get; set; }

    /// <summary>
    /// Gets the lock held while the map is stepped, drawn or searched.
    /// </summary>
    public Lock MapLock { get; } = new();

    [ObservableProperty]
    public partial MapOverlay? Overlay { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<HelperMarker> Helpers { get; set; } = [];

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Open a game folder to view its maps";

    [ObservableProperty]
    public partial bool Animate { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowHelpers { get; set; }

    [ObservableProperty]
    public partial bool ShowScriptMarkers { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowRoute { get; set; } = true;

    private IReadOnlyList<HelperMarker> ShownHelpers => ShowHelpers ? Helpers : [];

    [RelayCommand]
    public async Task SelectGameFolderAsync()
    {
        var folders = await SelectFolderInteraction.HandleAsync(new FolderPickerOpenOptions { Title = "Open the Alien Shooter game folder" });
        string? path = folders.Count >= 1 ? folders[0].TryGetLocalPath() : null;
        if (path is not null)
        {
            await OpenGameAsync(path);
        }
    }

    /// <summary>
    /// Lists the maps of a game folder and opens the given one, or the first one.
    /// </summary>
    /// <param name="folder">The game folder.</param>
    /// <param name="map">The name of the map to open, or null to open the first map.</param>
    /// <returns>A task that completes when the maps are listed.</returns>
    public async Task OpenGameAsync(string folder, string? map = null)
    {
        string? objectsPath = GamePath.Resolve(folder, ObjectsFile);
        if (objectsPath is null)
        {
            Status = $"{folder} has no {ObjectsFile}";
            return;
        }

        var objects = ObjectTable.Load(objectsPath);
        if (objects.IsAlienShooter2)
        {
            Status = $"{folder} is an Alien Shooter 2 folder. Only Alien Shooter maps can be viewed.";
            return;
        }

        Objects = objects;
        Status = $"Loading the objects of {folder}";
        var emptyMap = await Task.Run(() => Playthrough.CreateEmptyMap(folder, objects));
        if (Objects != objects)
            return;

        Sprite.OpenGame(emptyMap);
        _quests = QuestBook.Load(folder);
        _overlays.Clear();
        GameFolder = folder;
        string? mapsPath = GamePath.Resolve(folder, MapsFolder);
        Maps.Clear();
        if (mapsPath is not null)
        {
            foreach (string path in Directory.EnumerateFiles(mapsPath, "*.map", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
            {
                Maps.Add(Path.GetRelativePath(mapsPath, path));
            }
        }

        SelectedMap = Maps.FirstOrDefault(name => string.Equals(name, map, StringComparison.OrdinalIgnoreCase)) ?? Maps.FirstOrDefault();
        if (SelectedMap is null)
        {
            Map = null;
            Status = $"{folder} has no maps";
        }
    }

    [RelayCommand]
    public void Hover(MapPoint point)
    {
        if (Map is null || Objects is null)
        {
            return;
        }

        string position = $"map ({point.Position.X}, {point.Position.Y})";
        string? overlay = DescribeOverlay(new Vector2(point.Position.X, point.Position.Y), point.Zoom);
        if (overlay is not null)
        {
            Status = $"{position}    {overlay}";
            return;
        }

        if (!MapLock.TryEnter())
            return;

        try
        {
            var picked = Pick(Map, ShownHelpers, point.Position);
            Status = picked is null ? $"{position}    {_summary}" : $"{position}    {Describe(picked)}";
        }
        finally
        {
            MapLock.Exit();
        }
    }

    [RelayCommand]
    public async Task SelectAsync(MapPoint point)
    {
        if (Map is null || Objects is null)
            return;

        var picked = await Task.Run(() =>
        {
            lock (MapLock)
            {
                return Pick(Map, ShownHelpers, point.Position);
            }
        });

        if (picked is not null)
        {
            Sprite.Show(Objects, picked.Vid.Id, picked.Direction);
        }
    }

    private static Sprite? Pick(Map map, IReadOnlyList<HelperMarker> helpers, System.Drawing.Point point)
    {
        foreach (var helper in helpers)
        {
            if (IsDrawnAt(map, helper.Sprite, point))
                return helper.Sprite;
        }

        Sprite? baked = null;
        int bakedDepth = -1;
        for (int layer = LayerCount - 1; layer >= 0; layer--)
        {
            foreach (var sprite in map.GetLayer(layer))
            {
                if (sprite is null || IsHidden(sprite) || !IsPlaced(map, sprite) || sprite.Vid == map.HardwareGroundVid || sprite.Vid is VidLight
                    || !SpriteRenderer.Covers(sprite.Vid, sprite.Position, point))
                {
                    continue;
                }

                if (!Map.IsBaked(sprite.Vid))
                {
                    if (SpriteRenderer.IsDrawnAt(map, sprite, point))
                        return sprite;

                    continue;
                }

                int depth = SpriteRenderer.GetDepthAt(map, sprite, point);
                if (depth > bakedDepth)
                {
                    baked = sprite;
                    bakedDepth = depth;
                }
            }
        }

        return baked;
    }

    private static bool IsDrawnAt(Map map, Sprite sprite, System.Drawing.Point point) =>
        sprite.Vid is not VidLight && SpriteRenderer.Covers(sprite.Vid, sprite.Position, point) && SpriteRenderer.IsDrawnAt(map, sprite, point);

    private static HelperMarker AddImage(Map map, HelperMarker helper)
    {
        if (helper.Sprite.Vid is VidLight)
            return helper;

        var area = SpriteRenderer.GetFrameArea(helper.Sprite.Vid, helper.Sprite.Position);
        var screen = SpriteRenderer.Draw(map, helper.Sprite, area, SpriteRenderer.ProbeColor);
        var drawn = SpriteRenderer.FindDrawnArea(screen, SpriteRenderer.ProbeColor);
        if (drawn.IsEmpty)
            return helper;

        return helper with { Image = SpriteRenderer.ToBitmap(screen, drawn, SpriteRenderer.ProbeColor, clearBackdrop: true), ImageOrigin = new Vector2(area.X + drawn.X, area.Y + drawn.Y) };
    }

    private static string Describe(Sprite sprite) =>
        $"object {(int)sprite.Vid.Id} {sprite.Vid.Name} [{sprite.Vid.Path}]    position ({sprite.Position.X:0}, {sprite.Position.Y:0}, {sprite.Position.Z:0})    direction {sprite.Direction}";

    private static bool IsPlaced(Map map, Sprite sprite) => sprite is not SText && sprite != map.Mouse && !map.MenuSprites.Contains(sprite);

    private static bool IsHidden(Sprite sprite) =>
        sprite.IsInvisible || sprite.Vid.IsHidden || sprite is BuiltTerrain && sprite.Vid.Properties.HasFlag(ObjectProperties.InvisibleForEnemy);

    private static void DisposeImages(IReadOnlyList<HelperMarker> helpers)
    {
        foreach (var helper in helpers)
        {
            helper.Image?.Dispose();
        }
    }

    private static List<HelperMarker> GetHelpers(Map map)
    {
        var helpers = new List<HelperMarker>();
        for (int layer = LayerCount - 1; layer >= 0; layer--)
        {
            foreach (var sprite in map.GetLayer(layer))
            {
                if (sprite is not null && IsPlaced(map, sprite) && IsHidden(sprite))
                {
                    helpers.Add(AddImage(map, new HelperMarker(sprite, GetHelperKind(sprite.Vid))));
                }
            }
        }

        return helpers;
    }

    private static HelperKind GetHelperKind(Vid vid) => vid.IsBuiltTerrainClass ? HelperKind.Blocker : vid.Class switch
    {
        SpriteClass.Building => HelperKind.Spawner,
        SpriteClass.Sprite => HelperKind.Trigger,
        _ => HelperKind.Other
    };

    private static MapOverlay CreateOverlay(string name, string mapPath, MapResourceBuilder resource, ObjectTable objects, QuestBook quests)
    {
        string? scriptPath = LevelLogicReader.FindLevelScript(mapPath);
        var logic = LevelLogicReader.Read(mapPath, resource, objects, quests);
        var route = RouteAnalyzer.Analyze(GameLevel.TryParse(name, out var level) ? level : null, resource, scriptPath is null ? new LevelScriptSummary() : LevelScriptReader.Read(scriptPath, objects.ScriptVersion), objects);
        return new MapOverlay { Logic = logic, Route = route, TourRuns = route?.GetTourRuns() ?? [] };
    }

    partial void OnSelectedMapChanged(string? value) => LoadMapCommand.Execute(null);

    partial void OnHelpersChanged(IReadOnlyList<HelperMarker> oldValue, IReadOnlyList<HelperMarker> newValue) => DisposeImages(oldValue);

    private string? DescribeOverlay(Vector2 position, double zoom)
    {
        if (Objects is null)
        {
            return null;
        }

        float reach = (float)(HoverDistance / zoom);
        var helper = ShownHelpers.FirstOrDefault(helper => Vector2.Distance(helper.Sprite.Position.ToDrawPosition(), position) <= reach);
        if (helper is not null)
        {
            return $"{helper.Kind.ToString().ToLowerInvariant()} helper {(int)helper.Sprite.Vid.Id} {helper.Sprite.Vid.Name}    army {helper.Sprite.Army}";
        }

        if (Overlay is null)
        {
            return null;
        }

        if (ShowRoute)
        {
            var step = Overlay.Logic.Progression.Select((step, index) => (Step: step, Index: index))
                .FirstOrDefault(entry => Vector2.Distance(entry.Step.Position.ToDrawPosition(), position) <= reach);
            if (step.Step is not null)
            {
                return $"step {step.Index + 1}: {step.Step.Label}";
            }
        }

        if (!ShowScriptMarkers)
        {
            return null;
        }

        var marker = Overlay.Logic.Markers
            .Where(marker => Vector2.Distance(marker.Position.ToDrawPosition(), position) <= Math.Max(reach, marker.Radius) || Vector2.Distance(marker.Source.ToDrawPosition(), position) <= reach)
            .OrderByDescending(marker => marker.Kind)
            .ThenBy(marker => marker.Radius)
            .FirstOrDefault();
        return marker is null ? null : $"{marker.Kind.ToString().ToLowerInvariant()}: {marker.Label}";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadMapAsync(CancellationToken token)
    {
        string? game = GameFolder;
        string? name = SelectedMap;
        var objects = Objects;
        string? mapsPath = game is null ? null : GamePath.Resolve(game, MapsFolder);
        if (game is null || name is null || objects is null || mapsPath is null)
        {
            return;
        }

        IsLoading = true;
        Status = $"Loading {name}";
        try
        {
            string path = Path.Combine(mapsPath, name);
            IReadOnlyList<HelperMarker> helpers = [];
            var (resource, map) = await Task.Run(() =>
            {
                var loaded = Playthrough.LoadMap(game, objects, path);
                helpers = GetHelpers(loaded);
                return (MapResourceBuilder.Load(path), loaded);
            }, CancellationToken.None);
            
            if (token.IsCancellationRequested)
            {
                DisposeImages(helpers);
                return;
            }

            _summary = $"{resource.Sprites.Count} sprites placed";
            if (!_overlays.TryGetValue(name, out var overlay))
            {
                Overlay = null;
            }

            Map = map;
            Helpers = helpers;
            Status = _summary;
            IsLoading = false;
            if (overlay is null)
            {
                var quests = _quests;
                overlay = await Task.Run(() => CreateOverlay(name, path, resource, objects, quests), CancellationToken.None);
                if (token.IsCancellationRequested)
                {
                    return;
                }

                _overlays[name] = overlay;
            }

            Overlay = overlay;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
        {
            if (!token.IsCancellationRequested)
            {
                Map = null;
                Helpers = [];
                Overlay = null;
                Status = $"{name} cannot be opened: {ex.Message}";
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                IsLoading = false;
            }
        }
    }
}
