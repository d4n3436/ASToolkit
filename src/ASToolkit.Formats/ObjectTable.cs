using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace ASToolkit.Formats;

/// <summary>
/// Provides the entries of objects.res by ID.
/// </summary>
public sealed class ObjectTable
{
    private static readonly GameObject DefaultObject = default;
    private static readonly int BodySize = Unsafe.SizeOf<GameObject>();
    private static readonly int AlienShooterBodySize = Unsafe.SizeOf<AlienShooterGameObject>();
    private static readonly int ZombieShooterBodySize = Unsafe.SizeOf<ZombieShooterGameObject>();
    private static readonly int ZombieShooter2BodySize = Unsafe.SizeOf<ZombieShooter2GameObject>();
    private static readonly int WeaponSize = Unsafe.SizeOf<WeaponRecord>();
    private static readonly int AlienShooterWeaponSize = Unsafe.SizeOf<AlienShooterWeaponRecord>();
    private static readonly int[] BodySizes = [AlienShooterBodySize, ZombieShooterBodySize, BodySize, ZombieShooter2BodySize];
    private readonly Dictionary<KnownObject, ObjectEntry> _entries;
    private readonly WeaponRecord[] _weapons;
    private readonly SfxRecord[] _sounds;

    private ObjectTable(Dictionary<KnownObject, ObjectEntry> entries, int objectSize, bool isAlienShooter2, WeaponRecord[] weapons, SfxRecord[] sounds)
    {
        ObjectSize = objectSize;
        _weapons = weapons;
        _sounds = sounds;
        _entries = entries;
        IsAlienShooter2 = isAlienShooter2;
    }

    /// <summary>
    /// Gets the size in bytes of the object record that follows each entry's name.
    /// </summary>
    public int ObjectSize { get; }

