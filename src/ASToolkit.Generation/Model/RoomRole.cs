namespace ASToolkit.Generation.Model;

[Flags]
internal enum RoomRole
{
    None = 0,
    Start = 1 << 0,
    Key = 1 << 1,
    GateRoom = 1 << 2,
    Trigger = 1 << 3,
    End = 1 << 4,
    Arena = 1 << 5,
    Closet = 1 << 6,
    Secret = 1 << 7,
    SecondWing = 1 << 8,
    LockedSite = 1 << 9,
    PodWing = 1 << 10,
    Run = 1 << 11,
    Joint = 1 << 12
}
