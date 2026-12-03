using static ASToolkit.Formats.KnownObject;
using A = ASToolkit.Generation.Furnishing.ArrangementKind;
using F = ASToolkit.Generation.Model.PieceFamily;
using R = ASToolkit.Generation.Model.RoomType;

namespace ASToolkit.Generation.Furnishing;

internal sealed partial record FurnitureGrammar
{
    private static Dictionary<R, RoomProgram> BasementPrograms => new()
    {
        [R.Office] = new(
            [[9.09f, 18.42f], [10.67f, 21.43f], [13.74f, 23.68f], [18.1f, 26.56f]], true, 0.9f,
            [
                new(A.Far, F.Cabinet, 0.57f, 0.85f, [1.53f, 2.86f], 7.69f, [1, 6], new() { [F.Cabinet] = 0.67f, [F.Table] = 0.26f }, MaxPerRoom: 3),
                new(A.Far, F.Table, 0.63f, 0.77f, [1.61f, 3.92f], 7.14f, [1, 4], new() { [F.Table] = 0.69f, [F.Cabinet] = 0.19f, [F.WaterCylinder] = 0.06f }, MaxPerRoom: 6, Signature: true),
                new(A.Near, F.Table, 0.3f, 0.46f, [1.41f, 4.55f], 6.82f, [1, 1], new() { [F.Table] = 0.95f, [F.Cabinet] = 0.05f }, MaxPerRoom: 3),
                new(A.Far, F.Shelf, 0.2f, 0.31f, [1.61f, 3.03f], 3.03f, [1, 2], new() { [F.Shelf] = 0.69f, [F.Cabinet] = 0.15f, [F.Table] = 0.08f, [F.Barrel] = 0.08f }, MaxPerRoom: 2),
                new(A.Grid, F.Table, 0.17f, 0.31f, [1.33f, 1.56f], 1.85f, [2, 9], [], MaxPerRoom: 1, Signature: true),
                new(A.Near, F.Cabinet, 0.27f, 0.23f, [2.44f, 3.12f], 4.55f, [1, 2], new() { [F.Cabinet] = 1 }, MaxPerRoom: 2),
                new(A.Near, F.Shelf, 0.2f, 0.23f, [1.52f, 3.03f], 5.26f, [1, 1], new() { [F.Shelf] = 1 }, MaxPerRoom: 2),
                new(A.Open, F.Table, 0.27f, 0.31f, [1.43f, 2.17f], 3.85f, [1, 1], [], MaxPerRoom: 2)
            ], [], ByWall: true, CoverBelowCells: 800) { OpenSteps = [0.89f, 0, 0.11f, 0] },
        [R.Storage] = new(
            [[20, 28.12f], [17.19f, 30.88f], [20, 28.12f], [20, 28.12f]], true, 0.93f,
            [
                new(A.Near, F.Shelf, 0.93f, 1, [2.86f, 3.85f], 5, [1, 2], new() { [F.Shelf] = 0.96f }, MaxPerRoom: 3),
                new(A.Far, F.Crate, 0.29f, 0.75f, [1.54f, 3.7f], 4.17f, [1, 4], new() { [F.Crate] = 0.75f, [F.Shelf] = 0.17f, [F.Cylinder] = 0.08f }, MaxPerRoom: 2),
                new(A.Far, F.Cabinet, 0.57f, 0.75f, [1.56f, 2.5f], 7.5f, [2, 5], new() { [F.Cabinet] = 0.65f, [F.Shelf] = 0.32f }, MaxPerRoom: 3),
                new(A.Far, F.Shelf, 0.57f, 0.5f, [2.5f, 5], 7.69f, [1, 2], new() { [F.Shelf] = 0.79f, [F.Cabinet] = 0.11f, [F.Cylinder] = 0.05f, [F.Barrel] = 0.05f }, MaxPerRoom: 3, Signature: true),
                new(A.Heap, null, 0.29f, 0.5f, [1.85f, 3.03f], 3.85f, [3, 7], [], MaxPerRoom: 1),
                new(A.Grid, F.Crate, 0.21f, 0.5f, [2.08f, 7.41f], 7.41f, [2, 2], [], MaxPerRoom: 4),
                new(A.Near, F.Cabinet, 0.14f, 0.25f, [1.56f, 2.5f], 2.5f, [1, 1], new() { [F.Cabinet] = 1 }, MaxPerRoom: 1),
                new(A.Open, F.Crate, 0.21f, 0.25f, [1.39f, 4.17f], 4.17f, [1, 1], [], MaxPerRoom: 1)
            ], [], ByWall: true),
        [R.Depot] = new(
            [[4.39f, 5.77f], [1.92f, 5.9f], [4.91f, 8.21f], [2.31f, 6.25f]], true, 0.83f,
            [
                new(A.Heap, null, 0.83f, 0.91f, [0.35f, 0.63f], 0.76f, [3, 15], [], OpenShare: 0.34f, NearShare: 0.1f, MaxPerRoom: 6, Signature: true),
                new(A.Near, F.Container, 0.67f, 0.73f, [0.21f, 0.35f], 0.64f, [1, 2], new() { [F.Container] = 1 }, MaxPerRoom: 2),
                new(A.Near, F.Shelf, 0.42f, 0.45f, [0.36f, 0.38f], 0.46f, [1, 2], new() { [F.Shelf] = 0.93f, [F.Container] = 0.07f }, MaxPerRoom: 4),
                new(A.Grid, F.Container, 0.33f, 0.36f, [0.16f, 0.35f], 0.6f, [2, 2], [], MaxPerRoom: 2),
                new(A.Far, F.Shelf, 0.33f, 0.36f, [0.2f, 0.38f], 0.57f, [1, 1], new() { [F.Shelf] = 0.82f, [F.Cabinet] = 0.18f }, MaxPerRoom: 3),
                new(A.Far, F.Cabinet, 0.25f, 0.27f, [0.09f, 0.2f], 0.2f, [3, 7], new() { [F.Cabinet] = 0.68f, [F.Shelf] = 0.32f }, MaxPerRoom: 2),
                new(A.Far, F.Cylinder, 0.25f, 0.27f, [0.09f, 0.35f], 0.35f, [1, 2], new() { [F.Cylinder] = 1 }, MaxPerRoom: 1),
                new(A.Far, F.Crate, 0.25f, 0.27f, [0.1f, 0.27f], 0.27f, [1, 2], new() { [F.Crate] = 1 }, MaxPerRoom: 3),
                new(A.Near, F.Table, 0.17f, 0.18f, [0.33f, 0.38f], 0.38f, [1, 1], new() { [F.Table] = 1 }, MaxPerRoom: 2),
                new(A.Grid, F.Barrel, 0.17f, 0.18f, [0.16f, 0.35f], 0.35f, [2, 2], [], MaxPerRoom: 1),
                new(A.Open, F.Container, 0.58f, 0.55f, [0.16f, 0.24f], 1.56f, [1, 1], [], MaxPerRoom: 2),
                new(A.Open, F.Truck, 0.25f, 0.27f, [0.16f, 0.38f], 0.38f, [1, 1], [], MaxPerRoom: 1),
                new(A.Open, F.Shelf, 0.17f, 0.18f, [0.32f, 0.76f], 0.76f, [1, 1], [], MaxPerRoom: 2)
            ], [], ByWall: false) { OpenSteps = [0.88f, 0.06f, 0.06f, 0] },
        [R.Hall] = new(
            [[0, 0], [0, 4.69f], [0, 14.29f], [8.7f, 15.97f]], false, 0,
            [
                new(A.Heap, null, 0.31f, 0.44f, [1.33f, 1.64f], 4.41f, [3, 5], [], NearShare: 0.11f, MaxPerRoom: 4),
                new(A.Far, F.Machine, 0.15f, 0.22f, [0.55f, 0.78f], 0.78f, [1, 1], new() { [F.Machine] = 1 }, MaxPerRoom: 1)
            ], [], ByWall: true)
    };