    /// <summary>
    /// Gets the path of objects.res the table was read from.
    /// </summary>
    public string Path { get; private init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the table has the longer entries of Alien Shooter 2.
    /// </summary>
    public bool IsAlienShooter2 { get; }

    /// <summary>
    /// Gets the version of the script language used by the game.
    /// </summary>
    public ScriptVersion ScriptVersion => IsAlienShooter2 ? ScriptVersion.AlienShooter2 : ScriptVersion.AlienShooter;

    /// <summary>
    /// Gets the ID of every entry.
    /// </summary>
    public IReadOnlyCollection<KnownObject> Ids => _entries.Keys;

    /// <summary>
    /// Gets the sounds of the SFX chunk, empty for games other than Alien Shooter.
    /// </summary>
    public IReadOnlyList<SfxRecord> Sounds => _sounds;

    /// <summary>
    /// Gets the number of weapon records.
    /// </summary>
    public int WeaponCount => _weapons.Length;

    /// <summary>
    /// Gets the gravity of falling objects in pixels per second squared.
    /// </summary>
    public float Gravitation { get; private init; }

    /// <summary>
    /// Gets the second gravity in pixels per second squared.
    /// </summary>
    public float Gravitation2 { get; private init; }

    /// <summary>
    /// Gets the fastest scroll speed of the camera along each axis in pixels per second.
    /// </summary>
    public Vector2 ScrollSpeed { get; private init; }

    /// <summary>
    /// Gets the time in milliseconds the cursor must rest before a mouse tip shows.
    /// </summary>
    public int HoverDelay { get; private init; }

    /// <summary>
    /// Gets the script gamma of the selected unit, or zero if there isn't one.
    /// </summary>
    public uint SelectedGamma { get; private init; }

    /// <summary>
    /// Gets the script gamma of an army 1 object under the cursor, or zero if there isn't one.
    /// </summary>
    public uint HoveredEnemyGamma { get; private init; }

    /// <summary>
    /// Gets the script gamma of any other object under the cursor, or zero if there isn't one.
    /// </summary>
    public uint HoveredGamma { get; private init; }

    /// <summary>
    /// Gets the entry with the given ID.
    /// </summary>
    /// <param name="id">The ID of the entry.</param>
    /// <returns>A read-only reference to the entry.</returns>
    /// <exception cref="KeyNotFoundException">The table doesn't contain an entry with the ID.</exception>
    public ref readonly GameObject this[KnownObject id] => ref GetEntry(id).Object;

    /// <summary>
    /// Reads objects.res.
    /// </summary>
    /// <param name="path">The path of objects.res.</param>
    /// <returns>The table of the entries.</returns>
    public static ObjectTable Load(string path) => Load(File.ReadAllBytes(path), path);

    /// <summary>
    /// Reads the contents of objects.res.
    /// </summary>
    /// <param name="contents">The contents of the file.</param>
    /// <param name="path">The path the file was read from, kept as the table's <see cref="Path"/>.</param>
    /// <returns>The table of the entries.</returns>
    public static ObjectTable Load(ReadOnlyMemory<byte> contents, string path)
    {
        var container = new ResContainer(contents);
        var records = container.Chunks.First().Records;
        int bodySize = FindBodySize(records.First().Span);
        bool anyExtended = bodySize == BodySize || bodySize == ZombieShooter2BodySize;
        var entries = new Dictionary<KnownObject, ObjectEntry>();
        foreach (var memory in records)
        {
            var record = memory.Span;
            var id = (KnownObject)MemoryMarshal.AsRef<int>(record);
            int nameEnd = record[4..].IndexOf((byte)0) + 4;
            int bodyStart = nameEnd + 1;
            int pathStart = bodyStart + bodySize;
            var body = record[bodyStart..pathStart];

            var obj = ReadObject(body, bodySize);
            entries[id] = new ObjectEntry(obj, GameTextEncoding.Cyrillic.GetString(record[4..nameEnd]),
                Encoding.ASCII.GetString(record[pathStart..^1]));
        }

        var data = container.Chunks.First(chunk => chunk.Tag.Span.SequenceEqual("CNST"u8)).Records.First();
        var constants = MemoryMarshal.AsRef<ObjectConstants>(data.Span);
        var sounds = bodySize == AlienShooterBodySize ? ReadRecords(container, "SFX "u8).Select(record => new SfxRecord(record)).ToArray() : [];
        return new ObjectTable(entries, bodySize, anyExtended, ReadWeapons(container), sounds)
        {
            Path = path,
            Gravitation = constants.Gravitation,
            Gravitation2 = constants.Gravitation2,
            ScrollSpeed = constants.ScrollSpeed,
            HoverDelay = constants.HoverDelay,
            SelectedGamma = constants.SelectedGamma,
            HoveredEnemyGamma = constants.HoveredEnemyGamma,
            HoveredGamma = constants.HoveredGamma
        };
    }

    /// <summary>
    /// Determines whether the table has an entry with the given ID.
    /// </summary>
    /// <param name="id">The ID of the entry.</param>
    /// <returns><see langword="true"/> if the table has an entry with the ID; otherwise, <see langword="false"/>.</returns>
    public bool Contains(KnownObject id) => _entries.ContainsKey(id);

    /// <summary>
    /// Gets the entry with the given ID, or the default entry if the table doesn't contain one.
    /// </summary>
    /// <param name="id">The ID of the entry.</param>
    /// <returns>A read-only reference to the entry, or to the default entry.</returns>
    public ref readonly GameObject GetValueOrDefault(KnownObject id)
    {
        ref readonly var entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, id);
        return ref Unsafe.IsNullRef(in entry) ? ref DefaultObject : ref entry.Object;
    }

    /// <summary>
    /// Returns the name of an entry.
    /// </summary>
    /// <param name="id">The ID of the entry.</param>
    /// <returns>The name of the entry.</returns>
    public string GetName(KnownObject id) => GetEntry(id).Name;

    /// <summary>
    /// Returns the sprite file of an entry.
    /// </summary>
    /// <param name="id">The ID of the entry.</param>
    /// <returns>The sprite file of the entry.</returns>
    public string GetPath(KnownObject id) => GetEntry(id).Path;

