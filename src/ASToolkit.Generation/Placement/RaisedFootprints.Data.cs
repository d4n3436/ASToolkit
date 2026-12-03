using ASToolkit.Formats;

namespace ASToolkit.Generation.Placement;

internal static partial class RaisedFootprints
{
    private static readonly Dictionary<KnownObject, Box[][]> Footprints = new()
    {
        [KnownObject.BigComputer] =
        [
            [new(new(-34f, -14f), new(8f, 4f)), new(new(-30f, -6f), new(20f, 4f)), new(new(-30f, 2f), new(28f, 4f)), new(new(-18f, 10f), new(32f, 4f)), new(new(-10f, 18f), new(24f, 4f)), new(new(-14f, 26f), new(12f, 4f))],
            [new(new(22f, -14f), new(8f, 4f)), new(new(22f, -6f), new(24f, 4f)), new(new(18f, 2f), new(28f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(2f, 18f), new(20f, 4f)), new(new(2f, 26f), new(12f, 4f))],
            [new(new(-34f, -14f), new(8f, 4f)), new(new(-30f, -6f), new(20f, 4f)), new(new(-30f, 2f), new(28f, 4f)), new(new(-18f, 10f), new(32f, 4f)), new(new(-10f, 18f), new(24f, 4f)), new(new(-14f, 26f), new(12f, 4f))],
            [new(new(22f, -14f), new(8f, 4f)), new(new(22f, -6f), new(24f, 4f)), new(new(18f, 2f), new(28f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(2f, 18f), new(20f, 4f)), new(new(2f, 26f), new(12f, 4f))],
            [new(new(-30f, -14f), new(12f, 4f)), new(new(-30f, -6f), new(20f, 4f)), new(new(-26f, 2f), new(24f, 4f)), new(new(-10f, 10f), new(24f, 4f)), new(new(-6f, 18f), new(20f, 4f)), new(new(-6f, 26f), new(4f, 4f))],
            [new(new(22f, -14f), new(8f, 4f)), new(new(18f, -6f), new(20f, 4f)), new(new(14f, 2f), new(24f, 4f)), new(new(2f, 10f), new(20f, 4f)), new(new(-2f, 18f), new(16f, 4f))],
            [new(new(-38f, -6f), new(12f, 4f)), new(new(-30f, 2f), new(28f, 4f)), new(new(-18f, 10f), new(32f, 4f)), new(new(-10f, 18f), new(24f, 4f)), new(new(-14f, 26f), new(12f, 4f))],
            [new(new(22f, -14f), new(8f, 4f)), new(new(26f, -6f), new(20f, 4f)), new(new(22f, 2f), new(24f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(2f, 18f), new(20f, 4f)), new(new(2f, 26f), new(12f, 4f))],
            [],
            [],
            [],
            [],
            [],
            [],
        ],
        [KnownObject.ElectricPanel] =
        [
            [new(new(-2f, -6f), new(8f, 4f)), new(new(2f, 2f), new(12f, 4f))],
            [new(new(2f, -6f), new(12f, 4f)), new(new(-2f, 2f), new(8f, 4f))],
        ],
        [KnownObject.Container] =
        [
            [new(new(-2f, -38f), new(8f, 4f)), new(new(-2f, -30f), new(16f, 4f)), new(new(-6f, -22f), new(28f, 4f)), new(new(-2f, -14f), new(40f, 4f)), new(new(-6f, -2f), new(52f, 8f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(-2f, 26f), new(16f, 4f)), new(new(-2f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(6f, -14f), new(48f, 4f)), new(new(2f, -6f), new(52f, 4f)), new(new(-2f, 2f), new(48f, 4f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(2f, 26f), new(20f, 4f)), new(new(6f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(2f, -14f), new(44f, 4f)), new(new(-2f, -6f), new(48f, 4f)), new(new(-10f, 2f), new(48f, 4f)), new(new(-10f, 10f), new(40f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(6f, 26f), new(16f, 4f))],
        ],
        [KnownObject.Shelves] =
        [
            [new(new(14f, -38f), new(8f, 4f)), new(new(14f, -30f), new(16f, 4f)), new(new(14f, -22f), new(24f, 4f)), new(new(2f, -14f), new(28f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-22f, 2f), new(28f, 4f)), new(new(-30f, 10f), new(20f, 4f)), new(new(-30f, 18f), new(12f, 4f)), new(new(-30f, 26f), new(4f, 4f))],
            [new(new(-22f, -46f), new(4f, 4f)), new(new(-30f, -38f), new(4f, 4f)), new(new(-26f, -30f), new(16f, 4f)), new(new(-26f, -22f), new(24f, 4f)), new(new(-18f, -14f), new(24f, 4f)), new(new(-6f, -6f), new(28f, 4f)), new(new(6f, 2f), new(24f, 4f)), new(new(14f, 10f), new(24f, 4f)), new(new(14f, 18f), new(8f, 4f))],
            [new(new(-30f, -22f), new(20f, 4f)), new(new(-18f, -14f), new(32f, 4f)), new(new(26f, -14f), new(4f, 4f)), new(new(-10f, -6f), new(48f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(26f, 10f), new(12f, 4f))],
            [new(new(-34f, -46f), new(8f, 4f)), new(new(-10f, -46f), new(8f, 4f)), new(new(-22f, -38f), new(20f, 4f)), new(new(-54f, -30f), new(12f, 4f)), new(new(-10f, -30f), new(24f, 4f)), new(new(-42f, -22f), new(32f, 4f)), new(new(18f, -22f), new(12f, 4f)), new(new(-46f, -10f), new(12f, 8f)), new(new(-14f, -14f), new(12f, 4f)), new(new(34f, -14f), new(12f, 4f)), new(new(-2f, -6f), new(16f, 4f)), new(new(46f, -6f), new(16f, 4f)), new(new(-30f, 2f), new(12f, 4f)), new(new(10f, 2f), new(12f, 4f)), new(new(42f, 2f), new(12f, 4f)), new(new(-22f, 10f), new(12f, 4f)), new(new(34f, 10f), new(20f, 4f)), new(new(-6f, 18f), new(12f, 4f)), new(new(26f, 18f), new(12f, 4f)), new(new(14f, 26f), new(16f, 4f)), new(new(10f, 34f), new(4f, 4f))],
            [new(new(14f, -50f), new(16f, 8f)), new(new(-2f, -38f), new(8f, 4f)), new(new(34f, -38f), new(12f, 4f)), new(new(-10f, -30f), new(8f, 4f)), new(new(38f, -30f), new(24f, 4f)), new(new(-18f, -22f), new(8f, 4f)), new(new(22f, -22f), new(16f, 4f)), new(new(58f, -22f), new(12f, 4f)), new(new(-26f, -14f), new(8f, 4f)), new(new(10f, -14f), new(12f, 4f)), new(new(46f, -14f), new(8f, 4f)), new(new(-38f, -6f), new(12f, 4f)), new(new(-2f, -6f), new(8f, 4f)), new(new(38f, -6f), new(8f, 4f)), new(new(-22f, 2f), new(20f, 4f)), new(new(30f, 2f), new(8f, 4f)), new(new(-14f, 10f), new(12f, 4f)), new(new(22f, 10f), new(8f, 4f)), new(new(6f, 18f), new(16f, 4f)), new(new(-22f, 26f), new(4f, 4f)), new(new(14f, 26f), new(8f, 4f)), new(new(-14f, 34f), new(4f, 4f))],
        ],
        [KnownObject.Table] =
        [
            [new(new(10f, -30f), new(12f, 4f)), new(new(10f, -22f), new(28f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(-2f, -6f), new(40f, 4f)), new(new(-14f, 2f), new(36f, 4f)), new(new(-18f, 10f), new(32f, 4f)), new(new(-22f, 18f), new(20f, 4f)), new(new(-18f, 26f), new(8f, 4f))],
            [new(new(-18f, -30f), new(16f, 4f)), new(new(-18f, -22f), new(24f, 4f)), new(new(-14f, -14f), new(36f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(10f, 18f), new(20f, 4f)), new(new(14f, 26f), new(8f, 4f))],
            [new(new(10f, -30f), new(12f, 4f)), new(new(10f, -22f), new(28f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(2f, -6f), new(36f, 4f)), new(new(-14f, 2f), new(36f, 4f)), new(new(-18f, 10f), new(32f, 4f)), new(new(-18f, 18f), new(24f, 4f)), new(new(-18f, 26f), new(8f, 4f))],
            [new(new(-18f, -30f), new(16f, 4f)), new(new(-18f, -22f), new(24f, 4f)), new(new(-18f, -14f), new(32f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(10f, 18f), new(20f, 4f)), new(new(10f, 26f), new(12f, 4f))],
            [new(new(6f, -30f), new(8f, 4f)), new(new(10f, -22f), new(20f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(-2f, -6f), new(32f, 4f)), new(new(-10f, 2f), new(32f, 4f)), new(new(-14f, 10f), new(28f, 4f)), new(new(-18f, 18f), new(16f, 4f)), new(new(-14f, 26f), new(4f, 4f))],
            [new(new(-14f, -30f), new(12f, 4f)), new(new(-14f, -22f), new(20f, 4f)), new(new(-14f, -14f), new(28f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(6f, 10f), new(24f, 4f)), new(new(6f, 18f), new(16f, 4f))],
            [new(new(10f, -30f), new(12f, 4f)), new(new(10f, -22f), new(20f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(-2f, -6f), new(32f, 4f)), new(new(-10f, 2f), new(32f, 4f)), new(new(-14f, 10f), new(28f, 4f)), new(new(-14f, 18f), new(12f, 4f))],
            [new(new(-14f, -30f), new(12f, 4f)), new(new(-14f, -22f), new(20f, 4f)), new(new(-14f, -14f), new(28f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(6f, 18f), new(16f, 4f)), new(new(10f, 26f), new(4f, 4f))],
            [new(new(6f, -30f), new(8f, 4f)), new(new(10f, -22f), new(20f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(-2f, -6f), new(32f, 4f)), new(new(-10f, 2f), new(32f, 4f)), new(new(-14f, 10f), new(28f, 4f)), new(new(-18f, 18f), new(16f, 4f)), new(new(-14f, 26f), new(4f, 4f))],
            [new(new(-14f, -30f), new(12f, 4f)), new(new(-14f, -22f), new(20f, 4f)), new(new(-14f, -14f), new(28f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(6f, 10f), new(24f, 4f)), new(new(6f, 18f), new(16f, 4f))],
            [new(new(10f, -30f), new(12f, 4f)), new(new(10f, -22f), new(20f, 4f)), new(new(6f, -14f), new(32f, 4f)), new(new(-2f, -6f), new(32f, 4f)), new(new(-10f, 2f), new(32f, 4f)), new(new(-14f, 10f), new(28f, 4f)), new(new(-14f, 18f), new(12f, 4f))],
            [new(new(-14f, -30f), new(12f, 4f)), new(new(-14f, -22f), new(20f, 4f)), new(new(-14f, -14f), new(28f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(2f, 2f), new(36f, 4f)), new(new(10f, 10f), new(28f, 4f)), new(new(6f, 18f), new(16f, 4f)), new(new(10f, 26f), new(4f, 4f))],
        ],
        [KnownObject.WaterCylinder] =
        [
            [new(new(-6f, -10f), new(12f, 8f)), new(new(-10f, 2f), new(8f, 4f))],
            [new(new(-6f, -10f), new(12f, 8f)), new(new(-10f, 2f), new(8f, 4f))],
        ],
        [KnownObject.Plant] =
        [
            [new(new(-10f, -14f), new(8f, 4f)), new(new(-6f, -2f), new(12f, 8f))],
            [new(new(-6f, -6f), new(12f, 12f))],
            [new(new(-10f, -10f), new(16f, 8f)), new(new(-6f, 2f), new(12f, 4f))],
            [new(new(-6f, -14f), new(12f, 4f)), new(new(-10f, -2f), new(16f, 8f))],
        ],
        [KnownObject.Cabinet] =
        [
            [new(new(-22f, -22f), new(12f, 4f)), new(new(-14f, -14f), new(20f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-2f, 2f), new(24f, 4f)), new(new(-2f, 10f), new(8f, 4f))],
            [new(new(2f, -22f), new(12f, 4f)), new(new(2f, -14f), new(20f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-14f, 2f), new(20f, 4f)), new(new(-18f, 10f), new(8f, 4f))],
            [new(new(-22f, -22f), new(12f, 4f)), new(new(-14f, -14f), new(20f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(2f, 2f), new(20f, 4f)), new(new(-2f, 10f), new(8f, 4f))],
            [new(new(2f, -22f), new(12f, 4f)), new(new(2f, -14f), new(20f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-14f, 2f), new(20f, 4f)), new(new(-18f, 10f), new(8f, 4f))],
            [new(new(-14f, -22f), new(4f, 4f)), new(new(-10f, -14f), new(16f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-10f, 2f), new(16f, 4f)), new(new(-6f, 10f), new(4f, 4f))],
            [new(new(-2f, -22f), new(8f, 4f)), new(new(-2f, -14f), new(16f, 4f)), new(new(-6f, -6f), new(20f, 4f)), new(new(-10f, 2f), new(16f, 4f))],
            [new(new(-14f, -22f), new(4f, 4f)), new(new(-10f, -14f), new(16f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-10f, 2f), new(16f, 4f)), new(new(-6f, 10f), new(4f, 4f))],
            [new(new(-2f, -22f), new(8f, 4f)), new(new(-2f, -14f), new(16f, 4f)), new(new(-6f, -6f), new(20f, 4f)), new(new(-10f, 2f), new(16f, 4f))],
            [new(new(-6f, -14f), new(12f, 4f)), new(new(-10f, -6f), new(16f, 4f)), new(new(-10f, 2f), new(8f, 4f))],
            [new(new(-6f, -14f), new(12f, 4f)), new(new(-10f, -6f), new(16f, 4f)), new(new(-2f, 2f), new(8f, 4f))],
            [],
            [],
        ],
        [KnownObject.ExperimentFlasks] =
        [
            [new(new(-2f, -22f), new(16f, 4f)), new(new(-2f, -14f), new(24f, 4f)), new(new(-6f, -2f), new(28f, 8f)), new(new(-2f, 10f), new(24f, 4f)), new(new(6f, 18f), new(16f, 4f))],
            [new(new(-14f, -22f), new(12f, 4f)), new(new(22f, -22f), new(8f, 4f)), new(new(2f, -14f), new(36f, 4f)), new(new(-2f, -6f), new(32f, 4f)), new(new(-6f, 2f), new(28f, 4f)), new(new(-6f, 10f), new(20f, 4f))],
            [new(new(-2f, -14f), new(8f, 4f)), new(new(-6f, -6f), new(20f, 4f)), new(new(-6f, 2f), new(12f, 4f))],
            [new(new(-2f, -14f), new(8f, 4f)), new(new(-6f, -6f), new(20f, 4f)), new(new(-6f, 2f), new(12f, 4f))],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
        ],
        [KnownObject.GeneratorDead] =
        [
            [new(new(-2f, -14f), new(16f, 4f)), new(new(-6f, -6f), new(36f, 4f)), new(new(-2f, 2f), new(16f, 4f)), new(new(-2f, 14f), new(8f, 8f))],
        ],
        [KnownObject.Transformer] =
        [
            [new(new(10f, -22f), new(12f, 4f)), new(new(2f, -14f), new(20f, 4f)), new(new(-10f, -2f), new(24f, 8f)), new(new(-14f, 10f), new(20f, 4f))],
            [new(new(-26f, -22f), new(8f, 4f)), new(new(-14f, -14f), new(20f, 4f)), new(new(-10f, -6f), new(24f, 4f)), new(new(-2f, 2f), new(24f, 4f)), new(new(2f, 10f), new(20f, 4f))],
        ],
        [KnownObject.Container2] =
        [
            [new(new(-2f, -38f), new(8f, 4f)), new(new(-2f, -30f), new(16f, 4f)), new(new(-6f, -22f), new(28f, 4f)), new(new(-2f, -14f), new(40f, 4f)), new(new(-6f, -2f), new(52f, 8f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(-2f, 26f), new(16f, 4f)), new(new(-2f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(6f, -14f), new(48f, 4f)), new(new(2f, -6f), new(52f, 4f)), new(new(-2f, 2f), new(48f, 4f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(2f, 26f), new(20f, 4f)), new(new(6f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(2f, -14f), new(44f, 4f)), new(new(-2f, -6f), new(48f, 4f)), new(new(-10f, 2f), new(48f, 4f)), new(new(-10f, 10f), new(40f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(6f, 26f), new(16f, 4f))],
        ],
        [KnownObject.Container2Alt] =
        [
            [new(new(-2f, -38f), new(8f, 4f)), new(new(-2f, -30f), new(16f, 4f)), new(new(-6f, -22f), new(28f, 4f)), new(new(-2f, -14f), new(40f, 4f)), new(new(-6f, -2f), new(52f, 8f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(-2f, 26f), new(16f, 4f)), new(new(-2f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(6f, -14f), new(48f, 4f)), new(new(2f, -6f), new(52f, 4f)), new(new(-2f, 2f), new(48f, 4f)), new(new(-6f, 10f), new(44f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(2f, 26f), new(20f, 4f)), new(new(6f, 34f), new(8f, 4f))],
            [new(new(-10f, -38f), new(8f, 4f)), new(new(-6f, -30f), new(20f, 4f)), new(new(-2f, -22f), new(32f, 4f)), new(new(2f, -14f), new(44f, 4f)), new(new(-2f, -6f), new(48f, 4f)), new(new(-10f, 2f), new(48f, 4f)), new(new(-10f, 10f), new(40f, 4f)), new(new(-2f, 18f), new(32f, 4f)), new(new(6f, 26f), new(16f, 4f))],
        ],
        [KnownObject.ZDummy] =
        [
            [new(new(10f, -38f), new(12f, 4f)), new(new(10f, -30f), new(28f, 4f)), new(new(10f, -22f), new(36f, 4f)), new(new(6f, -14f), new(48f, 4f)), new(new(2f, -6f), new(52f, 4f)), new(new(-10f, 2f), new(48f, 4f)), new(new(-14f, 10f), new(44f, 4f)), new(new(-14f, 18f), new(36f, 4f)), new(new(-18f, 26f), new(24f, 4f)), new(new(-14f, 34f), new(12f, 4f))],
            [new(new(-14f, -38f), new(12f, 4f)), new(new(-18f, -30f), new(24f, 4f)), new(new(-14f, -22f), new(36f, 4f)), new(new(-14f, -14f), new(44f, 4f)), new(new(-6f, -6f), new(52f, 4f)), new(new(2f, 2f), new(52f, 4f)), new(new(10f, 10f), new(44f, 4f)), new(new(10f, 18f), new(36f, 4f)), new(new(10f, 26f), new(20f, 4f)), new(new(10f, 34f), new(12f, 4f))],
        ],
    };
}
