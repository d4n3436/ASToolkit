using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Engine;

internal sealed class Message
{
    private const float ScreenDepth = 2000;
    private const float MarkerIndent = 10;
    private const int MessageSound = 0x6a;
    private const int DefaultLineStep = -1;
    private const int MaxLines = 45;

    private static readonly Vector2 NoTarget = new(-999999f);
    private static readonly Vector2 Unset = new(-1);
    private readonly Map _map;
    private readonly KnownObject _lineId;
    private readonly KnownObject _markerId;
    private readonly int _count;
    private readonly int _idleTime;
    private readonly Sprite?[] _lines;
    private readonly Sprite?[] _markers;
    private readonly Vector2[] _targets;
    private readonly List<PendingMessage> _pending = [];
    private int _shownAt;

    [EngineRoutine(0x0042e120)]
    public Message(Map map, KnownObject lineId, KnownObject markerId, Vector2 origin, int count, int idleTime)
    {
        _map = map;
        _count = count;
        _idleTime = idleTime;
        _lineId = lineId;
        _markerId = markerId;
        Origin = origin;
        LineStep = DefaultLineStep;
        _lines = new Sprite?[MaxLines];
        _markers = new Sprite?[MaxLines];
        _targets = new Vector2[MaxLines];
    }

    public Vector2 Origin { get; set; }

    public int LineStep { get; set; }

    [EngineRoutine(0x0042e230)]
    public void Clear()
    {
        for (int i = 0; i < _count; i++)
        {
            if (_lines[i] is not null)
            {
                Map.DeleteSprite(_lines[i]!);
            }

            _lines[i] = null;

            if (_markers[i] is not null)
            {
                Map.DeleteSprite(_markers[i]!);
            }

            _markers[i] = null;
        }
    }

    [EngineRoutine(0x0042e280)]
    public void DeletePointerToSprite(Sprite removed)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_lines[i] == removed)
            {
                _lines[i] = null;
            }

            if (_markers[i] == removed)
            {
                _markers[i] = null;
            }
        }
    }

    [EngineRoutine(0x0042e2c0)]
    public void Tact()
    {
        int lineHeight = GetLineHeight();

        for (int index = 0; index < _pending.Count; index++)
        {
            var message = _pending[index];

            if ((uint)_map.FrameTime < (uint)message.Time)
            {
                _pending[index] = message with { Time = message.Time - _map.CurrentTime + _map.Session.PreviousCurrentTime };
                continue;
            }

            Put(message.Text, message.Target);
            _pending.RemoveAt(index);
            index--;
        }

        if ((uint)(_map.CurrentTime - _shownAt) > (uint)_idleTime)
        {
            Shift();
            _shownAt = _map.CurrentTime;
        }

        if (!_map.Menu.Clicks.HasFlag(MenuClicks.Left) || (KnownObject)_map.Menu.GetIdUnderCursor() != _markerId)
            return;

        var clicked = _map.Menu.Current!;

        int i = (int)(clicked.Position.Y - clicked.Position.Z - _map.Shift.Y - _map.Session.Graphics.Viewport.Top) / lineHeight;

        if (_targets[i] != NoTarget)
        {
            _map.SetShiftCoordinates(_targets[i], ShiftMove.Smooth);
        }
    }

    [EngineRoutine(0x0042e4a0)]
    public void Put(ReadOnlyMemory<byte> text, Vector2 target)
    {
        int lineHeight = GetLineHeight();

        if (text.IsEmpty)
            return;

        _shownAt = _map.CurrentTime;
        if (_lines[_count - 1] is not null)
        {
            Shift();
        }

        float bottom = _map.Session.Graphics.Viewport.Top + (_count - 1) * lineHeight;
        if (_lines[_count - 1] is null)
        {
            var position = new Vector3(Origin.X, bottom + Origin.Y + ScreenDepth, ScreenDepth);
            _lines[_count - 1] = _map.CreateSprite(FindVid(_lineId), position, default);
        }

        var line = _lines[_count - 1];
        if (line is not null)
        {
            ((SText)line).SetText(text);
        }

        _targets[_count - 1] = target;
        if (target != Unset)
        {
            int halfLine = lineHeight / 2;
            var position = new Vector3(Origin.X - MarkerIndent, bottom + halfLine + Origin.Y + ScreenDepth, ScreenDepth);
            _markers[_count - 1] = _map.CreateSprite(FindVid(_markerId), position, default);
        }

        _map.Sound.PlaySfx(MessageSound, 0, Sound.FullLoudness);
    }

    [EngineRoutine(0x0042e6a0)]
    private void Shift()
    {
        int lineHeight = GetLineHeight();
        Remove(_lines, 0);
        Remove(_markers, 0);
        for (int i = 1; i < _count; i++)
        {
            var marker = _markers[i];

            if (marker is null)
                continue;

            MoveOneLine(marker, lineHeight);
            _markers[i - 1] = marker;
            _targets[i - 1] = _targets[i];
            _markers[i] = null;
        }

        for (int i = 1; i < _count; i++)
        {
            var line = _lines[i];

            if (line is null)
                continue;

            MoveOneLine(line, lineHeight);
            _lines[i - 1] = line;
            _lines[i] = null;
        }
    }

    private static void Remove(Sprite?[] sprites, int index)
    {
        var sprite = sprites[index];
        if (sprite is not null)
        {
            Map.DeleteSprite(sprite);
        }

        sprites[index] = null;
    }

    private void MoveOneLine(Sprite sprite, int lineHeight) =>
        sprite.ChangeCoor(sprite.Position with { Y = LineStep * lineHeight + sprite.Position.Y });

    private int GetLineHeight() => FindVid(_lineId).FrameSize.Height + 1;

    private Vid FindVid(KnownObject id) => _map.FindVid(id) ?? _map.EmptyVid;
}