    /// <summary>
    /// Attempts to get the weapon record an object points at, or the first record for an index past the last.
    /// </summary>
    /// <param name="obj">The object.</param>
    /// <param name="weapon">The weapon record if the table has weapon records; otherwise, the default record.</param>
    /// <returns><see langword="true"/> if the table has weapon records; <see langword="false"/> if the table's weapon records use an unknown layout.</returns>
    public bool TryGetWeapon(in GameObject obj, out WeaponRecord weapon)
    {
        weapon = _weapons.Length == 0 ? default : _weapons[obj.WeaponIndex >= 0 && obj.WeaponIndex < _weapons.Length ? obj.WeaponIndex : 0];
        return _weapons.Length > 0;
    }

    /// <summary>
    /// Reads an object record of this table's size.
    /// </summary>
    /// <param name="body">The bytes of the record, <see cref="ObjectSize"/> long.</param>
    /// <returns>The object record.</returns>
    public GameObject ReadObject(ReadOnlySpan<byte> body) => ReadObject(body, ObjectSize);

    private static GameObject ReadObject(ReadOnlySpan<byte> body, int bodySize)
    {
        if (bodySize == AlienShooterBodySize)
            return new GameObject(MemoryMarshal.AsRef<AlienShooterGameObject>(body));

        if (bodySize == ZombieShooterBodySize)
            return new GameObject(MemoryMarshal.AsRef<ZombieShooterGameObject>(body));

        if (bodySize == ZombieShooter2BodySize)
            return new GameObject(MemoryMarshal.AsRef<ZombieShooter2GameObject>(body));

        return MemoryMarshal.AsRef<GameObject>(body);
    }

    private static List<ReadOnlyMemory<byte>> ReadRecords(ResContainer container, ReadOnlySpan<byte> tag)
    {
        var records = new List<ReadOnlyMemory<byte>>();
        foreach (var chunk in container.Chunks)
        {
            if (chunk.Tag.Span.SequenceEqual(tag))
            {
                records.AddRange(chunk.Records);
            }
        }

        return records;
    }

    private static WeaponRecord[] ReadWeapons(ResContainer container)
    {
        foreach (var chunk in container.Chunks)
        {
            if (!chunk.Tag.Span.SequenceEqual("WEAP"u8))
                continue;

            var records = chunk.Records.ToArray();
            if (records.All(record => record.Length == AlienShooterWeaponSize))
                return records.Select(record =>
                {
                    var weapon = MemoryMarshal.AsRef<AlienShooterWeaponRecord>(record.Span);
                    return new WeaponRecord(weapon);
                }).ToArray();

            return records.All(record => record.Length == WeaponSize) ? records.Select(record => MemoryMarshal.AsRef<WeaponRecord>(record.Span)).ToArray() : [];
        }

        return [];
    }

    private static int FindBodySize(ReadOnlySpan<byte> record)
    {
        int nameEnd = record[4..].IndexOf((byte)0) + 4;
        int bodyStart = nameEnd + 1;
        int pathEnd = record.Length - 1;
        foreach (int size in BodySizes)
        {
            if (bodyStart + size < pathEnd && IsPath(record[(bodyStart + size)..pathEnd]))
            {
                return size;
            }
        }

        return BodySize;
    }

    private static bool IsPath(ReadOnlySpan<byte> path)
    {
        foreach (byte b in path)
        {
            if (!(char.IsAsciiLetterOrDigit((char)b) || b is (byte)'\\' or (byte)'/' or (byte)'.' or (byte)'_' or (byte)'-' or (byte)' ' or (byte)'(' or (byte)')'))
                return false;
        }

        return true;
    }

    private ref readonly ObjectEntry GetEntry(KnownObject id)
    {
        ref readonly var entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, id);
        if (Unsafe.IsNullRef(in entry))
        {
            throw new KeyNotFoundException($"Could not find object {id} in the object table.");
        }

        return ref entry;
    }
}
