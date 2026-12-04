using ASToolkit.Formats;

namespace ASToolkit.Generation.Output;

public sealed partial class ArmyTable
{
    private static Dictionary<KnownObject, Army> CreateArmies() => new Dictionary<KnownObject, Army>
    {
        [KnownObject.Crate] = Army.Neutral, [KnownObject.Barrel] = Army.Neutral, [KnownObject.Cylinder] = Army.Neutral,
        [KnownObject.BreakableWall2] = Army.Neutral, [KnownObject.SpawnDummy] = Army.Monsters, [KnownObject.Chair] = Army.Neutral,
        [KnownObject.Computer] = Army.Neutral, [KnownObject.ComputerDead] = Army.Neutral, [KnownObject.Monitor] = Army.Neutral,
        [KnownObject.MonitorDead] = Army.Neutral, [KnownObject.BreakableWall] = Army.Neutral, [KnownObject.TestTubes] = Army.Neutral,
        [KnownObject.RadioactiveFlask] = Army.Neutral, [KnownObject.Boss1Death] = Army.Monsters, [KnownObject.EndlessGenerator1] = Army.Monsters,
        [KnownObject.EndlessGenerator2] = Army.Monsters, [KnownObject.YellowEndlessGenerator1] = Army.Monsters, [KnownObject.ShakeDummy] = Army.Monsters,
        [KnownObject.Spawner] = Army.Monsters, [KnownObject.RadioactiveBarrel] = Army.Neutral, [KnownObject.Missile] = Army.Neutral,
        [KnownObject.Generator] = Army.Neutral, [KnownObject.TeleportPad] = Army.Monsters, [KnownObject.RedEndlessGenerator3] = Army.Monsters,
        [KnownObject.YellowEndlessGenerator5] = Army.Monsters, [KnownObject.EndlessGenerator3] = Army.Monsters, [KnownObject.EndlessGenerator5] = Army.Monsters,
        [KnownObject.YellowEndlessGenerator6] = Army.Monsters, [KnownObject.RedEndlessGenerator6] = Army.Monsters, [KnownObject.EndlessGenerator6] = Army.Monsters,
        [KnownObject.YellowEndlessGenerator3] = Army.Monsters, [KnownObject.RedEndlessGenerator2] = Army.Monsters, [KnownObject.YellowEndlessGenerator2] = Army.Monsters,
        [KnownObject.SilentTeleportPad] = Army.Monsters, [KnownObject.RedEndlessGenerator5] = Army.Monsters, [KnownObject.NewChair] = Army.Neutral,
        [KnownObject.Television] = Army.Neutral, [KnownObject.PetrolGenerator] = Army.Neutral, [KnownObject.FrozenSlug] = Army.Monsters,
        [KnownObject.FrozenTankMonster] = Army.Monsters, [KnownObject.FrozenWeaponMonster] = Army.Monsters, [KnownObject.FrozenMonster2] = Army.Monsters,
        [KnownObject.FrozenMonster1] = Army.Monsters
    };
}
