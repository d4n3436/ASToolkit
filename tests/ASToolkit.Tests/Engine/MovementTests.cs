using System.Numerics;
using System.Runtime.CompilerServices;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Bot;
using ASToolkit.Engine;
using ASToolkit.Formats;
using Xunit;

namespace ASToolkit.Tests.Engine;

public class MovementTests
{
    private static Map HostMap => field ??= EngineTestMap.CreateMap();

    [Fact]
    public void Half_IgnoresTheVisualScale()
    {
        var obj = Record(new Vector3(40, 28, 73), scale: new Vector3(3, 2, 4));
        var vid = new Vid(HostMap, KnownObject.Monster1, obj, [default], 0);
        Assert.Equal(new Vector2(20, 14), vid.Half);
    }

    [Fact]
    public void CanStand_StaticBox_UsesFullHalfExtentsMasksAndHeight()
    {
        var walker = Body(new Vector3(24, 18, 40), dropHeight: 100);
        var map = CreateMap((Record(new Vector3(40, 28, 73)), new Vector3(50, 50, 0)));
        Assert.True(map.CanStand(walker, new Vector2(18, 50).AsVector3()));
        Assert.False(map.CanStand(walker, new Vector2(18.1f, 50).AsVector3()));
        Assert.True(map.CanStand(Body(walker.Size, mask: 2), new Vector2(50, 50).AsVector3()));
        Assert.True(map.CanStand(walker, new Vector3(new Vector2(50, 50), 74)));
        Assert.False(map.CanStand(walker, new Vector3(new Vector2(50, 50), 73)));
    }

    [Fact]
    public void GetSupportHeight_PlayerFootprint_SamplesWholeCellStepsFromItsLeftEdge()
    {
        var map = EngineTestMap.CreateMap();
        var player = Body(new Vector3(24, 24, 40), spriteClass: SpriteClass.Man);
        map.SetTempGroundZ(new Vector3(24, 16, 40));
        Assert.Equal(0, map.GetGroundZForMoveTo(player, new Vector2(16, 20)));
        Assert.True(map.CanStandOnGround(player, new Vector2(16, 20).AsVector3()));
        var step = new Vector2(17, 20);
        Assert.Equal(40, map.GetGroundZForMoveTo(player, step));
        Assert.False(map.CanStandOnGround(player, step.AsVector3()));
        Assert.True(map.CanStandOnGround(player, new Vector3(step, 30)));
        Assert.Equal(0, map.GetGroundZ(step));
    }

    [Fact]
    public void CanMove_FastMovement_CannotTunnelThroughAThinObject()
    {
        var walker = Body(new Vector3(2, 2, 40));
        var map = CreateMap((Record(new Vector3(1, 10, 40)), new Vector3(10, 0, 0)));
        Assert.True(map.CanStand(walker, Vector3.Zero));
        Assert.True(map.CanStand(walker, new Vector2(20, 0).AsVector3()));
        Assert.False(map.CanMove(walker, Vector3.Zero, new Vector2(20, 0)));
    }

    [Fact]
    public void CanMove_AlongATerrainBoundary_KeepsTheStationaryAxisExact()
    {
        var map = EngineTestMap.CreateMap();
        var player = Body(new Vector3(24, 18, 40), spriteClass: SpriteClass.Man);
        map.SetTempGroundZ(new Vector3(1336, 3136, 73));
        Assert.True(map.CanMove(player, new Vector2(1334, 3150).AsVector3(), new Vector2(1339.46f, 3150)));
    }

    [Fact]
    public void CanMove_RespectsTheWalkersFootprint()
    {
        var narrow = Body(new Vector3(8, 8, 40));
        var wide = Body(new Vector3(24, 18, 40));
        var map = EngineTestMap.CreateMap();
        Place(map.Sprites, Record(new Vector3(6, 200, 40)), new Vector3(30, 0, 0));
        Place(map.Sprites, Record(new Vector3(6, 200, 40)), new Vector3(50, 0, 0));
        Assert.True(map.CanMove(narrow, new Vector2(40, -50).AsVector3(), new Vector2(40, 50)));
        Assert.False(map.CanMove(wide, new Vector2(40, -50).AsVector3(), new Vector2(40, 50)));
    }

