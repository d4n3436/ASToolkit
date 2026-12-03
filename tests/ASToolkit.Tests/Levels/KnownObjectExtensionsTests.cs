using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using Xunit;

namespace ASToolkit.Tests.Levels;

public class KnownObjectExtensionsTests
{
    [Fact]
    public void Classes_Pickups_TakeTheirCategories()
    {
        Assert.Equal(ItemCategory.Money, KnownObject.Money.PickupCategory);
        Assert.Equal(ItemCategory.Ammo, KnownObject.ShotgunAmmo.PickupCategory);
        Assert.True(KnownObject.Shotgun.IsWeapon);
        Assert.True(KnownObject.ShotgunAmmo.IsAmmo);
        Assert.Null(KnownObject.Table.PickupCategory);
    }

    [Fact]
    public void Classes_Decor_TakeTheirFamilies()
    {
        Assert.Equal(PieceFamily.Table, KnownObject.Table.Family);
        Assert.Equal(PieceFamily.Chair, KnownObject.Chair.Family);
        Assert.True(KnownObject.Monitor.IsWallMounted);
        Assert.Null(KnownObject.EmbeddedShadow.Family);
    }
}