    private static HeapRule BasementHeap => new(
        new() { [F.Container] = 0.74f, [F.Crate] = 0.12f, [F.Barrel] = 0.1f },
        new()
        {
            [F.Crate] = new() { [F.Crate] = 0.9f, [F.Barrel] = 0.1f },
            [F.Container] = new() { [F.Crate] = 0.54f, [F.Container] = 0.23f, [F.Barrel] = 0.14f, [F.Cylinder] = 0.09f },
            [F.Cylinder] = new() { [F.Crate] = 0.53f, [F.Container] = 0.19f, [F.Barrel] = 0.17f, [F.Cylinder] = 0.1f },
            [F.Barrel] = new() { [F.Barrel] = 0.67f, [F.Cylinder] = 0.27f, [F.Crate] = 0.07f },
            [F.Truck] = new() { [F.Crate] = 0.53f, [F.Container] = 0.19f, [F.Barrel] = 0.17f, [F.Cylinder] = 0.1f }
        },
        [3, 12],
        GroupOffsets(
        [
            new(F.Barrel, F.Barrel, [new(0, 0.7f), new(0, -0.7f), new(0.7f, 0), new(-0.5f, -0.1f), new(0.5f, 0.1f), new(0.5f, 0.3f), new(-0.5f, -0.3f), new(-0.1f, 0.8f)]),
            new(F.Barrel, F.Container, [new(-0.4f, -0.9f), new(0.8f, -0.2f), new(0.9f, -0.5f), new(0.9f, 0.7f), new(0.2f, 1.1f), new(0.4f, -0.9f), new(0.9f, -0.2f), new(0.9f, 0.4f)]),
            new(F.Barrel, F.Crate, [new(-0.7f, 0), new(-0.7f, 0.6f), new(0.1f, -0.8f), new(-0.6f, -0.4f), new(-0.5f, 0.5f), new(-0.7f, -0.1f), new(-0.7f, 0.9f), new(0.4f, -0.9f)]),
            new(F.Barrel, F.Cylinder, [new(-0.3f, -0.4f), new(0.3f, 0.4f), new(-0.1f, -0.3f), new(0.6f, -0.1f), new(0.5f, -0.6f), new(-0.7f, -0.2f), new(-0.5f, -0.6f), new(0.2f, 0.4f)]),
            new(F.Container, F.Container, [new(-1.5f, 0), new(-1.6f, -0.2f), new(-0.2f, -2.6f), new(-0.2f, 2.6f), new(0.2f, 1.5f), new(-0.1f, -1.6f), new(1.5f, 0), new(-0.3f, 1.4f)]),
            new(F.Container, F.Crate, [new(-0.2f, 0.9f), new(-0.1f, 0.9f), new(-0.9f, -0.3f), new(-0.9f, -0.2f), new(-1.3f, -0.1f), new(0.5f, 0.9f), new(-0.4f, 1), new(-1, 0.4f)]),
            new(F.Container, F.Cylinder, [new(0.5f, 0.7f), new(-0.9f, 0.2f), new(0.5f, 0.8f), new(-0.3f, -1), new(-0.8f, -0.9f), new(-0.8f, -0.2f), new(-1, -0.1f), new(0.1f, 0.8f)]),
            new(F.Crate, F.Crate, [new(-0.2f, 0.7f), new(-0.2f, -0.5f), new(-0.6f, 0.4f), new(0.4f, 0.3f), new(0.7f, -0.2f), new(0, 0.9f), new(0, -0.9f), new(-0.6f, -0.2f)]),
            new(F.Cylinder, F.Cylinder, [new(0.3f, 0.3f), new(0.2f, -1), new(-0.3f, -0.3f), new(0.4f, 0.4f), new(-0.4f, -0.4f), new(0, -0.8f), new(-0.1f, 0.4f), new(0.1f, -0.4f)])
        ]),
        new()
        {
            [new(F.Barrel, F.Barrel)] = 30,
            [new(F.Barrel, F.Container)] = 19,
            [new(F.Barrel, F.Crate)] = 12,
            [new(F.Barrel, F.Cylinder)] = 11,
            [new(F.Container, F.Container)] = 18,
            [new(F.Container, F.Crate)] = 51,
            [new(F.Container, F.Cylinder)] = 16,
            [new(F.Crate, F.Crate)] = 116,
            [new(F.Crate, F.Cylinder)] = 4,
            [new(F.Crate, F.Truck)] = 3,
            [new(F.Cylinder, F.Cylinder)] = 14
        },
        new() { [F.Container] = new(0.09f, new() { [F.Container] = 1 }, 60, [new(0.3f, 0.5f), new(0.6f, 0.4f), new(-0.1f, -0.7f), new(-0.1f, 0.8f), new(-0.2f, -0.7f), new(0.2f, 0.1f), new(0.2f, 0.8f), new(0.6f, 0.3f)]) },
        0.02f,
        [new(-0.5f, 1.5f)]);

