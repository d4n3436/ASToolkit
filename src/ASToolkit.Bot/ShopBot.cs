using ASToolkit.Analysis.Scripting;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed class ShopBot
{
    private const int ArmorCount = 3;
    private const int InitialAmmoDivisor = 2;

    private readonly ObjectTable _objects;
    private readonly Map _map;
    private readonly AttackTable _attacks;
    private readonly IReadOnlyList<int> _weaponPrices;
    private readonly IReadOnlyList<int> _ammoPrices;
    private readonly IReadOnlyList<int> _ammoBatches;
    private readonly IReadOnlyList<int> _itemPrices;

    public ShopBot(ObjectTable objects, Map map, GameTable table)
    {
        _objects = objects;
        _map = map;
        _attacks = new AttackTable(map);
        _weaponPrices = table.GetArray("WeaponPrice");
        _ammoPrices = table.GetArray("AmmoPrice");
        _ammoBatches = table.GetArray("GettingAmmo");
        _itemPrices = table.GetArray("ItemPrice");
    }

    public PlayerLoadout BuyLoadout(ref int money, IReadOnlyDictionary<KnownObject, int> carried, PlayerImplants implants, IReadOnlyDictionary<KnownObject, int> items,
        int reward)
    {
        var bag = new Dictionary<KnownObject, int>(items);
        var ammo = new Dictionary<KnownObject, int>(carried);
        BuyAmmo(ref money, ammo, implants, InitialAmmoDivisor);
        int saved = 0;
        float savedValue = 0;
        for (int slot = Sprite.WeaponSlots - 1; slot >= Sprite.Pistols + 1; slot--)
        {
            var pickup = KnownObject.GetWeaponPickup(slot);

            if (ammo.ContainsKey(pickup))
                break;

            var torso = _map.FindVid(KnownObject.GetWeaponTorso(slot));
            int cost = _weaponPrices[slot] + GetHalfLoadCost(slot, implants);

            int damage = torso is null ? 0 : _attacks.GetAttackProfile(torso).Damage;

            if (torso is null || damage <= 0 || money + reward < cost)
                continue;

            float value = damage * FramePacer.MillisecondsPerSecond /
                (float)Math.Max(FramePacer.DefaultFrameTime, torso.AttackTime) / _weaponPrices[slot];

            if (money < cost)
            {
                if (value > savedValue)
                {
                    saved = cost;
                    savedValue = value;
                }

                continue;
            }

            if (value < savedValue && ammo.Count > 0)
                break;

            money -= _weaponPrices[slot];
            ammo[pickup] = 0;
            BuyAmmo(ref money, ammo, implants, InitialAmmoDivisor);
            break;
        }

        var armor = default(KnownObject);
        for (int item = PlayerItemSlot.GreenArmor + ArmorCount - 1; item >= PlayerItemSlot.GreenArmor; item--)
        {
            if (money < _itemPrices[item])
                continue;

            money -= _itemPrices[item];
            armor = KnownObject.GreenArmor + (item - PlayerItemSlot.GreenArmor);
            break;
        }

        Span<int> counts = [implants.Life, implants.Strength, implants.Speed, implants.Accuracy];
        ReadOnlySpan<int> order = [PlayerItemSlot.SpeedImplant, PlayerItemSlot.LifeImplant, PlayerItemSlot.AccuracyImplant, PlayerItemSlot.StrengthImplant];
        for (bool bought = true; bought;)
        {
            bought = false;
            foreach (int item in order)
            {
                if (counts[item] >= PlayerImplants.MaxCount || money - saved < _itemPrices[item])
                    continue;

                money -= _itemPrices[item];
                counts[item]++;
                bought = true;
            }
        }

        var upgraded = new PlayerImplants(counts[PlayerItemSlot.LifeImplant], counts[PlayerItemSlot.StrengthImplant], counts[PlayerItemSlot.SpeedImplant], counts[PlayerItemSlot.AccuracyImplant]);
        BuyLives(ref money, saved, bag);
        money -= saved;
        BuyAmmo(ref money, ammo, upgraded, 1);
        money += saved;

        return new PlayerLoadout(armor, ammo, upgraded) { Items = bag };
    }

    private void BuyLives(ref int money, int saved, Dictionary<KnownObject, int> items)
    {
        while (items.GetValueOrDefault(KnownObject.ExtraLife) < PlayerItemSlot.MaxLives && money - saved >= _itemPrices[PlayerItemSlot.Lives])
        {
            money -= _itemPrices[PlayerItemSlot.Lives];
            items[KnownObject.ExtraLife] = items.GetValueOrDefault(KnownObject.ExtraLife) + 1;
        }
    }

    private int GetHalfLoadCost(int weapon, PlayerImplants implants)
    {
        var torso = KnownObject.GetWeaponTorso(weapon);
        if (_ammoBatches[weapon] <= 0 || !_objects.Contains(torso) || !_objects.TryGetWeapon(in _objects[torso], out var record))
            return 0;

        int capacity = implants.ScaleAmmo(record.Ammo) / InitialAmmoDivisor;

        return (capacity + _ammoBatches[weapon] - 1) / _ammoBatches[weapon] * _ammoPrices[weapon];
    }

    private void BuyAmmo(ref int money, Dictionary<KnownObject, int> ammo, PlayerImplants implants, int capacityDivisor)
    {
        for (int weapon = Sprite.WeaponSlots - 1; weapon >= Sprite.Pistols + 1; weapon--)
        {
            var pickup = KnownObject.GetWeaponPickup(weapon);

            var torso = KnownObject.GetWeaponTorso(weapon);
            if (!ammo.TryGetValue(pickup, out int current) || !_objects.Contains(torso) || !_objects.TryGetWeapon(in _objects[torso], out var record))
            {
                continue;
            }

            var vid = _map.FindVid(KnownObject.GetWeaponTorso(weapon));

            if (vid is null || _attacks.GetAttackProfile(vid).Damage <= 0)
                continue;

            int capacity = implants.ScaleAmmo(record.Ammo);
            while (current < capacity / capacityDivisor && money >= _ammoPrices[weapon] && _ammoBatches[weapon] > 0)
            {
                money -= _ammoPrices[weapon];
                current = Math.Min(capacity, current + _ammoBatches[weapon]);
            }

            ammo[pickup] = current;
        }
    }
}
