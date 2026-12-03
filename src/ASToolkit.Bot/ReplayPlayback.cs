using System.Drawing;
using ASToolkit.Analysis.Scripting;
using System.Runtime.InteropServices;
using ASToolkit.Bot.Rendering;
using ASToolkit.Engine;
using ASToolkit.Formats;
using SixLabors.ImageSharp.PixelFormats;

namespace ASToolkit.Bot;

/// <summary>
/// Represents the playback of a recorded playthrough of one level.
/// </summary>
public sealed class ReplayPlayback
{
    private const int FrameInterval = 100;
    private const int MaxCursorStackPixels = 4096;
    private const int CursorAlphaShift = 24;
    private const int DrawnLead = 1100;

    private readonly Playthrough _play;
    private readonly GameLevel _level;
    private readonly CampaignState _state;
    private readonly int[] _frameTimes;
    private readonly FramePacer _pacer;
    private Map _map;
    private bool _isStepped;
    private int _shownTime;
    private Bgra32[] _rendered = [];
    private int _renderedTime;

    private ReplayPlayback(Playthrough play, GameLevel level, CampaignState state, PlaythroughResult result)
    {
        _play = play;
        _pacer = new FramePacer(play.FrameTimes);
        _level = level;
        Result = result;
        _state = state;

        _map = LoadMapAndDemo();
        int[] times = _map.EnumerateDemoFrameTimes().ToArray();

        _frameTimes = times
            .DistinctBy(time => time / FrameInterval)
            .Append(times.Length > 0 ? times[^1] : 0)
            .Distinct()
            .ToArray();
    }

    /// <summary>
    /// Gets the outcome of the playthrough, including its demo.
    /// </summary>
    public PlaythroughResult Result { get; }

    /// <summary>
    /// Gets the number of steps of the playthrough.
    /// </summary>
    public int FrameCount => _frameTimes.Length;

    /// <summary>
    /// Gets the size of the frames, equal to the screen size.
    /// </summary>
    public Size FrameSize => _map.Session.Graphics.Screen!.Size;

    /// <summary>
    /// Gets the sound state of the map.
    /// </summary>
    public Sound Sound => _map.Sound;

    /// <summary>
    /// Gets the real time of the map, in milliseconds.
    /// </summary>
    public uint RealCurrentTime => _map.RealCurrentTime;

    /// <summary>
    /// Plays a map of a game folder with the bot as the opening level of a campaign and records the run.
    /// </summary>
    /// <param name="game">The game folder.</param>
    /// <param name="level">The level to play.</param>
    /// <param name="objects">The object table of the game.</param>
    /// <returns>The playback of the recorded run.</returns>
    /// <exception cref="FileNotFoundException">The game folder doesn't have the common table script.</exception>
    public static ReplayPlayback PlayAndRecord(string game, GameLevel level, ObjectTable objects)
    {
        string tablePath = GamePath.Resolve(game, GameTable.CommonPath) ?? throw new FileNotFoundException($"Could not find file '{GameTable.CommonPath}'.", GameTable.CommonPath);
        var table = GameTable.Load(tablePath);
        var play = new Playthrough(game, objects, table);
        var state = CreateState(level, table);
        var result = play.PlayCampaign([level], [], 1, state, record: true).Levels[0];

        return new ReplayPlayback(play, level, state, result);
    }

    /// <summary>
    /// Gets the time of a step of the playthrough.
    /// </summary>
    /// <param name="index">The index of the step, clamped to the valid range of steps.</param>
    /// <returns>The time of the step, in milliseconds.</returns>
    public int GetFrameTime(int index) => _frameTimes[Math.Clamp(index, 0, _frameTimes.Length - 1)];

