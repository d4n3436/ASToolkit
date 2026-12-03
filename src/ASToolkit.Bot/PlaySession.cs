using ASToolkit.Engine;

namespace ASToolkit.Bot;

internal sealed class PlaySession
{
    public const int MaxTime = 30 * 60 * 1000;
    public const int StallTime = 240 * 1000;
    private const int GameLost = 3;

    private readonly bool _shouldWinAtTourEnd;
    private readonly EnemyStock _enemies;
    private ProgressMark _mark;
    private bool _hasStarted;

    public PlaySession(Map map, PlayerBot bot, bool winAtTourEnd)
    {
        Map = map;
        Bot = bot;
        _shouldWinAtTourEnd = winAtTourEnd;
        _enemies = new EnemyStock(map);
        Log = new PlayLog(map);
    }

    public Map Map { get; }

    public PlayerBot Bot { get; }

    public bool HasWon { get; private set; }

    public PlayLog Log { get; }

    public bool IsPlaying => Map.ReadScriptNumber("GameState"u8) != GameLost;

    public void PlayToEnd() => PlayUntil(int.MaxValue);

    public void PlayUntil(int time)
    {
        if (!_hasStarted)
        {
            _hasStarted = true;
            _mark = ProgressMark.Create(Map, Bot, _enemies.Count);
            HasWon = ReachedWin();
        }

        while (Map.CurrentTime < MaxTime && Map.CurrentTime - _mark.ProgressedAt < StallTime && IsPlaying && !HasWon && Map.CurrentTime < time)
        {
            Bot.PlayTick();
            Log.UpdateLog(Map);
            _enemies.UpdateStock();
            HasWon = ReachedWin();
            _mark = _mark.UpdateMark(Map, Bot, _enemies.Count);
        }
    }

    private bool ReachedWin() => Map.HasWon || (_shouldWinAtTourEnd && Bot.HasFinished);
}
