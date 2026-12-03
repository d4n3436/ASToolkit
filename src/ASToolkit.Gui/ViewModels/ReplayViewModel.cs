using System.Diagnostics;
using System.Drawing;
using ASToolkit.Audio;
using ASToolkit.Bot;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Gui.Core;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SixLabors.ImageSharp.PixelFormats;

namespace ASToolkit.Gui.ViewModels;

/// <summary>
/// Represents the live playback of the bot's run through the map open in the viewer, seen through the game's camera.
/// </summary>
public sealed partial class ReplayViewModel : ViewModelBase, IDisposable
{
    private const int Inaudible = -1;
    private static readonly TimeSpan SlowRender = TimeSpan.FromMilliseconds(100);
    private readonly Stopwatch _clock = new();
    private readonly SemaphoreSlim _drawRequest = new(0, 1);
    private readonly AsyncRelayCommand _drawLoop;

    private ReplayPlayback? _playback;
    private Bgra32[] _pixels = [];
    private WriteableBitmap? _front;
    private WriteableBitmap? _back;
    private int _time;
    private int _baseTime;
    private bool _isSeeking;

    private SoundOutput? _sound;
    private volatile int _audibleGeneration = Inaudible;
    private int _generation;
    private bool _isResyncDue;
    private bool _isShown;

    public ReplayViewModel()
    {
        _drawLoop = new AsyncRelayCommand(RunDrawLoopAsync);
    }

