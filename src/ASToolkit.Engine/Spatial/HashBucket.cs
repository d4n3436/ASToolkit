using System.Numerics;

namespace ASToolkit.Engine;

internal sealed class HashBucket
{
    private readonly SpriteList _sprites = new();
    private HashEntry[] _entries = [];

    public int Count => _sprites.Count;

    public ReadOnlySpan<Sprite> Sprites => _sprites.Items;

    public ReadOnlySpan<HashEntry> Entries => _entries;

    public Sprite this[int index] => _sprites[index];

    public void Insert(Sprite sprite, Vector2 position)
    {
        _sprites.Insert(sprite);

        if (_entries.Length < _sprites.Count)
        {
            Array.Resize(ref _entries, Math.Max(_sprites.Count, _entries.Length * 2));
        }

        _entries[_sprites.Count - 1] = new HashEntry(position, sprite.Vid.Half);
    }

    public bool Delete(Sprite sprite)
    {
        for (int index = _sprites.Count - 1; index >= 0; index--)
        {
            if (_sprites[index] != sprite)
                continue;

            _entries[index] = _entries[_sprites.Count - 1];
            _sprites.Delete(sprite);

            return true;
        }

        return false;
    }

    public void UpdatePosition(Sprite sprite, Vector2 position)
    {
        for (int index = _sprites.Count - 1; index >= 0; index--)
        {
            if (_sprites[index] != sprite)
                continue;

            _entries[index] = _entries[index] with { Position = position };

            return;
        }
    }

    public bool UpdateHalf(Vid vid)
    {
        bool isFound = false;
        for (int index = _sprites.Count - 1; index >= 0; index--)
        {
            if (_sprites[index].Vid == vid)
            {
                _entries[index] = _entries[index] with { Half = vid.Half };
                isFound = true;
            }
        }

        return isFound;
    }

    public bool UpdateHalf(Sprite sprite)
    {
        for (int index = _sprites.Count - 1; index >= 0; index--)
        {
            if (_sprites[index] != sprite)
                continue;

            _entries[index] = _entries[index] with { Half = sprite.Vid.Half };

            return true;
        }

        return false;
    }
}