    private static Dictionary<F, FamilyIds> BasementIds => new()
    {
        [F.Table] = new(new() { [Table] = 38 }, 0, 0),
        [F.Cabinet] = new(new() { [Cabinet] = 40 }, 0, 0),
        [F.Shelf] = new(new() { [Shelves] = 35 }, 0, 0),
        [F.Crate] = new(new() { [Crate] = 16 }, 0, 0),
        [F.WaterCylinder] = new(new() { [WaterCylinder] = 8 }, 0, 0),
        [F.Barrel] = new(new() { [Barrel] = 16, [RadioactiveBarrel] = 2 }, 0, 0),
        [F.Container] = new(new() { [Container] = 7, [Container2Alt] = 6, [Container2] = 1 }, 0.43f, 0.25f),
        [F.Cylinder] = new(new() { [Cylinder] = 15 }, 0, 0),
        [F.Machine] = new(new() { [ElectricPanel] = 13 }, 0, 0)
    };

    private static Dictionary<R, RoomProgram> ConcretePrograms => new()
    {
        [R.Hall] = new(
            [[0, 0], [0, 0], [0, 0], [0, 6.82f]], false, 0,
            [
                new(A.Heap, null, 0.16f, 0.19f, [0.57f, 0.68f], 1.36f, [5, 13], [], MaxPerRoom: 4)
            ], [], ByWall: true),
        [R.Depot] = new(
            [[23.19f, 45.1f], [8.33f, 33.33f], [26.09f, 43.75f], [17.86f, 28.09f]], true, 1,
            [
                new(A.Heap, null, 1, 1, [2, 2.67f], 4.69f, [4, 21], [], OpenShare: 0.42f, NearShare: 0.02f, MaxPerRoom: 7, Signature: true),
                new(A.Far, F.Shelf, 0.46f, 0.46f, [0.83f, 1.45f], 2.11f, [1, 6], new() { [F.Shelf] = 0.65f, [F.Cabinet] = 0.32f }, MaxPerRoom: 4),
                new(A.Far, F.Cabinet, 0.38f, 0.38f, [0.31f, 2], 3.64f, [2, 10], new() { [F.Cabinet] = 0.63f, [F.Shelf] = 0.29f }, MaxPerRoom: 3),
                new(A.Far, F.Container, 0.31f, 0.31f, [0.45f, 0.82f], 0.98f, [1, 2], new() { [F.Container] = 0.86f, [F.Crate] = 0.14f }, MaxPerRoom: 1),
                new(A.Far, F.Crate, 0.23f, 0.23f, [0.31f, 0.98f], 0.98f, [1, 5], new() { [F.Crate] = 0.75f, [F.Shelf] = 0.25f }, MaxPerRoom: 1),
                new(A.Grid, F.Container, 0.23f, 0.23f, [0.36f, 0.67f], 0.67f, [2, 2], [], MaxPerRoom: 1),
                new(A.Near, F.Container, 0.15f, 0.15f, [0.67f, 1.56f], 1.56f, [1, 3], new() { [F.Container] = 0.75f, [F.Shelf] = 0.25f }, MaxPerRoom: 1),
                new(A.Near, F.Shelf, 0.15f, 0.15f, [0.67f, 1.05f], 1.05f, [2, 3], new() { [F.Shelf] = 0.8f, [F.Barrel] = 0.2f }, MaxPerRoom: 1),
                new(A.Grid, F.Shelf, 0.15f, 0.15f, [0.31f, 1.05f], 1.05f, [2, 3], [], MaxPerRoom: 1),
                new(A.Open, F.Container, 0.54f, 0.54f, [0.38f, 0.89f], 1.33f, [1, 1], [], MaxPerRoom: 3),
                new(A.Open, F.Truck, 0.23f, 0.23f, [0.31f, 1.56f], 1.56f, [1, 1], [], MaxPerRoom: 1),
                new(A.Open, F.Crate, 0.23f, 0.23f, [0.88f, 1.82f], 1.82f, [1, 1], [], MaxPerRoom: 1),
                new(A.Open, F.Barrel, 0.15f, 0.15f, [0.31f, 2.11f], 2.11f, [1, 1], [], MaxPerRoom: 2)
            ], [], ByWall: true, CoverBelowCells: 800) { OpenSteps = [0.61f, 0.13f, 0.1f, 0.16f] }
    };