    [Fact]
    public void Trace_TestsTerrainAndBodiesAtTheTravelHeight()
    {
        var map = EngineTestMap.CreateMap();
        map.SetTempGroundZ(new Vector3(32, 0, 24));
        var walker = new Vid(map, KnownObject.Monster1, Record(new Vector3(16, 16, 20)), [default], 0);
        var bullet = new Vid(map, KnownObject.PistolBullet, Record(new Vector3(4, 4, 2)), [default], 0);
        var shooter = new Sprite(walker, Vector3.Zero, default, null, map) { Hp = 10 };
        var body = new Sprite(walker, new Vector3(64, 0, 30), default, null, map) { Army = Army.Monsters, Hp = 10 };
        body.ChangeCoor(new Vector3(64, 0, 30));

        var wallImpact = new Vector3(128, 0, 10);
        bool wall = CreateBulletAt(bullet, map, new Vector3(0, 0, 10)).DirectRouteIntersection(ref wallImpact);
        Assert.Equal(new Vector3(32, 0, 10), wallImpact);
        Assert.True(wall);
        var targetImpact = new Vector3(128, 0, 40);
        bool target = CreateBulletAt(bullet, map, new Vector3(0, 0, 40)).DirectRouteIntersection(ref targetImpact);
        Assert.Equal(new Vector3(64, 0, 40), targetImpact);
        Assert.True(target);
        var clearImpact = new Vector3(128, 0, 60);
        bool clear = CreateBulletAt(bullet, map, new Vector3(0, 0, 60)).DirectRouteIntersection(ref clearImpact);
        Assert.Equal(new Vector3(128, 0, 60), clearImpact);
        Assert.False(clear);
    }

    [Fact]
    public void IsBlockedAt_TouchesCrushingSpritesOnOtherLayersAndKeepsScanning()
    {
        var map = EngineTestMap.CreateMap();
        var mover = new Vid(map, KnownObject.PistolBullet, Record(new Vector3(4, 4, 2)), [default], 0);
        var crusher = new Vid(map, KnownObject.Barrel, Record(new Vector3(16, 16, 20), 2, extra: ObjectProperties.Crush, maxHp: 10), [default], 0);
        var wall = new Vid(map, KnownObject.Monster1, Record(new Vector3(16, 16, 20)), [default], 0);
        var crushed = new Sprite(crusher, new Vector3(50, 50, 0), default, null, map) { Army = Army.Monsters, Hp = 10 };
        _ = new Sprite(wall, new Vector3(52, 50, 0), default, null, map) { Army = Army.Monsters, Hp = 10 };

        Assert.NotNull(new Sprite(mover, new Vector3(50, 50, 0), default, null, map) { Army = Army.Monsters, Hp = 10 }.CanPlaceWithCrush(new Vector3(50, 50, 0)));
        Assert.Equal(5, crushed.Hp);
    }

    [Fact]
    public void Refresh_AmbushWallLeaves_OpensTheCellsItCovered()
    {
        var map = EngineTestMap.CreateMap(placePlayer: false);
        var wall = new Sprite(new Vid(map, KnownObject.SpawnWallSlash, Record(new Vector3(10, 10, 40), spriteClass: SpriteClass.Building), [default], 0), new Vector3(200, 200, 0), default, null, map) { Army = Army.Neutral, Hp = 10 };
        map.Sprites.InsertToHash(wall);
        wall.AddToUpdates();
        var grid = new WalkGrid(map);
        int cell = grid.GetCell(new Vector2(200, 200));
        Assert.False(grid.IsPassable(cell, ClosedGates.None));
        map.Sprites.DeleteFromHash(wall);
        wall.RemoveFromUpdates();
        wall.SetAnimationValue(SpriteAnimation.Death);
        Assert.True(grid.RefreshChangedCells());
        Assert.True(grid.IsPassable(cell, ClosedGates.None));
    }

    [Fact]
    public void FindPassableCell_PointOffTheFloor_ReturnsACellTheWalkerCanReach()
    {
        var map = EngineTestMap.CreateMap(placePlayer: false);
        var grid = new WalkGrid(map);
        var outside = new Vector2(-20, 40);
        int cell = grid.FindPassableCell(outside, 120, ClosedGates.None);

        Assert.True(cell >= 0);
        Assert.True(grid.IsPassable(cell, ClosedGates.None));
        Assert.True(map.CanMove(grid.Walker, grid.GetCenter(cell).AsVector3(), grid.GetCenter(cell) + new Vector2(8, 0)));
    }

