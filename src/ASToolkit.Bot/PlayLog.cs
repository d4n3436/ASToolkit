using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed class PlayLog
{
    private readonly HashSet<Sprite> _dead = new(ReferenceEqualityComparer.Instance);
    private readonly PickupTracker _pickups;
    private readonly List<KnownObject> _taken = [];
    private bool _doorsLocked;
    private bool _fencesUp;
    private Sprite? _player;

    public PlayLog(Map map)
    {
        _doorsLocked = map.DoorsLocked;
        _fencesUp = map.FencesUp;
        Timeline = new ScriptTimeline(map.DoorsLocked, null, null, null);
        MinHealth = int.MaxValue;
        _pickups = new PickupTracker(map);
    }

    public int Kills { get; private set; }

    public int Respawns { get; private set; }

    public int MinHealth { get; private set; }

    public ScriptTimeline Timeline { get; private set; }

    public IReadOnlyList<KnownObject> TakenPickups => _taken;

    public void UpdateLog(Map map)
    {
        var player = map.Flagman(0);
        if (player is not null)
        {
            if (player != _player)
            {
                if (_player is { IsAlive: false })
                {
                    Respawns++;
                    MinHealth = Math.Min(MinHealth, 0);
                }

                _player = player;
            }

            MinHealth = Math.Min(MinHealth, player.Hp);
        }

        UpdateTimeline(map);
        UpdatePickups();
        foreach (var sprite in map.Monsters)
        {
            if (sprite is { IsBody: false, Animation: >= SpriteAnimation.Death } && _dead.Add(sprite))
            {
                Kills++;
            }
        }
    }

    private void UpdateTimeline(Map map)
    {
        if (_doorsLocked != map.DoorsLocked)
        {
            _doorsLocked = map.DoorsLocked;
            Timeline = _doorsLocked
                ? Timeline with { BlackoutAt = Timeline.BlackoutAt ?? map.CurrentTime }
                : Timeline with { DoorsOpenedAt = Timeline.DoorsOpenedAt ?? map.CurrentTime };
        }

        if (_fencesUp && !map.FencesUp)
        {
            _fencesUp = false;
            Timeline = Timeline with { FencesDownAt = map.CurrentTime };
        }
    }

    private void UpdatePickups()
    {
        foreach (var pickup in _pickups.Removed)
        {
            if (!PickupTracker.WasTaken(pickup))
                continue;

            _taken.Add(pickup.Vid.Id);
        }
    }
}