    private static HeapRule ConcreteHeap => new(
        new() { [F.Container] = 0.8f, [F.Crate] = 0.11f, [F.Barrel] = 0.06f },
        new()
        {
            [F.Container] = new() { [F.Crate] = 0.51f, [F.Container] = 0.3f, [F.Barrel] = 0.13f, [F.Cylinder] = 0.06f },
            [F.Cylinder] = new() { [F.Crate] = 0.6f, [F.Barrel] = 0.2f, [F.Cylinder] = 0.2f },
            [F.Crate] = new() { [F.Crate] = 0.88f, [F.Barrel] = 0.12f },
            [F.Barrel] = new() { [F.Barrel] = 0.62f, [F.Cylinder] = 0.38f }
        },
        [4, 20],
        GroupOffsets(
        [
            new(F.Barrel, F.Barrel, [new(0, 0.5f), new(-0.6f, 0), new(0.6f, 0), new(0, -0.5f), new(0.1f, 0.7f), new(-0.5f, 0), new(-0.1f, -0.5f), new(0.4f, 0)]),
            new(F.Barrel, F.Container, [new(-0.6f, -0.8f), new(-0.4f, -0.7f), new(0.1f, -0.8f), new(0.8f, 0.4f), new(0.9f, 0.2f), new(-1.1f, -0.4f), new(-0.4f, -0.8f), new(-0.1f, -1)]),
            new(F.Barrel, F.Crate, [new(0, -0.5f), new(-0.4f, 0.6f), new(-0.6f, -0.1f), new(-0.1f, -0.4f), new(1, -0.5f), new(0.2f, -0.7f), new(0.6f, 0), new(-0.4f, -0.7f)]),
            new(F.Barrel, F.Cylinder, [new(-0.6f, 0.4f), new(0, 0.5f), new(0.2f, -0.1f), new(-0.1f, -0.6f), new(-0.4f, 0.2f), new(0, -0.3f), new(0.2f, -0.4f), new(-0.8f, -0.3f)]),
            new(F.Container, F.Container, [new(-1.2f, 0), new(0, -1.4f), new(-0.1f, 1.3f), new(-1.3f, 0.1f), new(0, 1.4f), new(1.2f, -0.1f), new(0.1f, 1.4f), new(-1.2f, 0.1f)]),
            new(F.Container, F.Crate, [new(0.1f, 0.8f), new(0.1f, 0.9f), new(-0.8f, -0.1f), new(-0.9f, -0.4f), new(-0.9f, -0.3f), new(0.2f, 0.9f), new(-0.8f, 0.2f), new(-0.8f, 0.1f)]),
            new(F.Container, F.Cylinder, [new(-0.8f, -0.2f), new(0, 0.8f), new(-0.9f, 0.4f), new(-0.1f, -1), new(1.5f, 0.1f), new(-0.6f, 0.7f), new(-0.8f, 0), new(-0.7f, 0.9f)]),
            new(F.Crate, F.Crate, [new(0.5f, 0), new(0, -0.6f), new(-0.5f, 0), new(0, 0.5f), new(0, 0.6f), new(0, -0.5f), new(0.6f, 0), new(0.2f, 0.5f)]),
            new(F.Crate, F.Cylinder, [new(0.8f, 0.1f), new(-0.3f, -0.1f), new(-0.4f, -0.3f), new(-0.7f, 0), new(0, -0.6f), new(0.6f, -0.5f)]),
            new(F.Cylinder, F.Cylinder, [new(0.3f, 0), new(0, 0.3f), new(0.1f, 0.8f), new(0, -0.3f), new(-0.3f, -0.2f), new(0.2f, -0.7f), new(0.3f, 0.2f), new(0, -0.8f)])
        ]),
        new()
        {
            [new(F.Barrel, F.Barrel)] = 46,
            [new(F.Barrel, F.Container)] = 30,
            [new(F.Barrel, F.Crate)] = 41,
            [new(F.Barrel, F.Cylinder)] = 17,
            [new(F.Container, F.Container)] = 79,
            [new(F.Container, F.Crate)] = 126,
            [new(F.Container, F.Cylinder)] = 16,
            [new(F.Container, F.Truck)] = 2,
            [new(F.Crate, F.Crate)] = 246,
            [new(F.Crate, F.Cylinder)] = 11,
            [new(F.Crate, F.Truck)] = 1,
            [new(F.Cylinder, F.Cylinder)] = 23
        },
        new() { [F.Container] = new(0.1f, new() { [F.Container] = 1 }, 60, [new(0, -0.7f), new(0.6f, 0), new(0.6f, 0.2f), new(-0.5f, 0), new(0.7f, 0), new(-0.9f, 0.1f), new(0, -0.6f), new(-0.5f, 0.1f)]) },
        0.12f,
        [new(-1.3f, -0.7f), new(0, 1.7f), new(-0.8f, 1.1f), new(-1.7f, -0.7f), new(1.7f, 0.1f), new(-1.6f, -0.2f), new(-1.8f, 0.1f), new(1.6f, -0.8f)]);

    private static Dictionary<F, FamilyIds> ConcreteIds => new()
    {
        [F.Table] = new(new() { [Table] = 10 }, 0, 0),
        [F.Cabinet] = new(new() { [Cabinet] = 17 }, 0, 0),
        [F.Container] = new(new() { [Container2Alt] = 13, [Container] = 4, [Container2] = 1 }, 0.67f, 0.38f),
        [F.Crate] = new(new() { [Crate] = 21 }, 0, 0),
        [F.Shelf] = new(new() { [Shelves] = 23 }, 0, 0),
        [F.Cylinder] = new(new() { [Cylinder] = 10 }, 0, 0),
        [F.Barrel] = new(new() { [Barrel] = 10, [RadioactiveBarrel] = 5 }, 0.13f, 0.25f),
        [F.Truck] = new(new() { [Truck] = 9 }, 0, 0)
    };
}