    [Fact]
    public void IsPassable_AroundSolidObjects_AgreesWithTheEnginesPlacementTest()
    {
        var map = EngineTestMap.CreateMap(placePlayer: false);
        Place(map.Sprites, Record(new Vector3(40, 28, 73), spriteClass: SpriteClass.Building), new Vector3(120, 120, 0));
        Place(map.Sprites, Record(new Vector3(6, 160, 40), spriteClass: SpriteClass.Building), new Vector3(220, 140, 0));
        Place(map.Sprites, Record(new Vector3(90, 12, 40), spriteClass: SpriteClass.Building), new Vector3(150, 260, 0));
        var grid = new WalkGrid(map);
        var walker = grid.Walker;
        var all = ClosedGates.Doors | ClosedGates.Fences | ClosedGates.BreakableWalls | ClosedGates.Destructibles;
        var disagreeing = new List<Vector2>();

        for (int row = 0; row < 48; row++)
        {
            for (int column = 0; column < 48; column++)
            {
                int cell = (row + 8) * grid.Columns + column + 8;
                var center = grid.GetCenter(cell);
                float ground = map.GetGroundZForMoveTo(walker, center);
                bool isFree = ground <= walker.StepHeight && map.Sprites.CanPlace(walker, new Vector3(center, ground)) is null;

                if (grid.IsPassable(cell, all) != isFree)
                {
                    disagreeing.Add(center);
                }
            }
        }

        Assert.Empty(disagreeing);
    }

    [Fact]
    public void Search_AroundAWall_ReachesTheOtherSideOverTheDetour()
    {
        var map = EngineTestMap.CreateMap(placePlayer: false);
        Place(map.Sprites, Record(new Vector3(8, 200, 40), spriteClass: SpriteClass.Building), new Vector3(100, 100, 0));
        var grid = new WalkGrid(map);
        var search = new PathSearch(grid);
        int from = grid.FindPassableCell(new Vector2(60, 100), 30, ClosedGates.None);
        int to = grid.FindPassableCell(new Vector2(140, 100), 30, ClosedGates.None);
        search.SearchFrom(from, ClosedGates.None);
        var path = new List<Vector2>();
        float length = 0;

        Assert.True(search.TryGetPath(to, path));
        for (int index = 1; index < path.Count; index++)
        {
            length += Vector2.Distance(path[index - 1], path[index]);
        }

        Assert.Equal(0, search.GetSteps(from));
        Assert.True(search.GetSteps(to) > 10);
        Assert.True(Vector2.Distance(path[0], grid.GetCenter(from)) < 1 && Vector2.Distance(path[^1], grid.GetCenter(to)) < 1);
        Assert.True(length > Vector2.Distance(grid.GetCenter(from), grid.GetCenter(to)) + 100);
    }

    private static Sprite Place(SpriteCollector sprites, GameObject obj, Vector3 position, KnownObject id = KnownObject.Barrel)
    {
        var sprite = new Sprite(new Vid(HostMap, id, obj, [default], 0), position, default, null, HostMap) { Army = Army.Neutral, Hp = 10 };
        sprites.InsertToHash(sprite);

        return sprite;
    }

    private static Map CreateMap(params (GameObject Obj, Vector3 Position)[] obstacles)
    {
        var map = EngineTestMap.CreateMap();
        foreach (var (obj, position) in obstacles)
        {
            Place(map.Sprites, obj, position);
        }

        return map;
    }

    private static Vid Body(Vector3 size, int mask = 1, SpriteClass spriteClass = SpriteClass.Unit, float dropHeight = 55) =>
        new(HostMap, KnownObject.Monster1, Record(size, mask, spriteClass, dropHeight: dropHeight), [default], 0);

    private static GameObject Record(Vector3 size, int mask = 1, SpriteClass spriteClass = SpriteClass.Unit, Vector3? scale = null, float dropHeight = 55, ObjectProperties extra = 0, int maxHp = 0)
    {
        var obj = default(GameObject);
        Unsafe.AsRef(in obj.SpriteClass) = spriteClass;
        Unsafe.AsRef(in obj.Directions) = 1;
        Unsafe.AsRef(in obj.Properties) = ObjectProperties.ZeroZ | ObjectProperties.Hash | extra;
        Unsafe.AsRef(in obj.MoveMask) = (CollisionLayers)mask;
        Unsafe.AsRef(in obj.Size) = size;
        Unsafe.AsRef(in obj.MaxHp) = maxHp;
        Unsafe.AsRef(in obj.StepHeight) = 10;
        Unsafe.AsRef(in obj.DropHeight) = dropHeight;
        Unsafe.AsRef(in obj.Scale) = scale ?? Vector3.One;
        return obj;
    }

    private static Sprite CreateBulletAt(Vid bullet, Map map, Vector3 position)
    {
        var sprite = new Sprite(bullet, position, default, null, map) { Hp = 10 };
        sprite.ChangeCoor(position);

        return sprite;
    }
}
