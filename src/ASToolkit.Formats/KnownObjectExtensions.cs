using System.Collections.Frozen;
using static ASToolkit.Formats.KnownObject;

namespace ASToolkit.Formats;

/// <summary>
/// Provides the kinds of object IDs that the engine tells apart.
/// </summary>
public static class KnownObjectExtensions
{
    private const int AmmoPickupBase = 300;
    private const int ShotgunSlot = 2;
    private static readonly FrozenSet<KnownObject> MonstersSet = new[]
    {
        Slug, YellowSlug, RedSlug, Monster1, YellowMonster1, RedMonster1, Monster2, YellowMonster2, RedMonster2, WeaponMonster, YellowWeaponMonster,
        RedWeaponMonster, TankMonster, YellowTankMonster, RedTankMonster, TankWeaponMonster, YellowTankWeaponMonster, RedTankWeaponMonster
    }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> BossesSet = new[] { Boss1, Boss2, Boss3, Boss4, BlueTankMonster, BlueTankWeaponMonster, PowerfulBoss3, Flyer, Diver, DiverBoss, FinalMonster }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> FloorsSet = new[] { BasementFloor, Earth, BasementFloorAlt, MilitaryBaseFloor, Grass, VolumetricGrass, FlatGrass }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> BasementWallsSet = new[]
    {
        BasementWallSlash, BasementWallBack, BasementBeam, SmallDoor, SmallDoorWall, DoubleDoor, DoubleDoorWall, BreakableWall, BrokenWall, DoubleDoorFrame, SmallMonsterHole, RubblePile,
        BigMonsterHole, SmallDoorFrame, SpawnWallSlash, SpawnWallBack, BasementWall2Slash, BasementWall2Back, BasementBeam2, SmallDoorWall2, DoubleDoorWall2, BreakableWall2, BrokenWall2
    }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> ConcreteWallsSet = new[] { MilitaryBaseWallBack, MilitaryBaseWallSlash, MilitaryBaseCorner, FenceEmitter, MilitaryBaseDoorWall }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> ObjectiveMonstersSet = MonstersSet.Append(Flyer).Append(Diver).ToFrozenSet();

    private static readonly FrozenSet<KnownObject> BasementSlashSet = new[]
    {
        BasementWallSlash, BasementWall2Slash, SmallDoorWall, SmallDoorWall2, DoubleDoorWall, DoubleDoorWall2,
        BreakableWall, BreakableWall2, SpawnWallSlash, BrokenWall, BrokenWall2
    }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> BasementBackSet = new[] { BasementWallBack, SpawnWallBack, BasementWall2Back, SmallMonsterHole, BigMonsterHole }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> BasementDoubleSet = new[] { DoubleDoor, DoubleDoorWall, DoubleDoorFrame, DoubleDoorWall2 }.ToFrozenSet();

    private static readonly FrozenSet<KnownObject> GameplaySet = new[]
    {
        Cursor, LightFont, UnitNumberFont, PlayerLegs, FemalePlayerLegs, DynamiteSite, ObjectMarker, Fence, Generator, GeneratorDead, BreakerOff,
        KeypadOn, KeypadOff, MountedCannon, TeleportPad, SilentTeleportPad, GeneratorSound, Spawner, ShakeDummy, SpawnDummy, ShootHere, ShootHereSpawner,
        PutDynamiteHere, PutDynamiteHereSpawner, BigExplosion, ExplosionSpark, FlyingGibs
    }.Concat(Enumerable.Range((int)EndlessGenerator1, RedEndlessGenerator6 - EndlessGenerator1 + 1).Select(id => (KnownObject)id)).ToFrozenSet();

    extension(KnownObject)
    {
        /// <summary>Gets the IDs of the ordinary monsters.</summary>
        public static FrozenSet<KnownObject> Monsters => MonstersSet;

        /// <summary>Gets the IDs of the bosses and special monsters.</summary>
        public static FrozenSet<KnownObject> Bosses => BossesSet;

        /// <summary>Gets the IDs of the floor tiles.</summary>
        public static FrozenSet<KnownObject> Floors => FloorsSet;

        /// <summary>Gets the IDs of every basement wall, door and post piece.</summary>
        public static FrozenSet<KnownObject> BasementWalls => BasementWallsSet;

        /// <summary>Gets the IDs of every concrete wall piece.</summary>
        public static FrozenSet<KnownObject> ConcreteWalls => ConcreteWallsSet;