    /// <summary>
    /// Writes the current frame of the run, with the system cursor drawn at the run's cursor position.
    /// </summary>
    /// <param name="pixels">The pixels of the frame, row by row, at least <see cref="FrameSize"/> of them.</param>
    /// <returns><see langword="true"/> if the pixels were written; <see langword="false"/> if <paramref name="pixels"/> already has that frame.</returns>
    public bool RenderFrame(Bgra32[] pixels)
    {
        if (_rendered == pixels && _renderedTime == _shownTime)
            return false;

        var screen = _map.Session.Graphics.Screen!;
        screen.CopyTo(pixels);

        var size = screen.Size;

        var point = _map.Input.Cursor - _map.ViewCenter + (size / 2f).ToVector2();
        DrawCursor(_map.Mouse!.ShownCursorImage, pixels.AsSpan(0, size.Width * size.Height), size, Point.Round(new PointF(point)));
        _rendered = pixels;
        _renderedTime = _shownTime;
        return true;
    }

    /// <summary>
    /// Attempts to step the run one frame toward a time, restarting the run first if the time is earlier than the current one.
    /// </summary>
    /// <param name="time">The time to step toward, in milliseconds.</param>
    /// <param name="isFull">When this method returns, <see langword="true"/> if the frame was stepped in full; <see langword="false"/> if it was stepped quickly because it is well before <paramref name="time"/>.</param>
    /// <returns><see langword="true"/> if a frame was stepped; <see langword="false"/> if the run is already at <paramref name="time"/> or has ended.</returns>
    public bool TryStepToward(int time, out bool isFull)
    {
        isFull = false;

        if (_isStepped && _shownTime > time)
        {
            _map = LoadMapAndDemo();
        }

        if (!_map.TryGetNextDemoTime(out int next) || next > time)
            return false;

        isFull = next >= time - DrawnLead;

        return StepFrame(!isFull);
    }

    private static CampaignState CreateState(GameLevel level, GameTable table)
    {
        var rewards = table.GetArray(GameTable.GetLevelMoneyName(level.Type));
        int money = CampaignState.StartingMoney + (level.Number > 1 && level.Number <= rewards.Count ? rewards[level.Number - 1] : 0);
        return CampaignState.CreateInitial(money);
    }

    private Map LoadMapAndDemo()
    {
        _isStepped = false;
        _shownTime = 0;
        _rendered = [];
        var map = _play.LoadReplay([_level], [], 1, _state, true, null, 0, Result);
        _pacer.Restart();
        map.Session.Graphics.Screen = new Screen(map.ScreenPixelSize, true);

        return map;
    }

    private bool StepFrame(bool isAimOnly)
    {
        uint realTime = _map.TryGetNextDemoTime(out int next) ? _map.RealCurrentTime + (uint)(next - _map.CurrentTime) : _pacer.TakeNextRealTime(_map);
        bool isQuitting;

        if (isAimOnly)
        {
            isQuitting = _map.StepAimed(realTime);
        }
        else
        {
            _map.PostNextDemoMouse(out _);
            isQuitting = _map.TactAt(realTime);
        }

        if (isQuitting || !_map.IsPlayingDemo)
            return false;

        _isStepped = true;
        _shownTime = _map.CurrentTime;

        return true;
    }

    private static void DrawCursor(CursorImage cursor, Span<Bgra32> pixels, Size frame, Point hotspot)
    {
        if (!cursor.IsValid)
            return;

        var size = cursor.Size;
        int count = size.Width * size.Height;
        var image = count <= MaxCursorStackPixels ? stackalloc uint[count] : new uint[count];
        cursor.CopyTo(image);
        var target = MemoryMarshal.Cast<Bgra32, uint>(pixels);
        var corner = hotspot - new Size(cursor.Hotspot);
        for (int row = 0; row < size.Height; row++)
        {
            for (int column = 0; column < size.Width; column++)
            {
                var point = corner + new Size(column, row);
                uint color = image[row * size.Width + column];

                if (color >> CursorAlphaShift != 0 && point.X >= 0 && point.X < frame.Width && point.Y >= 0 && point.Y < frame.Height)
                {
                    target[point.Y * frame.Width + point.X] = color;
                }
            }
        }
    }
}
