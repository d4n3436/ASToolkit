using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Numerics;
using ASToolkit.Engine;
using ASToolkit.Formats;
using ASToolkit.Gui.Core;
using ASToolkit.Gui.Models;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ASToolkit.Gui.ViewModels;

/// <summary>
/// Represents the inspector of a sprite picked on the map.
/// </summary>
public partial class SpriteViewModel : ViewModelBase
{
    private const int PreviewSize = 300;
    private const uint Backdrop = 0xff303030;
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(30);

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private Map? _map;
    private Sprite? _sprite;
    private ObjectTable? _objects;
    private KnownObject _recordId;
    private System.Drawing.Rectangle _drawnArea;
    private int _step;

    public SpriteViewModel()
    {
        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += (_, _) => Tick();
    }

    public ObservableCollection<AnimationState> States { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "click on an object to inspect it";

    [ObservableProperty]
    public partial Bitmap? Frame { get; set; }

    [ObservableProperty]
    public partial Avalonia.Size FrameSize { get; set; }

    [ObservableProperty]
    public partial AnimationState? SelectedState { get; set; }

    [ObservableProperty]
    public partial int Direction { get; set; }

    [ObservableProperty]
    public partial int MaxDirection { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; } = true;

    [ObservableProperty]
    public partial string Info { get; set; } = "";

    private ref readonly GameObject Record => ref _objects!.GetValueOrDefault(_recordId);

    /// <summary>
    /// Opens the objects of a game to inspect.
    /// </summary>
    /// <param name="emptyMap">An empty map with the game's objects loaded.</param>
    public void OpenGame(Map emptyMap)
    {
        _timer.Stop();
        _map = emptyMap;
        _sprite = null;
        States.Clear();
        ClearFrame();
        Title = "click on an object to inspect it";
        Info = "";
    }

    /// <summary>
    /// Shows an object, drawn as stored in its sprite file.
    /// </summary>
    /// <param name="objects">The object table of the game.</param>
    /// <param name="id">The object ID.</param>
    /// <param name="direction">The direction to show the object in.</param>
    public void Show(ObjectTable objects, KnownObject id, Angle direction)
    {
        var vid = _map?.FindVid(id);
        if (_sprite is not null)
        {
            _map?.DeleteSprite(_sprite);
        }

        _sprite = vid is null ? null : _map?.CreateSprite(vid, Vector3.Zero, direction);
        _sprite?.ChangeCoor(Vector3.Zero);
        States.Clear();
        if (vid is null || _sprite is null)
        {
            Title = $"{(int)id} is not in the object table";
            ClearFrame();
            return;
        }

        _objects = objects;
        _recordId = vid.RecordId;
        bool hasRecord = objects.Contains(vid.RecordId);
        string recordLine = hasRecord ? $"  class {Record.SpriteClass}  flags 0x{(int)Record.Properties:x}" : "";
        Title = $"{(int)vid.Id}  {vid.Name}\n{vid.Path}{recordLine}\n{vid.FileFrameCount} frames  {vid.FrameSize.Width}x{vid.FrameSize.Height}  {vid.SpriteSpeed} ms";
        if (!hasRecord)
        {
            ClearFrame();
            return;
        }

        for (int state = 0; state < GameObject.StateCount; state++)
        {
            if (Record.FrameCounts[state] > 0)
            {
                States.Add(new AnimationState((SpriteAnimation)state, Record.FrameCounts[state]));
            }
        }

        MaxDirection = Math.Max(0, Record.Directions - 1);
        Direction = direction.GetDirectionIndex(Record.Directions);
        SelectedState = States.FirstOrDefault();
        Restart();
        _timer.Start();
    }

    partial void OnSelectedStateChanged(AnimationState? value) => Restart();

    partial void OnDirectionChanged(int value) => Restart();

    private void Restart()
    {
        _step = 0;
        _clock.Restart();
        _drawnArea = GetDrawnArea();
        ShowFrame();
    }

    private System.Drawing.Rectangle GetDrawnArea()
    {
        if (_map is null || _sprite is null || _sprite.Vid is VidLight || SelectedState is null)
            return System.Drawing.Rectangle.Empty;

        var vid = _sprite.Vid;
        var canvas = SpriteRenderer.GetFrameArea(vid, Vector3.Zero);
        var area = new System.Drawing.Rectangle(canvas.Location + vid.FrameSize / 2, vid.FrameSize);
        int start = Record.GetStateStart(SelectedState.State) + Direction * SelectedState.FrameCount;
        for (int frame = start; frame < start + SelectedState.FrameCount && frame < vid.FileFrameCount; frame++)
        {
            _sprite.Frame = frame;
            var drawn = SpriteRenderer.FindDrawnArea(SpriteRenderer.Draw(_map, _sprite, canvas, Backdrop), Backdrop);
            if (!drawn.IsEmpty)
            {
                area = System.Drawing.Rectangle.Union(area, drawn with { X = canvas.X + drawn.X, Y = canvas.Y + drawn.Y });
            }
        }

        return area;
    }

    private void Tick()
    {
        if (!IsPlaying || SelectedState is null || _sprite is null)
        {
            return;
        }

        int duration = Math.Max(1, Record.GetFrameDuration(SelectedState.State, _sprite.Vid.SpriteSpeed));
        if (_clock.ElapsedMilliseconds >= duration)
        {
            _clock.Restart();
            _step++;
            ShowFrame();
        }
    }

    private void ShowFrame()
    {
        if (_map is null || _sprite is null || SelectedState is null)
        {
            ClearFrame();
            Info = "";
            return;
        }

        var vid = _sprite.Vid;
        int frame = Record.GetStateStart(SelectedState.State) + Direction * SelectedState.FrameCount + _step % SelectedState.FrameCount;
        if (frame >= vid.FileFrameCount)
        {
            ClearFrame();
            Info = $"Frame {frame} is out of range";
            return;
        }

        if (vid is VidLight)
        {
            ClearFrame();
            return;
        }

        var area = _drawnArea.IsEmpty ? SpriteRenderer.GetFrameArea(vid, Vector3.Zero) : _drawnArea;
        _sprite.Frame = frame;
        var screen = SpriteRenderer.Draw(_map, _sprite, area, Backdrop);
        SetFrame(SpriteRenderer.ToBitmap(screen, new System.Drawing.Rectangle(System.Drawing.Point.Empty, area.Size), Backdrop, clearBackdrop: false), area.Size);
        Info = $"Frame {frame} of {vid.FileFrameCount}";
    }

    private void ClearFrame()
    {
        var previous = Frame;
        Frame = null;
        previous?.Dispose();
    }

    private void SetFrame(Bitmap bitmap, System.Drawing.Size size)
    {
        double factor = size.Width > PreviewSize || size.Height > PreviewSize ? Math.Min(PreviewSize / (double)size.Width, PreviewSize / (double)size.Height)
            : Math.Max(1, Math.Min(PreviewSize / size.Width, PreviewSize / size.Height));
        var previous = Frame;
        Frame = bitmap;
        FrameSize = new Avalonia.Size(size.Width * factor, size.Height * factor);
        previous?.Dispose();
    }
}