        /// <summary>Gets the IDs of the monsters that can be a level's first objective.</summary>
        public static FrozenSet<KnownObject> ObjectiveMonsters => ObjectiveMonstersSet;

        /// <summary>Gets the IDs of the basement wall pieces that run along '/'.</summary>
        public static FrozenSet<KnownObject> BasementSlash => BasementSlashSet;

        /// <summary>Gets the IDs of the basement wall pieces that run along '\'.</summary>
        public static FrozenSet<KnownObject> BasementBack => BasementBackSet;

        /// <summary>Gets the IDs of the double doors and frames, two wall pieces wide.</summary>
        public static FrozenSet<KnownObject> BasementDouble => BasementDoubleSet;
    }

    extension(KnownObject id)
    {
        /// <summary>Gets a value indicating whether the ID is an endless monster generator.</summary>
        public bool IsEndlessGenerator => id is >= EndlessGenerator1 and <= RedEndlessGenerator6;

        /// <summary>Gets a value indicating whether the ID is a placed object driven by the campaign scripts through its animation hooks.</summary>
        public bool IsScripted => id is DynamiteSite or BreakerOff or SmallDoor or DoubleDoor or Fence or MountedCannon || id.IsEndlessGenerator;

        /// <summary>Gets a value indicating whether the ID is a pickup.</summary>
        public bool IsPickup => id is >= WornGreenArmor and <= MagmaMinigun or >= Dynamite and <= MagmaMinigunAmmo;

        /// <summary>Returns the weapon pickup of a weapon slot.</summary>
        /// <param name="slot">The weapon slot.</param>
        /// <returns>The object ID of the pickup.</returns>
        public static KnownObject GetWeaponPickup(int slot) => Shotgun + (slot - ShotgunSlot);

        /// <summary>Returns the torso that holds the weapon of a weapon slot.</summary>
        /// <param name="slot">The weapon slot.</param>
        /// <returns>The object ID of the torso.</returns>
        public static KnownObject GetWeaponTorso(int slot) => SecretWeaponTorso + slot;

        /// <summary>Returns the weapon slot filled by an ammunition pickup.</summary>
        /// <returns>The slot, or -1 for any other ID.</returns>
        public int GetAmmoSlot() => id is >= ShotgunAmmo and <= MagmaMinigunAmmo ? (int)id - AmmoPickupBase : -1;

        /// <summary>Gets the category of the pickup.</summary>
        public ItemCategory? PickupCategory => id switch
        {
            Health or BigHealth or MegaHealth or Medkit or ExtraLife => ItemCategory.Health,
            >= GreenArmor and <= Invulnerability => ItemCategory.Armor,
            >= ShotgunAmmo and <= MagmaMinigunAmmo => ItemCategory.Ammo,
            >= Shotgun and <= MagmaMinigun => ItemCategory.Weapon,
            Dynamite => ItemCategory.Dynamite,
            Money => ItemCategory.Money,
            >= LifeImplant and <= AccuracyImplant => ItemCategory.Implant,
            Drone or SpeedUp or SlowDown or FreezeMonsters or Bomb or SecondBomb or Adrenaline or Flashlight or NightVision => ItemCategory.Bonus,
            _ => null
        };

        /// <summary>Gets a value indicating whether the ID is a weapon pickup.</summary>
        public bool IsWeapon => id is >= Shotgun and <= MagmaMinigun;

        /// <summary>Gets a value indicating whether the ID is an ammunition pickup.</summary>
        public bool IsAmmo => id is >= ShotgunAmmo and <= MagmaMinigunAmmo;

        /// <summary>Gets the ammunition pickup of a weapon pickup.</summary>
        public KnownObject? WeaponAmmo => id.IsWeapon ? id - Shotgun + ShotgunAmmo : null;

        /// <summary>Gets a value indicating whether the ID is a basement door or door frame.</summary>
        public bool IsDoor => id is SmallDoor or DoubleDoor or SmallDoorFrame or DoubleDoorFrame;

        /// <summary>Gets a value indicating whether the ID is set dressing.</summary>
        public bool IsDecor =>
            !(FloorsSet.Contains(id) || BasementWallsSet.Contains(id) || ConcreteWallsSet.Contains(id) || id is LatticeWall or LatticeFence or TornLattice || GameplaySet.Contains(id)
              || MonstersSet.Contains(id) || BossesSet.Contains(id) || id.IsPickup || id is >= Slug and < ShotgunPellet);
    }
}
