using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed class PlayerState
{
    private const int MegaHealthBonus = 100;
    private const int ArmorIdOffset = 4;

    private readonly Map _map;

    public PlayerState(Map map)
    {
        _map = map;
    }

    public float HealthShare
    {
        get
        {
            var hero = Hero;

            return hero.Hp / (float)GetMaxHealth(hero);
        }
    }

    public bool HasDynamite => _map.ReadScriptNumber("PlayerExplosive"u8) > 0;

    public static int GetMaxHealth(Sprite hero) => hero.Vid.ArmyMaxHp[(int)hero.Army & Vid.ArmyMask];

    private Man Hero => (Man)_map.Flagman(0)!;

    public bool HasWeapon(int slot) => slot is >= 0 and < Sprite.WeaponSlots && Hero.Items.Contains(Sprite.WeaponItemBase + slot);

    public int GetAmmo(int slot) => slot == Hero.WeaponSlot ? Hero.GetAmmo() : Hero.SlotAmmo[slot];

    public bool HasAmmo(int slot) => HasWeapon(slot) && GetAmmo(slot) > 0;

    public Vid? GetWeapon(int slot) => slot is >= 0 and < Sprite.WeaponSlots ? _map.FindVid(KnownObject.SecretWeaponTorso + slot) : null;

    public Dictionary<KnownObject, int> GetRemainingAmmo()
    {
        var held = new Dictionary<KnownObject, int>();
        for (int slot = Sprite.Pistols + 1; slot < Sprite.WeaponSlots; slot++)
        {
            if (HasWeapon(slot))
            {
                held[KnownObject.GetWeaponPickup(slot)] = GetAmmo(slot);
            }
        }

        return held;
    }

    public bool CanTakePickup(KnownObject id)
    {
        var player = Hero;
        int maxHealth = GetMaxHealth(player);

        return id switch
        {
            KnownObject.Health or KnownObject.BigHealth => player.Hp < maxHealth,
            KnownObject.MegaHealth => player.Hp < maxHealth + MegaHealthBonus,
            >= KnownObject.GreenArmor and <= KnownObject.RedArmor => GetArmorHp() < (_map.FindVid(id - ArmorIdOffset)?.MaxHp ?? 0),
            >= KnownObject.LifeImplant and <= KnownObject.AccuracyImplant =>
                _map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, id - KnownObject.LifeImplant) < PlayerImplants.MaxCount,
            >= KnownObject.ShotgunAmmo and <= KnownObject.MagmaMinigunAmmo => CanTakeAmmo(id.GetAmmoSlot()),
            KnownObject.ExtraLife => _map.ReadScriptNumber(PlayerItemSlot.ScriptVariable, PlayerItemSlot.Lives) < PlayerItemSlot.MaxLives,
            KnownObject.Medkit => !player.Items.Contains((int)KnownObject.Medkit),
            KnownObject.Drone => !_map.HasLivingMonster(KnownObject.FlyingDrone),
            KnownObject.Invulnerability or KnownObject.Dynamite or KnownObject.Money or KnownObject.Flashlight or KnownObject.NightVision or
                >= KnownObject.Shotgun and <= KnownObject.MagmaMinigun => true,
            _ => false
        };
    }

    private bool CanTakeAmmo(int slot) => HasWeapon(slot) && GetAmmo(slot) < (GetWeapon(slot)?.Weapon.Ammo ?? 0);

    private int GetArmorHp()
    {
        foreach (var link in Hero.EnumerateLinks())
        {
            if (link.Vid.Id is >= KnownObject.WornGreenArmor and <= KnownObject.WornRedArmor)
                return link.Hp;
        }

        return 0;
    }
}
