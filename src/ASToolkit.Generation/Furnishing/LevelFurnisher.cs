using System.Drawing;
using ASToolkit.Core;
using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Placement;
using ASToolkit.Generation.Style;

namespace ASToolkit.Generation.Furnishing;

internal sealed class LevelFurnisher
{
    private static readonly RoomProgram EmptyProgram = new([[0, 0], [0, 0], [0, 0], [0, 0]], false, 0, [], []);

    public LevelFurnisher(FurnitureGrammar grammar, ObjectTable objects, Random rng, Grid grid, Occupancy occupancy, WallSet wallSet, WallClearanceTable clearance, bool rubble)
    {
        WallSet = wallSet;
        IsRubble = rubble;
        Grammar = grammar;
        Objects = objects;
        Random = rng;
        Grid = grid;
        Occupancy = occupancy;
        Reserved = new HashSet<Point>(occupancy.Reserved);
        Clearance = clearance;
        SizeShare = grammar.Families.Values
            .Where(family => family.Extent > 0)
            .Select(family => family.Extent / GetSizeSteps(objects, grid, family.Pieces[0]))
            .Order()
            .ElementAt(grammar.Families.Values.Count(family => family.Extent > 0) / 2);
    }

    public FurnitureGrammar Grammar { get; }

    public ObjectTable Objects { get; }

    public Random Random { get; }

    public Grid Grid { get; }

    public Occupancy Occupancy { get; }

    public IReadOnlySet<Point> Reserved { get; }

    public WallClearanceTable Clearance { get; }

    public float SizeShare { get; }

    public bool IsRubble { get; }

    public WallSet WallSet { get; }

    public List<Decor> Furnished { get; } = [];

    public HashSet<Point> Blocked { get; } = [];

    public static float GetSizeSteps(ObjectTable objects, Grid grid, KnownObject id) => objects.Contains(id) ? MathF.Max(objects[id].Size.X / grid.Step.X, objects[id].Size.Y / grid.Step.Y) : 1;

    public void FurnishRooms(IReadOnlyList<FurnishedRoom> rooms, IReadOnlyList<SceneRequest> scenes)
    {
        StandScenes(rooms, scenes);
        AddGibs();
    }

    public void StandScenes(IReadOnlyList<FurnishedRoom> rooms, IReadOnlyList<SceneRequest> scenes)
    {
        var held = scenes.ToList();
        var done = new HashSet<int>();
        foreach (var region in rooms.OrderBy(region => scenes.Any(scene => scene.Room == region.Id) ? 0 : 1))
        {
            var type = region.IsHall ? RoomType.Hall : region.Type ?? RoomType.Passage;
            type = Grammar.Aliases.GetValueOrDefault(type, type);
            var own = held.Where(scene => scene.Room == region.Id).ToArray();
            done.Add(region.Id);
            if (!region.IsDressed && own.Length == 0)
            {
                continue;
            }

            var room = new FurnitureRoom(Grid, Occupancy.WallGrid, region.Floor, region.Cells, Reserved);
            var program = region.IsDressed ? Grammar.Types.GetValueOrDefault(type, EmptyProgram) : EmptyProgram;
            if (region.IsLong)
            {
                program = program with { Arrangements = program.Arrangements.Where(arrangement => arrangement.Family != PieceFamily.Table).ToArray() };
            }

            foreach (var scene in new RoomFurnisher(this, room, program, region.IsDressed ? type : null).FurnishRoom(own))
            {
                int[] next = scene.Fallbacks.SkipWhile(done.Contains).ToArray();
                if (next.Length > 0)
                {
                    held.Add(scene with { Room = next[0], Fallbacks = next[1..] });
                }
            }
        }
    }

    private void AddGibs()
    {
        var splatter = Grammar.Splatter;
        var left = Furnished
            .Where(piece => piece.Id == KnownObject.SmallBloodPool)
            .Select(piece => piece.Point)
            .ToList();

        while (left.Count > 0)
        {
            var cluster = new List<PointF> { left[^1] };
            left.RemoveAt(left.Count - 1);
            for (int i = 0; i < cluster.Count; i++)
            {
                var seed = cluster[i];
                cluster.AddRange(left.Where(point => point.DistanceTo(seed) < splatter.GibReach));
                left.RemoveAll(point => point.DistanceTo(seed) < splatter.GibReach);
            }

            for (int gib = cluster.Count >= splatter.GibBlood ? cluster.Count / splatter.BloodPerGib : 0; gib > 0; gib--)
            {
                Furnished.Add(new Decor(KnownObject.FlyingGibs, cluster[Random.Next(cluster.Count)], 0, Random.NextAngle(), default));
            }
        }
    }
}