    /// <summary>
    /// Gets or sets the viewer with the game and map played by the bot.
    /// </summary>
    public MapViewerViewModel? Source { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Open a map in the viewer, then run the bot here";

    [ObservableProperty]
    public partial bool IsReady { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; }

    [ObservableProperty]
    public partial int FrameIndex { get; set; }

    [ObservableProperty]
    public partial int FrameCount { get; set; }

    [ObservableProperty]
    public partial float Speed { get; set; } = 1;

    [ObservableProperty]
    public partial Bitmap? Frame { get; set; }

    private bool IsAtNormalSpeed => Speed.IsExactly(1);

    [RelayCommand]
    public async Task RunAsync()
    {
        string? game = Source?.GameFolder;
        string? map = Source?.SelectedMap;
        var objects = Source?.Objects;
        if (game is null || map is null || objects is null)
        {
            Status = "Open a map in the viewer first";
            return;
        }

        if (!GameLevel.TryParse(map, out var level))
        {
            Status = $"{map} is not a level of the game";
            return;
        }

        if (GamePath.Resolve(game, level.MapPath) is null || GamePath.Resolve(game, Path.ChangeExtension(level.MapPath, ".lgc")) is null)
        {
            Status = $"Could not play the map because {map} or its script is missing from the game folder";
            return;
        }

        IsPlaying = false;
        Status = $"Playing {map}...";
        _playback = await Task.Run(() => ReplayPlayback.PlayAndRecord(game, level, objects));
        _sound?.Dispose();
        _sound = new SoundOutput(game, objects.Sounds);
        BeginResync();
        var result = _playback.Result;
        FrameCount = _playback.FrameCount;
        FrameIndex = 0;
        _time = 0;
        _baseTime = 0;
        IsReady = true;
        IsPlaying = _playback.FrameCount > 0;
        _clock.Restart();
        Status = $"{(result.Survived ? "survived" : "died")}  progress {result.Progress:P0}  kills {result.Kills}  {_playback.FrameCount} frames";
        DrawFrame();
    }

    /// <summary>
    /// Shows the frame for the playback clock's current time.
    /// </summary>
    public void Tick()
    {
        _isShown = true;
        if (!IsPlaying || _playback is null || _playback.FrameCount == 0)
        {
            return;
        }

        _time = Math.Min(_playback.GetFrameTime(_playback.FrameCount - 1), _baseTime + (int)(_clock.ElapsedMilliseconds * Speed));
        int index = FrameIndex;
        while (index < _playback.FrameCount - 1 && _playback.GetFrameTime(index + 1) <= _time)
        {
            index++;
        }

        if (index != FrameIndex)
        {
            _isSeeking = true;
            FrameIndex = index;
            _isSeeking = false;
        }

        DrawFrame();
        if (index >= _playback.FrameCount - 1)
        {
            _time = _playback.GetFrameTime(index);
            IsPlaying = false;
        }
    }

    /// <summary>
    /// Stops the sound until the playback is shown again.
    /// </summary>
    public void SilenceSound()
    {
        _isShown = false;
        BeginResync();
    }

    /// <summary>
    /// Closes the audio device.
    /// </summary>
    public void Dispose()
    {
        _audibleGeneration = Inaudible;
        _sound?.Dispose();
        _sound = null;
    }

    partial void OnFrameIndexChanged(int value)
    {
        if (_isSeeking)
        {
            return;
        }

        if (_playback is not null && _playback.FrameCount > 0)
        {
            _time = _playback.GetFrameTime(value);
            _baseTime = _time;
            _clock.Restart();
        }

        BeginResync();
        DrawFrame();
    }

    partial void OnSpeedChanged(float value)
    {
        _baseTime = _time;
        _clock.Restart();
        BeginResync();
    }

    partial void OnIsPlayingChanged(bool value) => BeginResync();

    private void DrawFrame()
    {
        if (_drawLoop.ExecutionTask is null)
        {
            _drawLoop.Execute(null);
        }

        if (_drawRequest.CurrentCount == 0)
        {
            _drawRequest.Release();
        }
    }

    private void BeginResync()
    {
        _audibleGeneration = Inaudible;
        _isResyncDue = true;

        if (_sound is not null)
        {
            _generation = _sound.Silence();
        }
    }

    private async Task RunDrawLoopAsync()
    {
        while (true)
        {
            await _drawRequest.WaitAsync();
            await DrawFrameAsync();
        }
    }

    private async Task DrawFrameAsync()
    {
        var playback = _playback;
        if (playback is null || playback.FrameCount == 0)
        {
            return;
        }

        var buffer = playback.FrameSize;

        if (_pixels.Length != buffer.Width * buffer.Height)
        {
            _pixels = new Bgra32[buffer.Width * buffer.Height];
        }

        var pixels = _pixels;
        int time = _time;
        var sound = _sound;
        int generation = _generation;
        bool isResyncing = _isResyncDue && _isShown && IsPlaying && IsAtNormalSpeed;
        long started = Stopwatch.GetTimestamp();
        bool isWritten = await Task.Run(() =>
        {
            while (playback.TryStepToward(time, out bool isFull))
            {
                int audible = _audibleGeneration;

                if (isFull && audible != Inaudible)
                {
                    sound?.Sync(playback.Sound, playback.RealCurrentTime, false, audible);
                }
            }

            bool written = playback.RenderFrame(pixels);

            if (isResyncing)
            {
                sound?.Sync(playback.Sound, playback.RealCurrentTime, true, generation);
            }

            return written;
        });

        if (Stopwatch.GetElapsedTime(started) > SlowRender && playback == _playback)
        {
            _time = time;
            _baseTime = time;
            _clock.Restart();
        }

        if (isWritten && playback == _playback)
        {
            Frame = CreateFrameBitmap(buffer);
        }

        if (isResyncing && generation == _generation && sound == _sound && playback == _playback)
        {
            _isResyncDue = false;
            _audibleGeneration = generation;
        }
    }

    private WriteableBitmap CreateFrameBitmap(Size size)
    {
        var bitmap = _back;
        if (bitmap is null || bitmap.PixelSize.Width != size.Width || bitmap.PixelSize.Height != size.Height)
        {
            bitmap?.Dispose();
            bitmap = BitmapConversion.CreateOpaque(new Avalonia.PixelSize(size.Width, size.Height));
        }

        BitmapConversion.Write(bitmap, _pixels);
        _back = _front;
        _front = bitmap;
        return bitmap;
    }
}
