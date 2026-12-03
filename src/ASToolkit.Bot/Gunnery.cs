using System.Drawing;
using System.Numerics;
using ASToolkit.Engine;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal sealed class Gunnery
{
    private const float VerticalProjection = 4096 * 0.00017262212f;
    private const float MaxUnitHalf = 65;
    private const float GroundAimHeight = 19;
    private const float WallSlack = 16;
    private const float FlightStep = 8;
    private const int BeamStep = 16;

    private readonly Map _map;
    private readonly PlayerState _state;

    public Gunnery(Map map)
    {
        _map = map;
        _state = new PlayerState(map);
        Attacks = new AttackTable(map);
    }

    public AttackTable Attacks { get; }

    public Vector2 ScreenHalf => _map.Session.Graphics.ScreenSize.ToVector2() / 2;

    private Sprite Hero => _map.Flagman(0)!;

    private Vector2 HeroAt => Hero.Position.AsVector2();

    public bool HasShortReach()
    {
        for (int slot = 0; slot < Sprite.WeaponSlots; slot++)
        {
            var weapon = _state.GetWeapon(slot);

            if (weapon is not null && _state.HasAmmo(slot) && Attacks.GetAttackProfile(weapon).Reach < float.MaxValue)
                return true;
        }

        return false;
    }

    public int SelectWeapon(Sprite target)
    {
        int best = Sprite.Pistols;
        float bestRate = 0;
        float distance = GetDistance(target);
        for (int slot = 0; slot < Sprite.WeaponSlots; slot++)
        {
            var weapon = _state.GetWeapon(slot);

            if (!_state.HasAmmo(slot) || weapon is null || !weapon.IsArmed ||
                distance > weapon.Weapon.BattleRange ||
                !HasClearAim(target, HeroAt, slot))
                continue;

            var profile = Attacks.GetAttackProfile(weapon);
            float radius = profile.BlastRadius;

            if (distance > profile.Reach + radius)
                continue;

            if (profile.CanHurtOwnArmy && radius > 0 && distance <= radius + Hero.Vid.Half.Length())
                continue;

            if (radius > 0 && !IsInBlastHeight(target, profile))
                continue;

            float chance = MeasureHitChance(target, weapon, profile);
            float harm = profile.BlastRadius > Hero.Vid.Half.Length() ? MeasureHarm(target, profile) * chance
                : profile.Rounds > 1 ? MeasureSpreadHarm(target, weapon, profile)
                : Math.Min(target.Hp, profile.Damage * chance);
            float rate = harm * FramePacer.MillisecondsPerSecond / Math.Max(_map.FrameTime, weapon.AttackTime);

            if (rate > bestRate)
            {
                best = slot;
                bestRate = rate;
            }
        }

        return best;
    }

    public int SelectIdleWeapon()
    {
        int best = Sprite.Pistols;
        float bestRate = 0;
        for (int slot = 0; slot < Sprite.WeaponSlots; slot++)
        {
            var weapon = _state.GetWeapon(slot);

            if (!_state.HasAmmo(slot) || weapon is null || !weapon.IsArmed)
                continue;

            float rate = Attacks.GetAttackProfile(weapon).Damage * FramePacer.MillisecondsPerSecond / (float)Math.Max(_map.FrameTime, weapon.AttackTime);

            if (rate > bestRate)
            {
                best = slot;
                bestRate = rate;
            }
        }

        return best;
    }

    public Vector3 GetAimPoint(Sprite target, int slot)
    {
        var point = target.Position with { Z = target.Position.Z + Math.Min(GroundAimHeight, target.Vid.Size.Z / 2) };
        var weapon = _state.GetWeapon(slot);

        if (weapon is null || target.IsBody)
            return point;

        float spread = GetSpread(weapon, out var payload);
        var offset = target.Position.AsVector2() - HeroAt;

        if (payload is null || payload.Damage <= 0 || payload.IsExplosive || spread <= 0 || offset.LengthSquared() < 1 || !IsStoppedAt(payload, target))
            return point;

        float room = weapon.Weapon.BattleRange - GetDistance(target);
        float overshoot = MathF.Min(spread * MathF.Sqrt(2), room - 1);

        if (overshoot <= 0)
            return point;

        var ground = target.Position.AsVector2() + Vector2.Normalize(offset) * overshoot;
        float groundZ = _map.GetGroundZ(ground);

        return groundZ > point.Z ? point : new Vector3(ground, groundZ);
    }

    public bool HasClearAim(Sprite target) => HasClearAim(target, HeroAt);

    public bool HasClearAim(Sprite target, Vector2 from, int slot = Sprite.Pistols)
    {
        var weapon = _state.GetWeapon(slot);
        var launch = Vector3.Zero;
        var bullet = weapon is null ? null : FindBullet(weapon, out launch);

        if (bullet is null)
        {
            return true;
        }

        var toward = target.Position.AsVector2() - from;
        var forward = toward.LengthSquared() < 1 ? Vector2.Zero : Vector2.Normalize(toward);

        if (launch.Y * launch.Y >= toward.LengthSquared())
            return true;

        var muzzle = from + new Vector2(forward.X * launch.Y, forward.Y * launch.Y * VerticalProjection);
        float height = Hero.Position.Z + Hero.Vid.LinkOffset.Z + launch.Z;

        var aim = target.Position with { Z = target.Position.Z + Math.Min(GroundAimHeight, target.Vid.Size.Z / 2) };
        var half = target.Vid.Id is KnownObject.BreakableWall or KnownObject.BreakableWall2 ? target.Vid.Half + new Vector2(WallSlack) : target.Vid.Half;

        var start = new Vector3(muzzle, height);

        return bullet.Speed >= Vid.Unlimited ? HasClearBeam(bullet, start, aim, half) : HasClearFlight(bullet, start, aim, half);
    }

    public bool IsOnScreen(Vector2 point) => IsOnScreen(point, HeroAt, 0);

    public bool IsOnScreen(Vector2 point, Vector2 from, float margin)
    {
        var offset = Vector2.Abs(point - from);

        return offset.X <= ScreenHalf.X - margin && offset.Y <= ScreenHalf.Y - margin;
    }

    private static bool IsStoppedAt(Vid payload, Sprite target) => (payload.MoveMask & target.Vid.MoveMask) != 0;

    private float GetDistance(Sprite target) => HeroAt.NearLength(target.Position.AsVector2());

    private bool IsInBlastHeight(Sprite sprite, AttackProfile profile) =>
        sprite.Position.Z - _map.GetGroundZ(sprite.Position.AsVector2()) < profile.BlastHeight + sprite.Vid.Size.Z;

    private float MeasureHarm(Sprite target, AttackProfile profile)
    {
        var center = target.Position.AsVector2();
        var reach = new Vector2(profile.BlastRadius + MaxUnitHalf);
        float harm = 0;
        foreach (var sprite in _map.Sprites.GetNear(center - reach, center + reach))
        {
            if (sprite.Army == target.Army && sprite.IsAlive && center.NearLength(sprite.Position.AsVector2()) <= profile.BlastRadius && IsInBlastHeight(sprite, profile))
            {
                harm += Math.Min(profile.Damage, sprite.Hp);
            }
        }

        return Math.Max(harm, Math.Min(profile.Damage, target.Hp));
    }

    private float MeasureSpreadHarm(Sprite target, Vid weapon, AttackProfile profile)
    {
        float scatter = Math.Max(1, MeasureScatter(target, weapon));
        float roundDamage = (float)profile.Damage / profile.Rounds;
        var center = target.Position.AsVector2();
        var reach = new Vector2(scatter + MaxUnitHalf);
        float harm = 0;
        foreach (var sprite in _map.Sprites.GetNear(center - reach, center + reach))
        {
            float unitReach = (sprite.Vid.Half.X + sprite.Vid.Half.Y) / 2;

            if (sprite.Army != target.Army || !sprite.IsAlive || center.NearLength(sprite.Position.AsVector2()) > scatter + unitReach)
                continue;

            float share = Math.Min(1, unitReach * unitReach / (scatter * scatter));
            harm += Math.Min(sprite.Hp, profile.Rounds * share * roundDamage);
        }

        return Math.Max(harm, Math.Min(target.Hp, profile.Damage * MeasureHitChance(target, weapon, profile)));
    }

    private float MeasureScatter(Sprite target, Vid weapon)
    {
        float spread = GetSpread(weapon, out var payload);
        float distance = GetDistance(target);
        float overshoot = payload is not null && IsStoppedAt(payload, target) ? MathF.Max(0, MathF.Min(spread * MathF.Sqrt(2), weapon.Weapon.BattleRange - distance - 1)) : 0;

        return spread * distance / Math.Max(1, distance + overshoot);
    }

    private float MeasureHitChance(Sprite target, Vid weapon, AttackProfile profile)
    {
        float spread = GetSpread(weapon, out var payload);

        if (spread <= 0)
            return 1;

        if (payload is not null && !IsStoppedAt(payload, target))
        {
            var box = target.Vid.Half + new Vector2(profile.BlastRadius);

            return Math.Min(1, box.X / spread) * Math.Min(1, box.Y / spread);
        }

        float scatter = MeasureScatter(target, weapon);
        float reach = (target.Vid.Half.X + target.Vid.Half.Y) / 2 + profile.BlastRadius;

        return Math.Min(1, reach / Math.Max(1, scatter));
    }

    private float GetSpread(Vid weapon, out Vid? payload)
    {
        float spread = weapon.Weapon.Aim;
        payload = _map.FindFightChild(weapon);
        while (payload is not null && payload.Damage <= 0 && payload.FightChild != 0)
        {
            spread += payload.Weapon.Aim;
            payload = _map.FindFightChild(payload);
        }

        return spread;
    }

    private bool HasClearBeam(Vid bullet, Vector3 from, Vector3 to, Vector2 targetHalf)
    {
        var position = new Point((int)from.X, (int)from.Y);
        int z = (int)from.Z;
        var distance = new Size((int)to.X - position.X, (int)to.Y - position.Y);
        var sign = new Size(Math.Sign(distance.Width), Math.Sign(distance.Height));
        distance = new Size(Math.Abs(distance.Width), Math.Abs(distance.Height));
        bool isXMajor = distance.Width >= distance.Height;
        int major = isXMajor ? distance.Width : distance.Height;
        int minor = isXMajor ? distance.Height : distance.Width;
        int error = -major;
        int heightStep = major == 0 ? 0 : ((int)to.Z - z) * BeamStep / major;

        for (int step = 0; step < major; step++)
        {
            error += 2 * minor;

            if (step > 0 && step % BeamStep == 0)
            {
                z += heightStep;

                if (!_map.IsAboveGround(bullet, new Vector3(position.X, position.Y, z)))
                {
                    var offset = Vector2.Abs(new Vector2(position.X, position.Y) - to.AsVector2());

                    return offset.X < targetHalf.X + bullet.Half.X && offset.Y < targetHalf.Y + bullet.Half.Y;
                }
            }

            if (error >= 0)
            {
                if (isXMajor)
                {
                    position.Y += sign.Height;
                }
                else
                {
                    position.X += sign.Width;
                }

                error -= 2 * major;
            }

            if (isXMajor)
            {
                position.X += sign.Width;
            }
            else
            {
                position.Y += sign.Height;
            }
        }

        return true;
    }

    private bool HasClearFlight(Vid bullet, Vector3 start, Vector3 aim, Vector2 targetHalf)
    {
        float length = start.AsVector2().NearLength(aim.AsVector2());
        for (float distance = FlightStep; distance < length; distance += FlightStep)
        {
            var point = Vector3.Lerp(start, aim, distance / length);

            if (_map.CanStand(bullet, point))
                continue;

            return (point.AsVector2() - aim.AsVector2()).IsWithin(targetHalf + bullet.Half);
        }

        return true;
    }

    private Vid? FindBullet(Vid weapon, out Vector3 launch)
    {
        launch = Vector3.Zero;
        var bullet = weapon;
        while (bullet is not null && bullet.Class != SpriteClass.Cannon)
        {
            launch += new Vector3(0, bullet.ChildY[(int)SpriteAnimation.Fight], bullet.ChildZ[(int)SpriteAnimation.Fight]);
            bullet = _map.FindFightChild(bullet);
        }

        return bullet;
    }
}
