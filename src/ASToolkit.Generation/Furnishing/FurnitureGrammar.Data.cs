using ASToolkit.Formats;
using ASToolkit.Generation.Model;
using static ASToolkit.Formats.KnownObject;
using A = ASToolkit.Generation.Furnishing.ArrangementKind;
using F = ASToolkit.Generation.Model.PieceFamily;
using R = ASToolkit.Generation.Model.RoomType;

namespace ASToolkit.Generation.Furnishing;

internal sealed partial record FurnitureGrammar
{
    private static readonly Dictionary<R, RoomProgram> Programs = new()
    {
        [R.Hall] = new(
            [[0, 0], [0, 0.11f], [0, 0], [0, 0.79f]], false, 0,
            [
                new(A.Heap, null, 0.21f, 0.27f, [0.09f, 0.24f], 0.74f, [4, 12], [], NearShare: 0.06f)
            ],
            GroupModules(
            [
                new(Plant, 64, [new(Chair, 0, -0.74f, -0.45f, -4, 177, 0.25f)]),
                new(Table, 0,
                [
                    new(Chair, 0, -0.03f, 0.83f, 0, 42, 1), new(Computer, 0, -0.22f, 0, 32, 128, 0.25f), new(ComputerDead, 0, 0.02f, -0.02f, 32, 128, 0.25f),
                    new(TestTubes, 0, -0.01f, 0.06f, 31, 213, 0.5f), new(TestTubes, 1, 0.09f, -0.17f, 31, 0, 0.5f), new(TestTubes, 2, 0, 0, 31, 170, 0.25f),
                    new(TestTubes, 3, 0.2f, -0.2f, 31, 0, 0.25f), new(LabEquipment, 2, 0.34f, 0.05f, 31, 0, 0.25f), new(LabEquipment, 3, -0.33f, -0.05f, 31, 85, 0.25f),
                    new(LabEquipment, 4, 0.33f, 0.05f, 31, 0, 0.25f)
                ]),
                new(Table, 192, [new(Chair, 0, -0.82f, 0.4f, 0, 85, 1), new(Boxes, 0, 0.03f, 0.47f, 32, 80, 0.2f)]),
                new(Table, 85, [new(Chair, 0, -0.14f, 0.89f, 0, 128, 1), new(ComputerDead, 0, 0.09f, -0.04f, 32, 0, 0.22f), new(TestTubes, 0, -0.21f, 0.06f, 32, 0, 0.22f)]),
                new(Table, 64,
                [
                    new(Chair, 0, 0.98f, -0.45f, 0, 202, 0.31f), new(Computer, 0, 0.02f, -0.05f, 31, 235, 0.5f), new(ComputerDead, 0, -0.05f, 0.09f, 33, 224, 0.25f),
                    new(TestTubes, 0, -0.06f, 0.22f, 32, 85, 0.25f)
                ]),
                new(Table, 128,
                [
                    new(Chair, 0, 0.06f, 0.74f, 0, 170, 1), new(ComputerDead, 0, 0.15f, -0.1f, 32, 128, 0.5f), new(TestTubes, 0, 0.33f, 0, 32, 0, 0.5f),
                    new(TestTubes, 1, 0.44f, 0.16f, 32, 64, 0.25f)
                ]),
                new(Table, 106,
                [
                    new(Chair, 0, -0.62f, 0.27f, 0, 106, 1), new(TestTubes, 0, 0.05f, 0.12f, 32, 170, 0.83f), new(TestTubes, 1, 0.05f, 0.37f, 32, 42, 0.67f),
                    new(TestTubes, 2, -0.1f, -0.39f, 32, 42, 0.5f), new(TestTubes, 3, 0.17f, 0.45f, 32, 85, 0.17f), new(LabEquipment, 0, 0.19f, -0.24f, 32, 213, 0.17f),
                    new(LabEquipment, 1, 0.11f, -0.28f, 32, 213, 0.17f), new(LabEquipment, 2, -0.06f, 0.04f, 32, 0, 0.17f), new(LabEquipment, 3, -0.09f, 0.19f, 32, 0, 0.33f),
                    new(LabEquipment, 4, 0.02f, -0.24f, 32, 0, 0.17f)
                ]),
                new(Table, 21,
                [
                    new(Chair, 0, -0.74f, 0.16f, 0, 0, 0.5f), new(TestTubes, 0, 0.14f, -0.54f, 32, 85, 0.88f), new(TestTubes, 1, 0.34f, -0.12f, 32, 128, 0.25f),
                    new(TestTubes, 2, 0.15f, 0.62f, 32, 128, 0.25f), new(LabEquipment, 1, 0.12f, -0.62f, 32, 213, 0.5f)
                ]),
                new(Table, 170, [new(Chair, 0, 0.98f, 0.12f, 0, 128, 0.46f), new(TestTubes, 0, 0.23f, 0.02f, 32, 170, 0.54f), new(Boxes, 0, -0.02f, -0.13f, 32, 64, 0.27f)]),
                new(Table, 213,
                [
                    new(Chair, 0, 0.17f, 0.46f, 0, 128, 1), new(TestTubes, 0, 0.43f, -0.11f, 32, 213, 0.5f), new(TestTubes, 1, 0.18f, -0.04f, 32, 85, 0.5f),
                    new(TestTubes, 2, 0.49f, 0.13f, 32, 85, 0.5f), new(TestTubes, 3, 0.15f, 0.05f, 32, 42, 0.5f)
                ]),
                new(Cabinet, 149, [new(Plant, 0, 0.16f, 0.06f, 27, 192, 0.23f), new(Cabinet, 0, 0, 0, 27, 149, 0.85f), new(Cabinet, 1, 0, 0, 54, 149, 0.77f)]),
                new(Cabinet, 85, [new(Cabinet, 0, 0, 0, 27, 85, 0.5f), new(Cabinet, 1, 0, 0, 54, 85, 0.25f)]),
                new(Shelves, 42, [new(Boxes, 0, 0.02f, 0.01f, 48, 96, 1), new(Boxes, 1, -0.01f, 0.45f, 49, 112, 1)])
            ])),
        [R.Office] = new(
            [[2.08f, 6.25f], [2.5f, 5.5f], [2.5f, 5.88f], [2.5f, 5.88f]], true, 1,
            [
                new(A.Far, F.Cabinet, 0.56f, 0.82f, [0.45f, 0.74f], 2.5f, [1, 6], new() { [F.Cabinet] = 0.65f, [F.Table] = 0.28f }),
                new(A.Far, F.Table, 0.61f, 0.76f, [0.45f, 1], 2.5f, [1, 4], new() { [F.Table] = 0.69f, [F.Cabinet] = 0.2f, [F.WaterCylinder] = 0.06f }, Signature: true),
                new(A.Near, F.Table, 0.25f, 0.35f, [0.27f, 1.11f], 2.08f, [1, 1], new() { [F.Table] = 0.95f, [F.Cabinet] = 0.05f }),
                new(A.Far, F.Shelf, 0.22f, 0.29f, [0.45f, 0.76f], 1.04f, [1, 3], new() { [F.Shelf] = 0.68f, [F.Table] = 0.16f, [F.Cabinet] = 0.11f, [F.Barrel] = 0.05f }),
                new(A.Near, F.Shelf, 0.22f, 0.29f, [0.56f, 0.83f], 1.79f, [1, 1], new() { [F.Shelf] = 1 }),
                new(A.Grid, F.Table, 0.17f, 0.29f, [0.27f, 0.47f], 0.54f, [2, 2], [], Signature: true),
                new(A.Near, F.Cabinet, 0.25f, 0.24f, [0.69f, 0.94f], 2.08f, [1, 2], new() { [F.Cabinet] = 1 }),
                new(A.Open, F.Table, 0.25f, 0.24f, [0.33f, 0.69f], 1.25f, [1, 1], [])
            ],
            GroupModules(
            [
                new(Cabinet, 128, [new(Cabinet, 0, 0, 0, 27, 128, 0.63f), new(Cabinet, 1, 0, 0, 54, 128, 0.5f)]),
                new(Cabinet, 85, [new(Plant, 0, -0.04f, -0.01f, 27, 106, 0.22f), new(Cabinet, 0, 0, 0, 27, 85, 0.33f), new(Cabinet, 1, 0.01f, 0.01f, 54, 85, 0.18f)]),
                new(Cabinet, 149, [new(Cabinet, 0, 0, 0, 27, 149, 0.75f), new(Cabinet, 1, 0, 0, 54, 149, 0.42f)]),
                new(Cabinet, 106, [new(Cabinet, 0, 0, 0, 29, 106, 0.42f)]),
                new(Cabinet, 160, [new(Cabinet, 0, 0, 0, 27, 160, 1), new(Cabinet, 1, 0, 0, 54, 160, 0.6f)]),
                new(Table, 85, [new(Chair, 0, -0.02f, 0.65f, 0, 85, 0.92f), new(Computer, 0, -0.14f, -0.07f, 32, 0, 0.27f), new(ComputerDead, 0, -0.16f, -0.06f, 32, 0, 0.38f)]),
                new(Table, 106, [new(Chair, 0, -0.74f, 0.23f, 0, 106, 0.96f), new(Computer, 0, 0.07f, 0.18f, 33, 32, 0.22f), new(ComputerDead, 0, 0.08f, -0.03f, 32, 32, 0.47f)]),
                new(Table, 149, [new(Chair, 0, 0.85f, 0.1f, 0, 170, 1), new(ComputerDead, 0, -0.05f, 0.2f, 32, 96, 0.67f)]),
                new(Table, 192,
                [
                    new(Chair, 0, -0.68f, 0.46f, 0, 85, 0.71f), new(Computer, 0, 0.12f, -0.18f, 32, 160, 0.25f), new(ComputerDead, 0, 0.07f, -0.17f, 33, 160, 0.25f),
                    new(NewChair, 0, -0.75f, -0.06f, 0, 0, 0.19f)
                ]),
                new(Table, 0,
                [
                    new(Chair, 0, -0.05f, 1.13f, 0, 0, 0.96f), new(Computer, 0, -0.22f, -0.05f, 32, 0, 0.27f), new(ComputerDead, 0, -0.2f, -0.08f, 32, 0, 0.52f),
                    new(TestTubes, 0, 0.38f, 0.06f, 32, 128, 0.17f)
                ]),
                new(Table, 21, [new(Chair, 0, -0.79f, -0.11f, 0, 0, 0.85f), new(Computer, 0, 0.13f, -0.21f, 32, 160, 0.15f), new(ComputerDead, 0, 0.08f, -0.11f, 32, 160, 0.64f)]),
                new(Table, 89, [new(Chair, 0, -0.01f, 0.71f, 0, 128, 1), new(ComputerDead, 0, 0, 0, 32, 128, 1), new(Boxes, 0, -0.43f, 0, 32, 80, 0.17f)]),
                new(Table, 213, [new(Chair, 0, -0.16f, -0.62f, 0, 213, 1), new(Computer, 0, 0.12f, 0.08f, 33, 192, 0.25f), new(ComputerDead, 0, 0.11f, 0.07f, 33, 192, 0.5f)]),
                new(Table, 128, [new(Chair, 0, -0.27f, 0.88f, 0, 213, 0.7f), new(ComputerDead, 0, 0.18f, 0.07f, 32, 192, 0.8f)]),
                new(Table, 212,
                [
                    new(Chair, 0, -0.02f, 1.05f, 0, 226, 0.83f), new(Chair, 1, 0.14f, -0.75f, 0, 226, 0.17f), new(Computer, 0, 0.23f, 0.05f, 33, 198, 0.33f),
                    new(ComputerDead, 0, 0.3f, 0.05f, 32, 192, 0.67f), new(TestTubes, 0, -0.24f, -0.21f, 32, 170, 0.17f)
                ]),
                new(Table, 18, [new(Chair, 0, -0.56f, 0.14f, 0, 85, 1), new(ComputerDead, 0, 0.1f, -0.23f, 31, 32, 1)]),
                new(Table, 234, [new(Chair, 0, 0.71f, -0.01f, 0, 170, 0.88f), new(Computer, 0, -0.07f, -0.01f, 33, 224, 0.47f), new(ComputerDead, 0, -0.05f, 0.2f, 32, 96, 0.53f)]),
                new(Table, 42, [new(Chair, 0, -0.16f, -1.07f, 0, 213, 0.89f), new(Computer, 0, 0.12f, 0.16f, 32, 192, 0.21f), new(ComputerDead, 0, 0.16f, 0.16f, 32, 192, 0.63f)]),
                new(Table, 170, [new(Chair, 0, 0.05f, -0.88f, 0, 213, 0.67f), new(Computer, 0, -0.2f, -0.08f, 32, 0, 0.17f), new(ComputerDead, 0, 0.09f, 0.02f, 32, 128, 0.83f)]),
                new(Table, 24, [new(Chair, 0, -0.75f, 0.29f, 0, 24, 1), new(Computer, 0, 0.16f, -0.11f, 31, 21, 0.67f), new(ComputerDead, 0, 0.12f, 0, 31, 21, 0.33f)]),
                new(Table, 87, [new(Chair, 0, -0.02f, 0.52f, 0, 128, 0.67f)]),
                new(Table, 88, [new(Chair, 0, 0.06f, 0.34f, 0, 128, 1), new(Computer, 0, -0.16f, -0.02f, 32, 128, 0.4f), new(ComputerDead, 0, -0.16f, 0.01f, 33, 128, 0.6f)]),
                new(Table, 180, [new(Chair, 0, 0, 0.42f, 0, 64, 1), new(Computer, 0, 0.12f, 0.01f, 32, 0, 0.33f), new(ComputerDead, 0, -0.12f, -0.01f, 32, 0, 0.67f)]),
                new(Table, 210, [new(Chair, 0, -0.18f, 0.53f, 0, 170, 1)]),
                new(Table, 32,
                [
                    new(Chair, 0, -0.54f, 0.17f, 0, 0, 1), new(ComputerDead, 0, 0.12f, -0.3f, 31, 160, 1), new(TestTubes, 0, 0.26f, 0.22f, 31, 85, 0.67f),
                    new(TestTubes, 1, 0.26f, 0.44f, 31, 42, 0.67f), new(TestTubes, 2, 0.04f, 0.61f, 32, 85, 0.67f), new(TestTubes, 3, -0.13f, 0.41f, 32, 0, 0.67f),
                    new(TestTubes, 4, 0.13f, 0.52f, 32, 0, 0.33f), new(Boxes, 0, -0.22f, 0.42f, 36, 85, 0.33f)
                ]),
                new(Table, 64, [new(Chair, 0, 0.95f, -0.05f, 0, 170, 1), new(ComputerDead, 0, -0.08f, 0.28f, 32, 96, 0.9f)]),
                new(BigComputer, 109, [new(Chair, 0, -1.19f, -0.08f, 1, 0, 0.17f)]),
                new(WaterCylinder, 106, [new(Chair, 0, -0.3f, 0.84f, 0, 213, 0.25f)]),
                new(TrashCan, 0, [new(NewChair, 0, -0.67f, -0.33f, 0, 64, 0.6f)]),
                new(Shelves, 51, [new(Boxes, 0, -0.03f, -0.14f, 48, 112, 0.17f), new(Boxes, 1, 0.05f, 0.18f, 48, 128, 0.17f)])
            ])),
        [R.Lab] = new(
            [[3.47f, 4.42f], [3.47f, 4.42f], [3.47f, 4.42f], [3.47f, 4.42f]], true, 0.89f,
            [
                new(A.Far, F.Table, 0.78f, 0.67f, [0.42f, 1.19f], 1.56f, [1, 3], new() { [F.Table] = 0.81f, [F.Shelf] = 0.07f }, Signature: true),
                new(A.Grid, F.Table, 0.44f, 0.67f, [0.19f, 0.25f], 0.25f, [2, 10], [], Signature: true),
                new(A.Heap, null, 0.33f, 0.5f, [0.08f, 0.2f], 0.2f, [5, 7], [], OpenShare: 0.33f, NearShare: 0.5f),
                new(A.Grid, F.Crate, 0.22f, 0.33f, [0.04f, 0.2f], 0.2f, [2, 9], []),
                new(A.Far, F.Crate, 0.22f, 0.33f, [0.08f, 0.2f], 0.2f, [1, 2], new() { [F.Crate] = 0.67f, [F.Console] = 0.33f }),
                new(A.Far, F.Barrel, 0.22f, 0.33f, [0.08f, 0.2f], 0.2f, [1, 3], new() { [F.Barrel] = 0.75f, [F.WaterCylinder] = 0.25f }),
                new(A.Far, F.Shelf, 0.22f, 0.17f, [0.25f, 0.61f], 0.61f, [1, 1], new() { [F.Shelf] = 1 }),
                new(A.Near, F.Shelf, 0.22f, 0, [0.52f, 0.61f], 0.61f, [1, 1], new() { [F.Shelf] = 1 }),
                new(A.Open, F.Crate, 0.22f, 0.33f, [0.13f, 0.41f], 0.41f, [1, 1], []),
                new(A.Open, F.Table, 0.22f, 0.33f, [0.17f, 0.3f], 0.3f, [1, 1], [])
            ],
            GroupModules(
            [
                new(Container2Alt, 0, [new(Container2Alt, 0, -0.06f, -0.24f, 57, 0, 0.33f)]),
                new(RadioactiveBarrel, 247, [new(RadioactiveFlask, 0, 0.3f, 0.55f, 0, 85, 0.33f)]),
                new(RadioactiveBarrel, 0, [new(ExperimentFlasks, 0, -0.48f, -0.72f, 0, 18, 0.5f), new(ExperimentFlasks, 1, 0.99f, -0.61f, 0, 18, 0.33f)]),
                new(Cabinet, 0,
                [
                    new(Boxes, 0, -0.06f, -0.31f, 25, 213, 0.33f), new(Boxes, 1, -0.04f, 0.14f, 25, 224, 0.33f), new(Boxes, 2, -0.07f, -0.18f, 42, 32, 0.33f),
                    new(Boxes, 3, -0.15f, 0.22f, 42, 32, 0.33f)
                ]),
                new(Table, 0,
                [
                    new(Chair, 0, 0.09f, 0.62f, 0, 42, 0.3f), new(TestTubes, 0, 0.16f, -0.16f, 32, 42, 0.45f), new(TestTubes, 1, 0.39f, 0.29f, 32, 170, 0.4f),
                    new(TestTubes, 2, 0.04f, -0.21f, 31, 85, 0.35f), new(TestTubes, 3, 0.14f, 0.04f, 32, 85, 0.35f), new(TestTubes, 4, 0.15f, 0.05f, 31, 85, 0.3f),
                    new(TestTubes, 5, 0.02f, -0.23f, 32, 213, 0.25f), new(TestTubes, 6, -0.06f, 0.12f, 32, 213, 0.2f), new(TestTubes, 7, 0.12f, 0.24f, 32, 170, 0.2f),
                    new(TestTubes, 8, -0.39f, 0.14f, 32, 42, 0.15f), new(LabEquipment, 0, -0.28f, -0.09f, 32, 170, 0.25f)
                ]),
                new(Table, 42,
                [
                    new(Chair, 0, 0.02f, 0.8f, 0, 42, 0.38f), new(TestTubes, 0, -0.03f, 0.16f, 31, 213, 0.31f), new(TestTubes, 1, 0.47f, 0.05f, 31, 85, 0.38f),
                    new(TestTubes, 2, 0.52f, 0.01f, 31, 42, 0.25f), new(TestTubes, 4, 0.24f, 0.23f, 32, 85, 0.19f), new(LabEquipment, 0, -0.26f, -0.12f, 31, 170, 0.38f),
                    new(Boxes, 0, 0.44f, 0.06f, 32, 32, 0.19f)
                ]),
                new(Table, 85,
                [
                    new(Chair, 0, 0.14f, 0.46f, 0, 128, 0.33f), new(TestTubes, 0, 0.38f, -0.06f, 32, 0, 0.33f), new(TestTubes, 1, 0.31f, 0.09f, 32, 213, 0.33f),
                    new(LabEquipment, 0, -0.37f, 0.09f, 32, 0, 0.56f), new(LabEquipment, 2, -0.01f, 0.09f, 32, 42, 0.33f), new(Boxes, 0, 0.04f, 0.01f, 32, 16, 0.78f)
                ]),
                new(Table, 18,
                [
                    new(Chair, 0, -0.97f, -0.18f, 0, 0, 0.33f), new(TestTubes, 0, 0.06f, -0.41f, 31, 0, 0.33f), new(LabEquipment, 0, 0.26f, -0.1f, 31, 213, 0.67f),
                    new(LabEquipment, 1, -0.05f, 0.2f, 31, 0, 0.33f)
                ]),
                new(Table, 64, [new(TestTubes, 0, -0.07f, 0.1f, 31, 128, 0.17f)]),
                new(Table, 21,
                [
                    new(Chair, 0, -0.81f, 0.29f, 0, 0, 0.9f), new(ExperimentFlasks, 0, 0.19f, 0.97f, 0, 54, 0.2f), new(TestTubes, 2, 0.05f, 0.52f, 32, 85, 0.2f),
                    new(LabEquipment, 0, 0.13f, -0.3f, 31, 213, 0.6f), new(LabEquipment, 1, 0.09f, -0.52f, 32, 128, 0.3f), new(LabEquipment, 2, 0.18f, -0.01f, 32, 213, 0.2f)
                ]),
                new(Shelves, 51, [new(Boxes, 0, -0.01f, 0.14f, 48, 16, 0.33f), new(Boxes, 1, -0.13f, -0.09f, 29, 32, 0.17f), new(Boxes, 2, 0.08f, 0.08f, 48, 160, 0.17f)])
            ])),
        [R.Depot] = new(
            [[3.62f, 6.91f], [3.62f, 6.91f], [3.62f, 6.91f], [2.05f, 5.49f]], true, 1,
            [
                new(A.Heap, null, 0.92f, 0.96f, [0.26f, 0.57f], 0.94f, [3, 20], [], OpenShare: 0.39f, NearShare: 0.05f, Signature: true),
                new(A.Far, F.Shelf, 0.4f, 0.42f, [0.13f, 0.38f], 0.57f, [1, 5], new() { [F.Shelf] = 0.69f, [F.Cabinet] = 0.29f }),
                new(A.Near, F.Container, 0.4f, 0.42f, [0.2f, 0.35f], 0.64f, [1, 2], new() { [F.Container] = 0.94f, [F.Shelf] = 0.06f }),
                new(A.Far, F.Cabinet, 0.32f, 0.33f, [0.09f, 0.2f], 0.93f, [2, 10], new() { [F.Cabinet] = 0.65f, [F.Shelf] = 0.3f }),
                new(A.Grid, F.Container, 0.28f, 0.29f, [0.09f, 0.16f], 0.6f, [2, 2], []),
                new(A.Near, F.Shelf, 0.28f, 0.29f, [0.32f, 0.36f], 0.46f, [1, 2], new() { [F.Shelf] = 0.89f, [F.Container] = 0.05f, [F.Barrel] = 0.05f }),
                new(A.Far, F.Crate, 0.24f, 0.25f, [0.09f, 0.23f], 0.27f, [1, 2], new() { [F.Crate] = 0.86f, [F.Shelf] = 0.14f }),
                new(A.Far, F.Container, 0.2f, 0.21f, [0.04f, 0.14f], 0.16f, [1, 2], new() { [F.Container] = 0.88f, [F.Crate] = 0.12f }),
                new(A.Open, F.Container, 0.56f, 0.54f, [0.08f, 0.19f], 1.56f, [1, 1], []),
                new(A.Open, F.Truck, 0.4f, 0.42f, [0.09f, 0.31f], 0.38f, [1, 1], []),
                new(A.Open, F.Crate, 0.16f, 0.17f, [0.14f, 0.16f], 0.46f, [1, 1], [])
            ],
            GroupModules(
            [
                new(Container, 170, [new(Barrel, 0, -0.16f, -0.19f, 6, 204, 0.15f), new(Barrel, 1, -0.29f, 0.21f, 6, 0, 0.15f)]),
                new(Barrel, 59, [new(Barrel, 0, -0.02f, -0.27f, 30, 102, 0.25f)]),
                new(Barrel, 156, [new(RadioactiveFlask, 0, 0.14f, -0.72f, 0, 67, 0.33f)]),
                new(Barrel, 11, [new(RadioactiveFlask, 0, 0.33f, -0.85f, 0, 167, 0.33f)]),
                new(Barrel, 35, [new(ExperimentFlasks, 0, 1.08f, 0.54f, 0, 35, 0.29f), new(RadioactiveFlask, 0, 0.97f, 0.51f, 0, 35, 0.29f), new(RadioactiveFlask, 1, 0.46f, -0.81f, 0, 35, 0.29f)]),
                new(Barrel, 166, [new(ExperimentFlasks, 0, 0.27f, 0.98f, 0, 35, 0.25f)]),
                new(Cabinet, 85, [new(Cabinet, 0, 0, 0, 27, 85, 1), new(Cabinet, 1, 0, 0, 54, 85, 0.25f)]),
                new(Cabinet, 128, [new(Cabinet, 0, -0.01f, 0.06f, 27, 85, 0.67f), new(Cabinet, 1, -0.11f, -0.07f, 54, 128, 0.33f)]),
                new(Cabinet, 106, [new(Cabinet, 0, 0, 0, 27, 106, 0.38f)]),
                new(RadioactiveBarrel, 39, [new(RadioactiveFlask, 0, 1.08f, 0.62f, 0, 191, 0.4f)]),
                new(RadioactiveBarrel, 170, [new(Crate, 0, -0.03f, 0.76f, 5, 42, 0.33f)]),
                new(RadioactiveBarrel, 140, [new(RadioactiveFlask, 0, 0.34f, 0.4f, 0, 2, 0.33f)]),
                new(RadioactiveBarrel, 101, [new(RadioactiveFlask, 0, 0.57f, 0.43f, 0, 108, 0.67f)]),
                new(Crate, 244, [new(RadioactiveFlask, 0, 1.09f, 0.09f, 0, 63, 0.33f)]),
                new(Container2Alt, 106, [new(Container2Alt, 0, -0.05f, -0.2f, 57, 147, 0.33f)]),
                new(Container2Alt, 1, [new(RadioactiveFlask, 0, 0.44f, 0.76f, 0, 60, 0.33f)]),
                new(Table, 0, [new(Chair, 0, -0.14f, 0.87f, 0, 85, 1), new(ComputerDead, 0, -0.01f, -0.19f, 31, 0, 1)]),
                new(StreetLamp, 192, [new(RadioactiveFlask, 0, -0.88f, 0.68f, 0, 81, 0.33f)]),
                new(Container2, 42, [new(Container2, 0, 0.17f, 0.2f, 58, 116, 0.2f)])
            ])),
        [R.Storage] = new(
            [[6.25f, 10], [6.25f, 8.75f], [6.25f, 8.75f], [6.25f, 8.75f]], true, 0.89f,
            [
                new(A.Near, F.Shelf, 0.75f, 0.83f, [0.78f, 1.1f], 1.67f, [1, 2], new() { [F.Shelf] = 0.96f }),
                new(A.Far, F.Shelf, 0.6f, 0.67f, [0.6f, 1.56f], 3.33f, [1, 2], new() { [F.Shelf] = 0.76f, [F.Cabinet] = 0.14f }, Signature: true),
                new(A.Far, F.Cabinet, 0.55f, 0.67f, [0.45f, 0.78f], 2.34f, [2, 6], new() { [F.Cabinet] = 0.65f, [F.Shelf] = 0.31f }),
                new(A.Heap, null, 0.4f, 0.5f, [0.5f, 0.96f], 1.67f, [4, 7], []),
                new(A.Far, F.Crate, 0.3f, 0.5f, [0.37f, 0.78f], 1.67f, [1, 3], new() { [F.Crate] = 0.79f, [F.Shelf] = 0.14f, [F.Cylinder] = 0.07f }),
                new(A.Grid, F.Crate, 0.25f, 0.5f, [0.61f, 1.04f], 1.56f, [2, 2], []),
                new(A.Near, F.Cabinet, 0.15f, 0.33f, [0.3f, 0.78f], 0.78f, [1, 2], new() { [F.Cabinet] = 1 }),
                new(A.Grid, F.Shelf, 0.15f, 0.33f, [0.3f, 0.52f], 0.52f, [2, 4], [], Signature: true),
                new(A.Open, F.Shelf, 0.1f, 0.33f, [0.45f, 0.5f], 0.5f, [1, 1], []),
                new(A.Open, F.Crate, 0.2f, 0.17f, [0.52f, 0.61f], 1.67f, [1, 1], [])
            ],
            GroupModules(
            [
                new(Shelves, 0, [new(Boxes, 0, 0.04f, 0, 48, 176, 0.41f), new(Boxes, 1, -0.28f, -0.03f, 48, 240, 0.24f), new(Boxes, 2, 0.02f, 0.05f, 48, 80, 0.15f)]),
                new(Shelves, 51, [new(Boxes, 0, 0.01f, -0.12f, 49, 160, 0.25f), new(Boxes, 1, 0.01f, 0.17f, 49, 240, 0.19f)]),
                new(Shelves, 102, [new(Boxes, 0, -0.07f, -0.11f, 48, 80, 0.33f)]),
                new(Shelves, 36,
                [
                    new(Boxes, 0, -0.08f, -0.07f, 11, 112, 1), new(Boxes, 1, 0.01f, 0.26f, 29, 32, 0.67f), new(Boxes, 2, -0.08f, -0.04f, 29, 32, 0.67f),
                    new(Boxes, 3, -0.12f, -0.4f, 29, 48, 0.67f), new(Boxes, 4, -0.06f, 0.54f, 49, 16, 0.67f), new(Boxes, 5, 0.11f, 0.39f, 48, 160, 0.33f)
                ]),
                new(Shelves, 21,
                [
                    new(Boxes, 0, 0.23f, -0.03f, 48, 160, 0.6f), new(Boxes, 1, -0.05f, -0.05f, 48, 112, 0.6f), new(Boxes, 2, -0.43f, -0.05f, 50, 32, 0.6f),
                    new(Boxes, 3, -0.06f, -0.06f, 55, 96, 0.2f)
                ]),
                new(Cabinet, 0, [new(Boxes, 0, -0.08f, -0.14f, 25, 0, 0.25f), new(Boxes, 1, -0.09f, -0.23f, 42, 224, 0.19f)]),
                new(Cabinet, 106, [new(Cabinet, 0, 0, 0, 27, 106, 0.4f)]),
                new(Cabinet, 21,
                [
                    new(Boxes, 0, 0.12f, 0.05f, 25, 32, 0.75f), new(Boxes, 1, -0.14f, 0.04f, 25, 48, 0.75f), new(Boxes, 2, -0.17f, 0.08f, 41, 240, 0.75f),
                    new(Boxes, 3, 0.13f, 0.07f, 41, 16, 0.75f), new(Boxes, 4, 0.2f, 0.09f, 42, 160, 0.25f)
                ]),
                new(Table, 106, [new(Chair, 0, -0.43f, 0.24f, 0, 0, 1), new(ComputerDead, 0, 0.01f, 0.04f, 32, 170, 0.5f), new(Boxes, 0, -0.02f, -0.21f, 32, 224, 0.25f)]),
                new(ElectricPanel, 128, [new(ExperimentFlasks, 0, -0.66f, -0.34f, 0, 18, 0.75f)]),
                new(Cylinder, 0, [new(Boxes, 0, 0.41f, 0.06f, 47, 0, 0.33f)])
            ])),
        [R.ComputerRoom] = new(
            [[1.41f, 2.21f], [1.41f, 2.21f], [1.41f, 2.21f], [1.41f, 2.21f]], false, 0.88f,
            [
                new(A.Grid, F.Bank, 0.88f, 0.88f, [0.11f, 0.21f], 0.3f, [2, 5], [], Signature: true),
                new(A.Far, F.Console, 0.75f, 0.75f, [0.2f, 0.33f], 1.25f, [1, 3], new() { [F.Console] = 0.97f }),
                new(A.Far, F.Bank, 0.25f, 0.25f, [0.1f, 0.23f], 0.23f, [1, 4], new() { [F.Bank] = 0.6f, [F.Console] = 0.4f }, Signature: true),
                new(A.Far, F.Barrel, 0.25f, 0.25f, [0.09f, 0.11f], 0.11f, [1, 2], new() { [F.Barrel] = 1 }),
                new(A.Near, F.Console, 0.25f, 0.25f, [0.1f, 0.42f], 0.42f, [1, 2], new() { [F.Console] = 1 }),
                new(A.Heap, null, 0.25f, 0.25f, [0.04f, 0.1f], 0.1f, [4, 4], [])
            ],
            GroupModules(
            [
                new(Crate, 0, [new(Crate, 0, 1.23f, -0.05f, 2, 0, 0.33f)]),
                new(RadioactiveBarrel, 0, [new(RadioactiveFlask, 0, 0.65f, 0.09f, 0, 0, 0.67f)]),
                new(BigComputer, 109, [new(Chair, 0, -1.34f, 0.19f, 0, 0, 0.52f)]),
                new(BigComputer, 128, [new(Chair, 0, -0.02f, 1.27f, 0, 128, 0.75f)])
            ])),
        [R.MachineRoom] = new(
            [[1.39f, 2.5f], [1.39f, 2.5f], [1.39f, 2.5f], [1.39f, 2.5f]], false, 1,
            [
                new(A.Far, F.Shelf, 0.8f, 0.8f, [0.61f, 0.69f], 1.56f, [1, 2], new() { [F.Shelf] = 1 }),
                new(A.Near, F.Shelf, 0.6f, 0.6f, [0.61f, 1.67f], 1.67f, [1, 2], new() { [F.Shelf] = 1 })
            ],
            [])
    };

    private static readonly Module[] SharedModuleRows =
    [
        new(Table, 0,
        [
            new(Chair, 0, -0.07f, 0.83f, 0, 128, 0.8f), new(Computer, 0, -0.22f, 0, 32, 128, 0.17f), new(ComputerDead, 0, -0.16f, -0.02f, 32, 0, 0.44f),
            new(TestTubes, 0, 0.21f, 0.17f, 31, 0, 0.23f), new(TestTubes, 1, 0.09f, -0.17f, 31, 0, 0.16f)
        ]),
        new(Table, 192,
        [
            new(Chair, 0, -0.7f, 0.27f, 0, 192, 0.71f), new(Computer, 0, 0.12f, -0.1f, 32, 160, 0.25f), new(ComputerDead, 0, 0.07f, -0.17f, 33, 160, 0.23f),
            new(NewChair, 0, -0.7f, 0.3f, 0, 96, 0.2f)
        ]),
        new(Table, 85, [new(Chair, 0, -0.05f, 0.73f, 0, 42, 0.86f), new(Computer, 0, -0.14f, -0.07f, 32, 0, 0.22f), new(ComputerDead, 0, -0.13f, -0.1f, 32, 0, 0.31f)]),
        new(Table, 106, [new(Chair, 0, -0.71f, 0.43f, 0, 106, 0.97f), new(Computer, 0, 0.07f, 0.18f, 33, 32, 0.18f), new(ComputerDead, 0, 0.07f, -0.17f, 32, 32, 0.44f)]),
        new(Table, 149, [new(Chair, 0, 0.85f, 0.1f, 0, 170, 1), new(ComputerDead, 0, -0.05f, 0.2f, 32, 96, 0.6f)]),
        new(Table, 42,
        [
            new(Chair, 0, -0.11f, 0.93f, 0, 0, 0.66f), new(ComputerDead, 0, 0.16f, 0.09f, 32, 64, 0.4f), new(TestTubes, 1, 0.47f, 0.05f, 31, 85, 0.17f),
            new(LabEquipment, 0, -0.26f, -0.12f, 31, 170, 0.17f)
        ]),
        new(Table, 21,
        [
            new(Chair, 0, -0.77f, -0.02f, 0, 213, 0.81f), new(ComputerDead, 0, 0.08f, -0.11f, 32, 160, 0.42f), new(TestTubes, 0, 0.14f, -0.54f, 32, 85, 0.17f),
            new(LabEquipment, 1, 0.12f, -0.24f, 36, 213, 0.15f)
        ]),
        new(Table, 18, [new(Chair, 0, -0.76f, 0.09f, 0, 85, 0.71f), new(ComputerDead, 0, 0.1f, -0.23f, 31, 32, 0.57f), new(LabEquipment, 0, 0.26f, -0.1f, 31, 213, 0.29f)]),
        new(Table, 64, [new(Chair, 0, 0.95f, -0.05f, 0, 170, 0.49f), new(Computer, 0, 0.01f, -0.21f, 31, 235, 0.26f), new(ComputerDead, 0, -0.05f, 0.09f, 33, 224, 0.46f)]),
        new(Table, 89, [new(Chair, 0, -0.01f, 0.71f, 0, 128, 1), new(ComputerDead, 0, 0, 0, 32, 128, 1), new(Boxes, 0, -0.43f, 0, 32, 80, 0.17f)]),
        new(Table, 213,
        [
            new(Chair, 0, -0.1f, 0.78f, 0, 192, 1), new(Computer, 0, 0.12f, 0.08f, 33, 192, 0.17f), new(ComputerDead, 0, 0.11f, 0.07f, 33, 192, 0.33f),
            new(TestTubes, 0, 0.43f, -0.11f, 32, 213, 0.17f), new(TestTubes, 1, 0.18f, -0.04f, 32, 85, 0.17f), new(TestTubes, 2, 0.49f, 0.13f, 32, 85, 0.17f),
            new(TestTubes, 3, 0.15f, 0.05f, 32, 42, 0.17f)
        ]),
        new(Table, 128, [new(Chair, 0, -0.2f, -0.5f, 0, 21, 0.8f), new(ComputerDead, 0, 0.16f, 0.13f, 32, 64, 0.67f)]),
        new(Table, 212,
        [
            new(Chair, 0, -0.02f, 1.05f, 0, 226, 0.83f), new(Chair, 1, 0.14f, -0.75f, 0, 226, 0.17f), new(Computer, 0, 0.23f, 0.05f, 33, 198, 0.33f),
            new(ComputerDead, 0, 0.3f, 0.05f, 32, 192, 0.67f), new(TestTubes, 0, -0.24f, -0.21f, 32, 170, 0.17f)
        ]),
        new(Table, 170,
        [
            new(Chair, 0, 0.93f, 0.17f, 0, 170, 0.53f), new(ComputerDead, 0, 0.08f, -0.06f, 32, 160, 0.29f), new(TestTubes, 0, 0.23f, 0.02f, 32, 170, 0.37f),
            new(Boxes, 0, -0.02f, -0.13f, 32, 64, 0.18f)
        ]),
        new(Table, 234, [new(Chair, 0, 0.71f, -0.01f, 0, 170, 0.88f), new(Computer, 0, -0.07f, -0.01f, 33, 224, 0.47f), new(ComputerDead, 0, -0.05f, 0.2f, 32, 96, 0.53f)]),
        new(Table, 24, [new(Chair, 0, -0.75f, 0.29f, 0, 24, 1), new(Computer, 0, 0.16f, -0.11f, 31, 21, 0.67f), new(ComputerDead, 0, 0.12f, 0, 31, 21, 0.33f)]),
        new(Table, 87, [new(Chair, 0, -0.02f, 0.52f, 0, 128, 0.67f)]),
        new(Table, 88, [new(Chair, 0, 0.06f, 0.34f, 0, 128, 1), new(Computer, 0, -0.16f, -0.02f, 32, 128, 0.4f), new(ComputerDead, 0, -0.16f, 0.01f, 33, 128, 0.6f)]),
        new(Table, 180, [new(Chair, 0, 0, 0.42f, 0, 64, 1), new(Computer, 0, 0.12f, 0.01f, 32, 0, 0.33f), new(ComputerDead, 0, -0.12f, -0.01f, 32, 0, 0.67f)]),
        new(Table, 210, [new(Chair, 0, -0.18f, 0.53f, 0, 170, 1)]),
        new(Table, 32,
        [
            new(Chair, 0, -0.54f, 0.17f, 0, 0, 1), new(ComputerDead, 0, 0.12f, -0.3f, 31, 160, 1), new(TestTubes, 0, 0.26f, 0.22f, 31, 85, 0.67f),
            new(TestTubes, 1, 0.26f, 0.44f, 31, 42, 0.67f), new(TestTubes, 2, 0.04f, 0.61f, 32, 85, 0.67f), new(TestTubes, 3, -0.13f, 0.41f, 32, 0, 0.67f),
            new(TestTubes, 4, 0.13f, 0.52f, 32, 0, 0.33f), new(Boxes, 0, -0.22f, 0.42f, 36, 85, 0.33f)
        ]),
        new(Cabinet, 149, [new(Cabinet, 0, 0, 0, 27, 149, 0.79f), new(Cabinet, 1, 0, 0, 54, 149, 0.53f)]),
        new(Cabinet, 128, [new(Cabinet, 0, 0, 0, 27, 128, 0.61f), new(Cabinet, 1, 0, 0, 54, 128, 0.41f)]),
        new(Cabinet, 85, [new(Plant, 0, -0.04f, -0.01f, 27, 106, 0.15f), new(Cabinet, 0, 0, 0, 27, 85, 0.38f), new(Cabinet, 1, 0, 0, 54, 85, 0.18f)]),
        new(Cabinet, 106, [new(Cabinet, 0, 0, 0, 27, 106, 0.28f)]),
        new(Cabinet, 160, [new(Cabinet, 0, 0, 0, 27, 160, 1), new(Cabinet, 1, 0, 0, 54, 160, 0.6f)]),
        new(RadioactiveBarrel, 247, [new(RadioactiveFlask, 0, 0.3f, 0.55f, 0, 85, 0.33f)]),
        new(RadioactiveBarrel, 0, [new(ExperimentFlasks, 0, -0.48f, -0.72f, 0, 18, 0.17f)]),
        new(RadioactiveBarrel, 39, [new(RadioactiveFlask, 0, 1.08f, 0.62f, 0, 191, 0.4f)]),
        new(RadioactiveBarrel, 170, [new(Crate, 0, -0.03f, 0.76f, 5, 42, 0.33f)]),
        new(RadioactiveBarrel, 140, [new(RadioactiveFlask, 0, 0.34f, 0.4f, 0, 2, 0.33f)]),
        new(RadioactiveBarrel, 101, [new(RadioactiveFlask, 0, 0.57f, 0.43f, 0, 108, 0.67f)]),
        new(Shelves, 42, [new(Boxes, 0, 0.02f, 0.01f, 48, 96, 0.21f), new(Boxes, 1, -0.01f, 0.45f, 49, 112, 0.21f)]),
        new(Shelves, 85, [new(Boxes, 0, -0.18f, -0.25f, 48, 96, 0.5f), new(Boxes, 1, -0.05f, 0.12f, 48, 192, 0.25f)]),
        new(Shelves, 36,
        [
            new(Boxes, 0, -0.08f, -0.07f, 11, 112, 1), new(Boxes, 1, 0.01f, 0.26f, 29, 32, 0.67f), new(Boxes, 2, -0.08f, -0.04f, 29, 32, 0.67f),
            new(Boxes, 3, -0.12f, -0.4f, 29, 48, 0.67f), new(Boxes, 4, -0.06f, 0.54f, 49, 16, 0.67f), new(Boxes, 5, 0.11f, 0.39f, 48, 160, 0.33f)
        ]),
        new(Shelves, 21, [new(Boxes, 0, 0.23f, -0.03f, 48, 160, 0.43f), new(Boxes, 1, -0.05f, -0.05f, 48, 112, 0.43f), new(Boxes, 2, -0.43f, -0.05f, 50, 32, 0.43f)]),
        new(WaterCylinder, 106, [new(Chair, 0, -0.3f, 0.84f, 0, 213, 0.25f)]),
        new(Barrel, 59, [new(Barrel, 0, -0.02f, -0.27f, 30, 102, 0.25f)]),
        new(Barrel, 156, [new(RadioactiveFlask, 0, 0.14f, -0.72f, 0, 67, 0.33f)]),
        new(Barrel, 11, [new(RadioactiveFlask, 0, 0.33f, -0.85f, 0, 167, 0.33f)]),
        new(Barrel, 21, [new(Barrel, 0, -0.03f, 0.08f, 30, 0, 0.2f)]),
        new(Barrel, 35, [new(ExperimentFlasks, 0, 1.08f, 0.54f, 0, 35, 0.29f), new(RadioactiveFlask, 0, 0.97f, 0.51f, 0, 35, 0.29f), new(RadioactiveFlask, 1, 0.46f, -0.81f, 0, 35, 0.29f)]),
        new(Barrel, 166, [new(ExperimentFlasks, 0, 0.27f, 0.98f, 0, 35, 0.2f)]),
        new(Crate, 244, [new(RadioactiveFlask, 0, 1.09f, 0.09f, 0, 63, 0.33f)]),
        new(TrashCan, 0, [new(NewChair, 0, -0.67f, -0.33f, 0, 64, 0.6f)]),
        new(Container2Alt, 106, [new(Container2Alt, 0, -0.05f, -0.2f, 57, 147, 0.33f)]),
        new(Container2Alt, 1, [new(RadioactiveFlask, 0, 0.44f, 0.76f, 0, 60, 0.33f)]),
        new(StreetLamp, 192, [new(RadioactiveFlask, 0, -0.88f, 0.68f, 0, 81, 0.33f)]),
        new(ElectricPanel, 128, [new(ExperimentFlasks, 0, -0.66f, -0.34f, 0, 18, 0.31f)]),
        new(Container2, 42, [new(Container2, 0, 0.17f, 0.2f, 58, 116, 0.2f)])
    ];

    private static readonly Dictionary<F, FurnitureFamily> FamilyTable = new()
    {
        [F.Plant] = new(
            [Plant],
            new() { [Plant] = 30 },
            0, 0, 0.69f, 1.5f, 3.95f, 2, 1.4f, [0.91f, 1, 0.96f, 1, 0.82f], 0.56f, 0.92f, 80),
        [F.Cabinet] = new(
            [Cabinet],
            new() { [Cabinet] = 57 },
            0, 0, 0.64f, 0.89f, 1.53f, 0.5f, 0.35f, [1, 1, 0.95f, 0.99f, 0.78f], 0.5f, 0.27f, 48),
        [F.Table] = new(
            [Table],
            new() { [Table] = 48 },
            0, 0, 0.77f, 1.66f, 2.11f, 0.5f, 0.67f, [0.86f, 0.72f, 0.28f, 0.37f, 0.17f], 0.62f, 0.77f, 48),
        [F.Container] = new(
            [Container2Alt, Container, Container2],
            new() { [Container2Alt] = 19, [Container] = 11, [Container2] = 2 },
            0.45f, 0.33f, 0.82f, 1.72f, 1.8f, 0.5f, 1.23f, [0.91f, 0.9f, 0.72f, 0.75f, 0.52f], 0.83f, 0.59f, 64),
        [F.Crate] = new(
            [Crate],
            new() { [Crate] = 37 },
            0, 0, 0.73f, 1.16f, 1.31f, 0.5f, 0.49f, [0.81f, 0.61f, 0.37f, 0.49f, 0.36f], 0.56f, 1.04f, 60),
        [F.Barrel] = new(
            [Barrel, RadioactiveBarrel],
            new() { [Barrel] = 26, [RadioactiveBarrel] = 7 },
            0.09f, 0.45f, 0.72f, 0.77f, 1.26f, 0.5f, 0.53f, [0.9f, 0.67f, 0.46f, 0.42f, 0.48f], 0.62f, 0.68f, 96),
        [F.Cylinder] = new(
            [Cylinder],
            new() { [Cylinder] = 25 },
            0, 0, 0.79f, 0.98f, 1.5f, 1, 0.27f, [0.86f, 0.73f, 0.68f, 0.67f, 0.59f], 0.43f, 0.57f, 80),
        [F.WaterCylinder] = new(
            [WaterCylinder],
            new() { [WaterCylinder] = 8 },
            0, 0, 0.62f, 1.5f, 1.5f, 1, 0.95f, [1, 1, 1, 1, 1], 0.52f, 0.7f, 64),
        [F.Console] = new(
            [BigComputer],
            new() { [BigComputer] = 8 },
            0, 0, 0.24f, 1.2f, 3.84f, 0.5f, 0.88f, [0.6f, 0.77f, 0.9f, 0.68f, 0.78f], 0.13f, 0.67f, 240)
        {
            Sequences = new()
            {
                [WallSides.UpperBack] =
                [
                    new([0, 36, 0], 1, 3), new([36, 0, 36], 1, 1), new([36, 36, 0], 1, 1), new([109, 0, 36, 0], 1.07f, 1), new([0, 109, 109], 1.15f, 1),
                    new([109, 109], 1.1f, 6), new([109, 109, 109], 1.2f, 1), new([73, 73], 1.1f, 1), new([73], 1, 7), new([109], 1, 5)
                ],
                [WallSides.UpperSlash] = [new([128, 128], 1.1f, 2), new([128, 18], 1, 1), new([18, 128], 1, 1), new([91], 1, 2), new([128], 1, 2)]
            }
        },
        [F.Bank] = new(
            [BioContainer],
            new() { [BioContainer] = 24 },
            0, 0, 0.92f, 1.5f, 4, 5.5f, 2.2f, [0.26f, 0.67f, 0, 0.55f, 0.15f], 0.93f, 0.48f, 904, IsSymmetricGroup: true),
        [F.Shelf] = new(
            [Shelves],
            new() { [Shelves] = 58 },
            0, 0, 0.65f, 1.6f, 2.2f, 0.5f, 1.52f, [0.98f, 0.84f, 0.84f, 0.98f, 0.87f], 0.44f, 0.53f, 60),
        [F.Missile] = new(
            [Missile],
            new() { [Missile] = 16 },
            0, 0, 0.75f, 0.46f, 2.47f, 1, 0.39f, [1, 1, 1, 1, 1], 0.47f, 0.59f, 320),
        [F.Generator] = new([Generator], new() { [Generator] = 1 }, 0, 0, 0.69f, 1, 1, 1, 1, [1, 1, 1, 1, 1], 0.5f, 0.9f, 0),
        [F.Site] = new([DynamiteSite], new() { [DynamiteSite] = 1 }, 0, 0, 1, 3, 3, 3, 4.5f, [1, 1, 1, 1, 1], 1.5f, 2, 0),
        [F.Truck] = new(
            [Truck],
            new() { [Truck] = 15 },
            0, 0, 0.92f, 1.5f, 3.07f, 1, 0, [0.35f, 0.38f, 0.12f, 0.7f, 0.28f], 0.9f, 1.31f, 264),
        [F.Household] = new(
            [GymEquipment, Boards, StreetLamp, TrashCan, Toilet],
            new() { [Boards] = 8, [GymEquipment] = 4, [TrashCan] = 3, [Toilet] = 1, [StreetLamp] = 1 },
            0.44f, 0.33f, 0.62f, 0.8f, 3.16f, 0.5f, 0.71f, [0.67f, 0.67f, 0.56f, 0.89f, 0.55f], 0.36f, 0.95f, 240),
        [F.Machine] = new(
            [ElectricPanel, PetrolGenerator],
            new() { [ElectricPanel] = 13 },
            0, 0, 0.43f, 1.5f, 3.8f, 0.5f, 0, [1, 0.55f, 0.55f, 0.27f, 0.55f], 0.39f, 0.43f, 60)
    };

    private static readonly ScopedModule[] CampaignModules =
    [
        new(R.Lab, new(Table, 0, [new(Chair, 0, 0.09f, 0.62f, 0, 42, 0.46f), new(TestTubes, 0, 0.28f, 0.18f, 32, 160, 0.62f), new(TestTubes, 1, 0.39f, 0.29f, 32, 170, 0.54f), new(TestTubes, 2, 0.21f, -0.19f, 32, 213, 0.46f), new(TestTubes, 3, 0.14f, 0.04f, 32, 85, 0.46f), new(TestTubes, 4, -0.08f, 0.07f, 32, 128, 0.38f), new(TestTubes, 5, 0.02f, -0.23f, 32, 213, 0.31f), new(TestTubes, 6, -0.06f, 0.12f, 32, 213, 0.31f), new(TestTubes, 7, 0.12f, 0.24f, 32, 170, 0.31f), new(TestTubes, 8, -0.39f, 0.14f, 32, 42, 0.23f), new(TestTubes, 9, 0.3f, 0.15f, 32, 85, 0.15f), new(LabEquipment, 0, -0.28f, -0.09f, 32, 170, 0.38f), new(LabEquipment, 10, 0.18f, 0.17f, 32, 0, 0.15f)])),
        new(R.Office, new(Cabinet, 64, [new(Boxes, 0, -0.21f, 0.14f, 29, 121, 0.2f), new(Boxes, 1, 0.17f, 0.13f, 28, 96, 0.2f)])),
        new(R.Office, new(Shelves, 51, [])),
        new(R.Office, new(Table, 0, [new(Chair, 0, -0.08f, 0.81f, 0, 128, 0.95f), new(Computer, 0, -0.22f, -0.05f, 32, 0, 0.32f), new(ComputerDead, 0, -0.2f, -0.08f, 32, 0, 0.5f)])),
        new(R.Office, new(Table, 21, [new(Chair, 0, -0.77f, -0.02f, 0, 213, 0.92f), new(ComputerDead, 0, 0.08f, -0.21f, 32, 160, 0.68f)])),
        new(R.Office, new(Table, 42, [new(Chair, 0, -0.16f, -0.95f, 0, 213, 0.89f), new(Computer, 0, 0.12f, 0.16f, 32, 192, 0.22f), new(ComputerDead, 0, 0.16f, 0.16f, 32, 192, 0.67f)])),
        new(R.Office, new(Table, 85, [new(Chair, 0, -0.02f, 0.95f, 0, 128, 1), new(Computer, 0, -0.16f, -0.09f, 32, 0, 0.36f), new(ComputerDead, 0, -0.2f, -0.05f, 32, 0, 0.59f)])),
        new(R.Office, new(Table, 106, [new(Chair, 0, -0.78f, 0.25f, 0, 85, 0.94f), new(Computer, 0, 0.08f, -0.09f, 32, 160, 0.18f), new(ComputerDead, 0, 0.07f, -0.17f, 32, 32, 0.76f)])),
        new(R.Storage, new(Cabinet, 0, [new(Boxes, 0, -0.1f, 0.09f, 27, 160, 0.38f), new(Boxes, 1, -0.09f, -0.23f, 42, 224, 0.38f), new(Boxes, 2, -0.08f, -0.17f, 42, 112, 0.25f)])),
        new(R.Storage, new(Shelves, 0, [])),
        new(R.Storage, new(Shelves, 51, [new(Boxes, 0, 0.01f, -0.12f, 49, 160, 0.21f), new(Boxes, 1, 0.01f, 0.17f, 49, 240, 0.21f), new(Boxes, 2, 0.02f, -0.08f, 49, 48, 0.15f)])),
        new(null, new(Cabinet, 0, [new(Boxes, 0, -0.08f, -0.15f, 28, 160, 0.16f), new(Boxes, 1, -0.09f, 0.17f, 28, 112, 0.16f)])),
        new(null, new(Cabinet, 64, [new(Boxes, 0, -0.21f, 0.14f, 29, 121, 0.2f), new(Boxes, 1, 0.17f, 0.13f, 28, 96, 0.2f)])),
        new(null, new(RadioactiveBarrel, 0, [new(RadioactiveFlask, 0, 0.65f, 0.09f, 0, 0, 0.22f)])),
        new(null, new(Table, 0, [new(Chair, 0, -0.03f, 0.68f, 0, 42, 0.78f), new(Computer, 0, -0.22f, -0.05f, 32, 0, 0.19f), new(ComputerDead, 0, -0.2f, -0.05f, 32, 128, 0.33f), new(TestTubes, 0, 0.28f, 0.18f, 32, 160, 0.25f), new(TestTubes, 1, 0.48f, -0.17f, 32, 42, 0.22f), new(TestTubes, 2, 0.21f, -0.19f, 32, 213, 0.19f), new(TestTubes, 3, 0.14f, 0.04f, 32, 85, 0.17f), new(LabEquipment, 0, 0.04f, -0.14f, 32, 170, 0.19f)])),
        new(null, new(Table, 21, [new(Chair, 0, -0.77f, -0.02f, 0, 213, 0.94f), new(ComputerDead, 0, 0.08f, -0.21f, 32, 160, 0.55f)])),
        new(null, new(Table, 42, [new(Chair, 0, -0.16f, -0.95f, 0, 213, 0.81f), new(Computer, 0, 0.12f, 0.16f, 32, 192, 0.19f), new(ComputerDead, 0, 0.16f, 0.09f, 32, 64, 0.67f)])),
        new(null, new(Table, 64, [new(Chair, 0, 0.92f, -0.22f, 0, 213, 0.92f), new(ComputerDead, 0, -0.03f, 0.28f, 32, 224, 0.92f)])),
        new(null, new(Table, 85, [new(Chair, 0, -0.02f, 0.95f, 0, 128, 1), new(Computer, 0, -0.16f, -0.06f, 32, 0, 0.38f), new(ComputerDead, 0, -0.2f, -0.05f, 32, 0, 0.54f)])),
        new(null, new(Table, 106, [new(Chair, 0, -0.78f, 0.25f, 0, 85, 0.94f), new(Computer, 0, 0.08f, -0.09f, 32, 160, 0.18f), new(ComputerDead, 0, 0.07f, -0.17f, 32, 32, 0.76f)]))
    ];

    private static readonly DirectionRow[] CampaignDirectionRows =
    [
        new(BigComputer, WallSides.UpperBack, new() { [109] = 22, [73] = 8, [0] = 4, [36] = 3 }),
        new(BigComputer, WallSides.UpperSlash, new() { [128] = 8, [18] = 2, [0] = 1 }),
        new(Container, WallSides.UpperBack, new() { [0] = 9, [85] = 3, [42] = 2 }),
        new(Container, WallSides.UpperSlash, new() { [0] = 3, [85] = 2, [170] = 1 }),
        new(Container, WallSides.LowerBack, new() { [0] = 4, [85] = 1, [170] = 1 }),
        new(Container, WallSides.LowerSlash, new() { [85] = 4, [0] = 2 }),
        new(Cylinder, WallSides.UpperBack, new() { [0] = 7, [42] = 5, [128] = 4, [213] = 3, [85] = 1 }),
        new(Cylinder, WallSides.UpperSlash, new() { [85] = 6, [42] = 4, [170] = 4, [0] = 2, [51] = 1 }),
        new(Barrel, WallSides.UpperBack, new() { [0] = 6, [153] = 6, [204] = 5, [51] = 3, [102] = 2 }),
        new(Barrel, WallSides.UpperSlash, new() { [0] = 7, [204] = 5, [51] = 3, [85] = 2, [153] = 2 }),
        new(Shelves, WallSides.UpperBack, new() { [51] = 49, [42] = 6 }),
        new(Shelves, WallSides.UpperSlash, new() { [0] = 62, [21] = 5 }),
        new(Shelves, WallSides.LowerBack, new() { [51] = 17, [204] = 1 }),
        new(Shelves, WallSides.LowerSlash, new() { [0] = 33 }),
        new(Table, WallSides.UpperBack, new() { [21] = 29, [106] = 14, [192] = 4 }),
        new(Table, WallSides.UpperSlash, new() { [0] = 31, [85] = 24, [170] = 3 }),
        new(Table, WallSides.LowerBack, new() { [64] = 4, [149] = 2, [42] = 1, [51] = 1, [192] = 1 }),
        new(Table, WallSides.LowerSlash, new() { [42] = 5, [128] = 3, [213] = 2, [51] = 1 }),
        new(Cabinet, WallSides.UpperBack, new() { [170] = 42, [0] = 26, [42] = 4 }),
        new(Cabinet, WallSides.UpperSlash, new() { [192] = 47, [21] = 19, [64] = 7, [106] = 6 }),
        new(Crate, WallSides.UpperBack, new() { [0] = 19, [128] = 18, [42] = 10, [85] = 6, [213] = 6 }),
        new(Crate, WallSides.UpperSlash, new() { [128] = 21, [0] = 18, [85] = 18, [170] = 7, [42] = 5 })
    ];

    private static readonly DirectionRow[] DirectionRows =
    [
        new(Table, WallSides.None, new() { [192] = 79 }),
        new(ScatteredPaper, WallSides.None, new() { [192] = 0.67f, [0] = 0.13f, [64] = 0.13f, [128] = 0.07f }),
        new(Container, WallSides.None, new() { [0] = 40, [85] = 32, [170] = 12 }),
        new(Container2, WallSides.None, new() { [85] = 25, [0] = 21 }),
        new(Container2Alt, WallSides.None, new() { [0] = 110, [85] = 79 }),
        new(Cylinder, WallSides.None, new() { [213] = 11, [170] = 10, [204] = 6 }),
        new(Barrel, WallSides.None, new() { [0] = 27 }),
        new(Crate, WallSides.None, new() { [0] = 228, [128] = 149 }),
        new(Cabinet, WallSides.None, new() { [0] = 27, [85] = 21, [170] = 20, [128] = 13 }),
        new(BigComputer, WallSides.None, new() { [73] = 7, [0] = 6, [36] = 5, [106] = 4 }),
        new(RadioactiveBarrel, WallSides.None, new() { [0] = 12 }),
        new(BioContainer, WallSides.None, new() { [0] = 48 }),
        new(Plant, WallSides.None, new() { [0] = 11, [64] = 4 }),
        new(Shelves, WallSides.None, new() { [0] = 34, [51] = 19 }),
        new(Truck, WallSides.None, new() { [0] = 16, [192] = 5 }),
        new(Boards, WallSides.None, new() { [36] = 4, [146] = 3, [109] = 2 }),
        new(TrashCan, WallSides.None, new() { [0] = 5, [128] = 4, [192] = 4 }),
        new(GymEquipment, WallSides.None, new() { [42] = 8, [0] = 8, [213] = 7, [176] = 4 }),
        new(StreetLamp, WallSides.None, new() { [0] = 7, [192] = 3 }),
        new(PetrolGenerator, WallSides.None, new() { [0] = 3, [192] = 1 }),
        new(ElectricPanel, WallSides.None, new() { [128] = 3 }),
        new(Missile, WallSides.None, new() { [128] = 1, [0] = 1, [61] = 1 }),
        new(Plant, WallSides.UpperBack, new() { [0] = 31, [64] = 5 }),
        new(Cabinet, WallSides.UpperBack, new() { [170] = 104, [0] = 73, [42] = 43, [128] = 43, [85] = 41 }),
        new(Cabinet, WallSides.UpperSlash, new() { [192] = 99, [21] = 78, [64] = 49, [106] = 49, [149] = 37 }),
        new(Table, WallSides.UpperSlash, new() { [0] = 50, [85] = 33 }),
        new(WaterCylinder, WallSides.UpperSlash, new() { [128] = 14, [85] = 5, [106] = 4 }),
        new(Plant, WallSides.UpperSlash, new() { [0] = 15, [64] = 6 }),
        new(Crate, WallSides.UpperBack, new() { [128] = 16, [0] = 14, [64] = 8 }),
        new(BigComputer, WallSides.UpperSlash, new() { [128] = 8, [18] = 7, [54] = 3, [91] = 3 }),
        new(Container2, WallSides.LowerSlash, new() { [85] = 2, [15] = 1, [112] = 1 }),
        new(Container2Alt, WallSides.LowerSlash, new() { [85] = 5, [0] = 3 }),
        new(WaterCylinder, WallSides.UpperBack, new() { [0] = 35 }),
        new(Table, WallSides.UpperBack, new() { [21] = 36, [106] = 23, [192] = 7 }),
        new(BigComputer, WallSides.UpperBack, new() { [109] = 26, [73] = 13, [0] = 6 }),
        new(Cabinet, WallSides.LowerSlash, new() { [21] = 13, [0] = 6, [64] = 4 }),
        new(Crate, WallSides.UpperSlash, new() { [192] = 8, [0] = 7, [128] = 6, [85] = 6, [170] = 5 }),
        new(Container, WallSides.LowerBack, new() { [0] = 4, [85] = 2 }),
        new(Container, WallSides.UpperSlash, new() { [128] = 1, [170] = 1, [0] = 1 }),
        new(Shelves, WallSides.UpperSlash, new() { [0] = 95 }),
        new(Cylinder, WallSides.UpperSlash, new() { [170] = 3, [85] = 2, [128] = 2, [213] = 1, [0] = 1 }),
        new(Shelves, WallSides.LowerSlash, new() { [0] = 39 }),
        new(Shelves, WallSides.UpperBack, new() { [51] = 76 }),
        new(Barrel, WallSides.UpperBack, new() { [0] = 1, [51] = 1, [102] = 1, [16] = 1, [4] = 1, [54] = 1, [49] = 1, [21] = 1, [117] = 1 }),
        new(Barrel, WallSides.LowerSlash, new() { [0] = 4, [102] = 1, [242] = 1, [57] = 1, [51] = 1 }),
        new(Table, WallSides.LowerSlash, new() { [128] = 6, [42] = 5, [0] = 4, [85] = 3 }),
        new(Table, WallSides.LowerBack, new() { [64] = 14, [149] = 2 }),
        new(Crate, WallSides.LowerSlash, new() { [128] = 2, [85] = 1, [0] = 1 }),
        new(RadioactiveBarrel, WallSides.LowerSlash, new() { [128] = 3, [24] = 1, [98] = 1, [101] = 1, [54] = 1 }),
        new(RadioactiveBarrel, WallSides.LowerBack, new() { [0] = 1, [13] = 1, [72] = 1, [95] = 1, [54] = 1 }),
        new(RadioactiveBarrel, WallSides.UpperSlash, new() { [0] = 2, [21] = 2 }),
        new(Cabinet, WallSides.LowerBack, new() { [0] = 8, [42] = 5, [64] = 3, [192] = 3 }),
        new(Shelves, WallSides.LowerBack, new() { [51] = 22, [64] = 4 }),
        new(Missile, WallSides.UpperBack, new() { [128] = 4, [64] = 2 }),
        new(Barrel, WallSides.LowerBack, new() { [241] = 1, [133] = 1, [232] = 1, [186] = 1, [102] = 1 }),
        new(Barrel, WallSides.UpperSlash, new() { [204] = 3, [0] = 3 }),
        new(Cylinder, WallSides.UpperBack, new() { [128] = 3, [22] = 1, [217] = 1, [203] = 1, [42] = 1, [0] = 1, [85] = 1 }),
        new(Container2Alt, WallSides.UpperSlash, new() { [85] = 3, [0] = 3, [224] = 1 }),
        new(Container2, WallSides.UpperBack, new() { [0] = 3 }),
        new(Container, WallSides.LowerSlash, new() { [85] = 4, [54] = 1, [248] = 1, [0] = 1 }),
        new(Boards, WallSides.UpperBack, new() { [146] = 10, [219] = 5, [0] = 2 }),
        new(Boards, WallSides.UpperSlash, new() { [182] = 7, [42] = 4 }),
        new(Crate, WallSides.LowerBack, new() { [86] = 1, [6] = 1, [125] = 1, [128] = 1 }),
        new(GymEquipment, WallSides.UpperBack, new() { [128] = 6, [146] = 2 }),
        new(StreetLamp, WallSides.UpperBack, new() { [36] = 5, [64] = 2 }),
        new(Container2Alt, WallSides.LowerBack, new() { [0] = 9 }),
        new(ElectricPanel, WallSides.UpperBack, new() { [0] = 8 }),
        new(ElectricPanel, WallSides.UpperSlash, new() { [128] = 10 }),
        new(Toilet, WallSides.UpperBack, new() { [0] = 5, [128] = 1 }),
        new(BioContainer, WallSides.UpperBack, new() { [0] = 4, [69] = 1, [53] = 1 }),
        new(BioContainer, WallSides.LowerBack, new() { [190] = 1, [0] = 1, [49] = 1, [122] = 1, [15] = 1, [83] = 1 }),
        new(Container2Alt, WallSides.UpperBack, new() { [0] = 2, [213] = 1, [180] = 1 }),
        new(RadioactiveBarrel, WallSides.UpperBack, new() { [54] = 2, [140] = 1, [68] = 1, [39] = 1, [193] = 1, [138] = 1, [163] = 1, [0] = 1 }),
        new(Missile, WallSides.UpperSlash, new() { [0] = 19 }),
        new(Cylinder, WallSides.LowerBack, new() { [213] = 3 }),
        new(BigComputer, WallSides.LowerSlash, new() { [91] = 2, [73] = 1 }),
        new(Container, WallSides.UpperBack, new() { [0] = 2, [42] = 2, [85] = 1 }),
        new(Truck, WallSides.UpperSlash, new() { [128] = 2, [0] = 1 })
    ];
    private static readonly Dictionary<KnownObject, Angle[]> DummyDirTable = new()
    {
        [Truck] = [0, 128, 0, 128],
        [BioContainer] = [128],
        [StreetLamp] = [0]
    };

    private static readonly Dictionary<KnownObject, AttachedPiece[]> AttachedTable = new()
    {
        [Chair] = [new(ScatteredPaper, 0.13f, -0.15f, 0.28f, ExceptIn: R.ComputerRoom)],
        [Table] = [new(EmbeddedShadow, 0.08f, -0.06f, 1), new(ScatteredPaper, -0.13f, 0.24f, 0.15f)],
        [Shelves] = [new(EmbeddedShadow, 0.02f, 0.01f, 0.79f)],
        [BigComputer] = [new(EmbeddedShadow, -0.36f, 0.16f, 1)],
        [Cabinet] = [new(EmbeddedShadow, 0.04f, -0.01f, 0.41f)],
        [Truck] = [new(ZDummy, 0, 0.07f, 0.96f), new(EmbeddedShadow, -0.29f, 0.29f, 1)],
        [BioContainer] =
        [
            new(ZDummy, 0.02f, 0.01f, 1), new(EmbeddedShadow, 1.35f, -0.69f, 1, WallSet.Basement), new(EmbeddedShadow, 1.37f, -0.37f, 1, WallSet.Basement),
            new(EmbeddedShadow, 1.36f, -0.15f, 1, WallSet.Basement), new(EmbeddedShadow, 1.29f, 0.11f, 1, WallSet.Basement), new(EmbeddedShadow, 1.11f, 0.34f, 1, WallSet.Basement),
            new(EmbeddedShadow, 0.92f, 0.51f, 1, WallSet.Basement), new(EmbeddedShadow, 0.83f, 0.67f, 1, WallSet.Basement), new(EmbeddedShadow, 0.67f, 0.82f, 1, WallSet.Basement),
            new(EmbeddedShadow, 0.48f, 0.9f, 1, WallSet.Basement), new(EmbeddedShadow, 0.32f, 0.91f, 1, WallSet.Basement), new(EmbeddedShadow, 0.09f, 0.94f, 1, WallSet.Basement),
            new(EmbeddedShadow, -0.1f, 0.93f, 1, WallSet.Basement)
        ],
        [WaterCylinder] = [new(EmbeddedShadow, 0.1f, -0.02f, 0.89f)],
        [Cylinder] = [new(EmbeddedShadow, -0.12f, -0.01f, 0.11f)],
        [Container] = [new(EmbeddedShadow, -0.2f, 0.28f, 0.09f)],
        [Container2Alt] = [new(EmbeddedShadow, -0.3f, 0.5f, 0.03f)],
        [Crate] = [new(EmbeddedShadow, -0.08f, 0.02f, 0.03f)],
        [StreetLamp] = [new(ZDummy, 0.12f, -0.03f, 0.6f)]
    };

    private static readonly Dictionary<R, VictimRule> VictimTable = new()
    {
        [R.Office] = new(1.04f, 0.89f, [F.Chair]),
        [R.Lab] = new(0.65f, 1, [F.Labware, F.Chair, F.Table]),
        [R.MachineRoom] = new(0.67f, 0, [F.Machine, F.Shelf]),
        [R.Storage] = new(0.41f, 0.27f, [F.Crate, F.Cabinet, F.Shelf]),
        [R.ComputerRoom] = new(0.32f, 0.82f, [F.Chair, F.Bank, F.Console]),
        [R.Depot] = new(0.1f, 0, [F.Crate, F.Container, F.Cylinder, F.Barrel]),
        [R.Hall] = new(0.05f, 0, [])
    };

    private static readonly Fixture[] FixtureRows =
    [
        new(new() { [MonitorDead] = 0.65f, [KnownObject.Monitor] = 0.35f }, new() { [R.Office] = 0.045f, [R.Lab] = 0.074f, [R.Hall] = 0.015f, [R.Passage] = 0.012f }, 0.45f, 55,
            new() { [WallSides.UpperBack] = 64, [WallSides.UpperSlash] = 0 }),
        new(new() { [WallObjects] = 1 }, new() { [R.Office] = 0.018f, [R.ComputerRoom] = 0.018f, [R.Hall] = 0.015f, [R.Depot] = 0.004f }, 0.42f, 20,
            new() { [WallSides.UpperBack] = 0, [WallSides.UpperSlash] = 25 })
    ];

    private static readonly Dictionary<Angle, Seat> SeatRows = new()
    {
        [0] = new(0, WallSides.UpperSlash, new() { [WallSet.Basement] = 0.76f, [WallSet.Concrete] = 0.6f }),
        [64] = new(1, WallSides.UpperBack, new() { [WallSet.Basement] = 0.73f, [WallSet.Concrete] = 0.6f })
    };

    private static readonly Dictionary<F, SeatOffsets> SeatPartners = new()
    {
        [F.Container] = new(
            [0, 1],
            [new(0.87f, -0.24f), new(1.45f, -0.62f), new(1.05f, -0.2f), new(0.94f, -0.03f)],
            [new(0.83f, 0.65f), new(0.95f, -0.37f), new(0.95f, -0.15f), new(0.86f, 0.14f), new(0.92f, 0.33f), new(0.95f, 0.38f)])
    };

    private static readonly HeapRule HeapTable = new(
        new() { [F.Container] = 0.73f, [F.Barrel] = 0.14f, [F.Crate] = 0.09f },
        new()
        {
            [F.Container] = new() { [F.Crate] = 0.41f, [F.Container] = 0.28f, [F.Barrel] = 0.25f, [F.Cylinder] = 0.04f },
            [F.Barrel] = new() { [F.Barrel] = 0.75f, [F.Crate] = 0.16f, [F.Cylinder] = 0.09f },
            [F.Crate] = new() { [F.Crate] = 0.64f, [F.Barrel] = 0.35f },
            [F.Missile] = new() { [F.Missile] = 0.48f, [F.Barrel] = 0.48f, [F.Crate] = 0.04f },
            [F.Cylinder] = new() { [F.Cylinder] = 0.38f, [F.Crate] = 0.38f, [F.Barrel] = 0.25f },
            [F.Truck] = new() { [F.Crate] = 0.4f, [F.Barrel] = 0.31f, [F.Container] = 0.23f, [F.Cylinder] = 0.05f }
        },
        [3, 13],
        GroupOffsets(
        [
            new(F.Barrel, F.Barrel, [new(0.1f, -0.5f), new(0.6f, 0), new(0, 0.7f), new(0.4f, 0.4f), new(-0.4f, -0.5f), new(0.1f, 0.7f), new(0.8f, -0.2f), new(-0.6f, 0)]),
            new(F.Barrel, F.Container, [new(-0.4f, -0.9f), new(-0.5f, -0.8f), new(-0.6f, -0.8f), new(0.9f, 0.4f), new(1, 0.2f), new(-1.1f, 0.1f), new(0.4f, 0.1f), new(0.4f, -0.1f)]),
            new(F.Crate, F.Barrel, [new(-0.6f, -0.1f), new(-0.2f, -0.8f), new(0.5f, 0.4f), new(0.6f, 0.3f), new(0.1f, 0.5f), new(-0.7f, 0.3f), new(0.4f, -0.6f), new(0.4f, 0.7f)]),
            new(F.Barrel, F.Cylinder, [new(-0.4f, -0.4f), new(0.5f, 0), new(-0.3f, -0.4f), new(0.3f, 0.4f), new(-0.1f, -0.3f), new(-0.6f, 0.4f), new(0, 0.5f), new(0.2f, -0.1f)]),
            new(F.Container, F.Container, [new(-0.1f, 1.3f), new(-0.1f, 1.4f), new(1.2f, -0.1f), new(-1.2f, 0.1f), new(1.3f, -0.1f), new(0.2f, 1.2f), new(0, 1.2f), new(1.3f, -0.8f)]),
            new(F.Crate, F.Container, [new(-0.2f, -0.9f), new(0.2f, -0.9f), new(0.9f, 0.3f), new(1, 0.1f), new(-0.4f, -1), new(0.9f, 0.4f), new(-0.1f, -0.8f), new(-0.1f, -0.9f)]),
            new(F.Cylinder, F.Container, [new(0.8f, 0.2f), new(0.1f, -0.1f), new(0, 0.1f), new(-0.1f, -0.8f), new(-0.5f, -0.7f), new(0.9f, -0.2f), new(-0.6f, -0.7f), new(-0.5f, -0.8f)]),
            new(F.Container, F.Missile, [new(0.5f, 0.9f), new(0.9f, 0.8f), new(1.3f, 0.5f), new(0.5f, -1.3f), new(0.9f, 0.6f), new(0.6f, 1)]),
            new(F.Crate, F.Crate, [new(0.5f, 0), new(-0.5f, 0), new(0, -0.6f), new(0.2f, 0.5f), new(0, 0.6f), new(0.6f, 0), new(0, 0.5f), new(-0.2f, -0.5f)]),
            new(F.Crate, F.Cylinder, [new(0.8f, 0.1f), new(-0.3f, -0.9f), new(-0.3f, -0.1f), new(-0.4f, -0.3f), new(-0.7f, 0), new(0.8f, -0.7f), new(-0.6f, 0.4f), new(0, -0.6f)]),
            new(F.Cylinder, F.Cylinder, [new(0, 0.3f), new(0.3f, 0), new(0, -0.3f), new(0, 0.2f), new(0, -0.2f), new(0.3f, 0.3f), new(0, -0.8f), new(0.1f, -0.4f)]),
            new(F.Missile, F.Missile, [new(0, 0.5f), new(0.1f, 0.5f), new(-0.1f, -0.5f), new(-0.6f, 0), new(-0.5f, 0.1f), new(-0.5f, 0), new(0.5f, 0), new(0, -0.5f)])
        ]),
        new()
        {
            [new(F.Barrel, F.Barrel)] = 353,
            [new(F.Barrel, F.Container)] = 182,
            [new(F.Crate, F.Barrel)] = 204,
            [new(F.Barrel, F.Cylinder)] = 36,
            [new(F.Barrel, F.Missile)] = 3,
            [new(F.Barrel, F.Truck)] = 2,
            [new(F.Container, F.Container)] = 217,
            [new(F.Crate, F.Container)] = 324,
            [new(F.Cylinder, F.Container)] = 39,
            [new(F.Container, F.Missile)] = 9,
            [new(F.Container, F.Truck)] = 6,
            [new(F.Crate, F.Crate)] = 457,
            [new(F.Crate, F.Cylinder)] = 15,
            [new(F.Crate, F.Missile)] = 2,
            [new(F.Crate, F.Truck)] = 6,
            [new(F.Cylinder, F.Cylinder)] = 48,
            [new(F.Missile, F.Missile)] = 27
        },
        new() { [F.Container] = new(0.13f, new() { [F.Container] = 0.97f, [F.Barrel] = 0.03f }, 59, [new(0, 0), new(-0.5f, 0.1f), new(0.9f, 0), new(-0.1f, -0.2f), new(-0.5f, -0.3f), new(-0.2f, -0.1f), new(0.2f, 0.2f), new(0, 0.3f)]) },
        0.06f,
        [new(-0.3f, -1.8f), new(-0.7f, -1.2f), new(0.5f, -1.9f), new(-1, -1.4f), new(1.2f, 0.7f), new(-0.1f, 1.5f), new(-1.2f, -0.7f), new(-0.7f, 1.7f)]);

    private static readonly Dictionary<FamilyPair, PairSpacing> SpacingTable = new()
    {
        [new(F.Bank, F.Barrel)] = new(1.05f, 1.05f),
        [new(F.Bank, F.Crate)] = new(1.36f, 1.36f),
        [new(F.Barrel, F.Barrel)] = new(0.64f, 0.46f),
        [new(F.Barrel, F.Cabinet)] = new(0.45f, 0.45f),
        [new(F.Barrel, F.Container)] = new(0.8f, 0.8f),
        [new(F.Barrel, F.Crate)] = new(0.66f, 0.45f),
        [new(F.Barrel, F.Cylinder)] = new(0.22f, 0.33f),
        [new(F.Barrel, F.Labware)] = new(0.66f, 0.63f),
        [new(F.Barrel, F.Missile)] = new(0.53f, 0.53f),
        [new(F.Barrel, F.Shelf)] = new(0.6f, 0.99f),
        [new(F.Barrel, F.Truck)] = new(0.94f, 0.94f),
        [new(F.Cabinet, F.Cabinet)] = new(0.28f, 0.46f),
        [new(F.Cabinet, F.Chair)] = new(1.27f, 0.78f),
        [new(F.Cabinet, F.Console)] = new(0.74f, 0.74f),
        [new(F.Cabinet, F.Container)] = new(1.16f, 1.33f),
        [new(F.Cabinet, F.Crate)] = new(0.7f, 0.52f),
        [new(F.Cabinet, F.Cylinder)] = new(0.65f, 0.65f),
        [new(F.Cabinet, F.Plant)] = new(0.51f, 0.45f),
        [new(F.Cabinet, F.Shelf)] = new(0.8f, 0.8f),
        [new(F.Cabinet, F.Table)] = new(1.02f, 0.76f),
        [new(F.Cabinet, F.WaterCylinder)] = new(0.68f, 0.41f),
        [new(F.Chair, F.Chair)] = new(0.61f, 0.92f),
        [new(F.Chair, F.Console)] = new(1.05f, 1.05f),
        [new(F.Chair, F.Crate)] = new(0.58f, 0.58f),
        [new(F.Chair, F.Household)] = new(0.59f, 0.59f),
        [new(F.Chair, F.Labware)] = new(0.88f, 0.88f),
        [new(F.Chair, F.Machine)] = new(0.91f, 0.91f),
        [new(F.Chair, F.Plant)] = new(0.69f, 0.69f),
        [new(F.Chair, F.Shelf)] = new(0.97f, 0.97f),
        [new(F.Chair, F.Table)] = new(0.52f, 0.54f),
        [new(F.Chair, F.WaterCylinder)] = new(0.62f, 0.62f),
        [new(F.Console, F.Console)] = new(0.31f, 0.88f),
        [new(F.Container, F.Container)] = new(1.19f, 1.19f),
        [new(F.Container, F.Crate)] = new(0.84f, 0.78f),
        [new(F.Container, F.Cylinder)] = new(0.77f, 0.8f),
        [new(F.Container, F.Labware)] = new(0.75f, 0.75f),
        [new(F.Container, F.Missile)] = new(0.99f, 0.99f),
        [new(F.Container, F.Shelf)] = new(1.15f, 1.42f),
        [new(F.Container, F.Truck)] = new(1.15f, 1.54f),
        [new(F.Crate, F.Crate)] = new(0.47f, 0.45f),
        [new(F.Crate, F.Cylinder)] = new(0.3f, 0.54f),
        [new(F.Crate, F.Household)] = new(0.56f, 0.56f),
        [new(F.Crate, F.Labware)] = new(0.72f, 0.65f),
        [new(F.Crate, F.Missile)] = new(0.89f, 0.89f),
        [new(F.Crate, F.Plant)] = new(0.4f, 0.57f),
        [new(F.Crate, F.Shelf)] = new(0.46f, 0.47f),
        [new(F.Crate, F.Table)] = new(0.78f, 0.78f),
        [new(F.Crate, F.Truck)] = new(0.88f, 0.88f),
        [new(F.Crate, F.WaterCylinder)] = new(0.44f, 0.69f),
        [new(F.Cylinder, F.Cylinder)] = new(0.26f, 0.26f),
        [new(F.Cylinder, F.Shelf)] = new(0.51f, 0.51f),
        [new(F.Household, F.Household)] = new(0.9f, 0.39f),
        [new(F.Household, F.Table)] = new(0.73f, 0.73f),
        [new(F.Labware, F.Labware)] = new(0.53f, 0.52f),
        [new(F.Labware, F.Machine)] = new(0.41f, 0.41f),
        [new(F.Labware, F.Missile)] = new(0.75f, 0.75f),
        [new(F.Labware, F.Table)] = new(0.99f, 0.99f),
        [new(F.Machine, F.Table)] = new(0.73f, 0.73f),
        [new(F.Missile, F.Missile)] = new(0.41f, 0.26f),
        [new(F.Missile, F.Shelf)] = new(1.09f, 1.09f),
        [new(F.Plant, F.Plant)] = new(0.9f, 0.9f),
        [new(F.Plant, F.Table)] = new(0.88f, 0.88f),
        [new(F.Plant, F.WaterCylinder)] = new(0.57f, 0.47f),
        [new(F.Shelf, F.Shelf)] = new(1.42f, 1.32f),
        [new(F.Shelf, F.Table)] = new(0.98f, 0.98f),
        [new(F.Table, F.Table)] = new(1.22f, 0.56f),
        [new(F.Table, F.WaterCylinder)] = new(0.93f, 0.93f)
    };

    private static readonly Dictionary<KnownObject, Dictionary<Angle, float>> FrameSpacingTable = new()
    {
        [BigComputer] = new() { [73] = 0.31f, [109] = 1.06f },
        [Container] = new() { [0] = 1.18f, [85] = 1.34f },
        [Barrel] = new() { [0] = 0.64f },
        [Shelves] = new() { [0] = 1.44f, [51] = 1.42f },
        [Table] = new() { [0] = 1.44f, [21] = 1.39f, [42] = 1.44f, [64] = 1.35f, [85] = 0.59f, [106] = 1.61f, [170] = 0.58f, [192] = 1.46f, [234] = 1.46f },
        [Chair] = new() { [0] = 0.61f, [85] = 1.28f, [170] = 1.01f, [213] = 1.57f },
        [Plant] = new() { [0] = 0.9f },
        [Cabinet] = new() { [0] = 0.87f, [21] = 0.67f, [42] = 0.95f, [64] = 0.9f, [85] = 0.53f, [106] = 0.49f, [128] = 0.5f, [149] = 0.58f, [170] = 0.25f, [192] = 0.29f },
        [ExperimentFlasks] = new() { [18] = 0.99f },
        [Crate] = new() { [0] = 0.44f, [42] = 0.5f, [85] = 0.69f, [128] = 0.59f, [170] = 0.59f },
        [RadioactiveBarrel] = new() { [0] = 0.55f, [128] = 0.45f },
        [RadioactiveFlask] = new() { [0] = 0.55f, [85] = 0.94f, [128] = 0.53f },
        [Missile] = new() { [0] = 0.41f, [51] = 0.46f, [128] = 0.41f },
        [Container2] = new() { [85] = 1.17f },
        [Container2Alt] = new() { [0] = 1.2f, [85] = 1.08f }
    };

    private static readonly Dictionary<KnownObject, Dictionary<Angle, float>> EndClearanceTable = new()
    {
        [BigComputer] = new() { [109] = 0.95f },
        [Container] = new() { [0] = 0.78f, [85] = 0.93f },
        [Barrel] = new() { [0] = 1.35f, [204] = 0.87f },
        [Cylinder] = new() { [0] = 1.16f, [128] = 0.81f },
        [Shelves] = new() { [0] = 0.74f, [51] = 0.83f },
        [Table] = new() { [0] = 0.89f, [21] = 0.93f, [85] = 1.02f, [106] = 0.83f, [192] = 0.97f },
        [WaterCylinder] = new() { [0] = 0.63f },
        [Plant] = new() { [0] = 0.61f },
        [Cabinet] = new() { [0] = 0.53f, [21] = 0.75f, [42] = 0.58f, [64] = 0.56f, [85] = 0.55f, [106] = 0.82f, [128] = 0.6f, [149] = 0.88f, [170] = 0.47f, [192] = 0.64f },
        [ExperimentFlasks] = new() { [0] = 0.86f },
        [Crate] = new() { [0] = 0.72f, [42] = 0.88f, [85] = 0.83f, [128] = 1.07f, [170] = 1.23f },
        [RadioactiveBarrel] = new() { [128] = 0.86f },
        [Container2] = new() { [0] = 0.98f },
        [Container2Alt] = new() { [0] = 0.84f, [85] = 0.84f }
    };

    public static FurnitureGrammar Default { get; } = new(
        new() { [R.Bare] = R.Hall },
        Programs, FamilyTable, GroupModules(SharedModuleRows.Concat(SceneModuleRows)), GroupDirections(DirectionRows.Concat(SceneDirectionRows)),
        AttachedTable, DummyDirTable, SceneTable, HeapTable, SpacingTable, FrameSpacingTable, EndClearanceTable, [BlastMark, Boards, Books, GymEquipment, NewChair, PetrolGenerator, RecordPlayer, SmallShadow, StreetLamp, Telephone, Television, Toilet, TrashCan, Windows],
        VictimTable, new(0.83f, [0.6f, 1.4f], 2, 1.9f, 1.29f, [8, 32], 1.25f, [1, 8], 0.3f, 0.8f, 48, 40), FixtureRows,
        new(new() { [R.ComputerRoom] = 0.68f, [R.Office] = 0.33f, [R.Hall] = 0.03f }, 0.25f, [1, 2], 0.2f, [20, 42], 2, 3),
        new()
        {
            [SoldierCorpse] = new(new() { [0] = 4, [64] = 13, [128] = 25, [192] = 26 }, SeatRows, 0.35f, SeatPartners),
            [ScientistCorpse] = new(new() { [0] = 17, [64] = 34, [128] = 27, [192] = 18 }, [], 0, [])
        })
    {
        Spots = AllSpots
    };

    public static FurnitureGrammar Campaign { get; } = Default with
    {
        Families = FamilyTable.ToDictionary(pair => pair.Key, pair => pair.Key == F.Cabinet ? pair.Value with { RunWeights = [95, 34, 8, 3, 2], Step = 0.4f, RunGap = 1.5f } : pair.Value),
        Directions = GroupDirections(DirectionRows
            .Where(row => !CampaignDirectionRows.Any(campaign => campaign.Id == row.Id && campaign.Face == row.Face))
            .Concat(CampaignDirectionRows)
            .Concat(SceneDirectionRows)),
        Types = Default.Types.ToDictionary(pair => pair.Key, pair => pair.Value with { Companions = WithCampaignModules(pair.Value.Companions, pair.Key) }),
        SharedModules = WithCampaignModules(Default.SharedModules, null),
        Spots = AllSpots.Where(pair => !CampaignSpots.ContainsKey(pair.Key)).Concat(CampaignSpots).ToDictionary()
    };

    public static FurnitureGrammar CampaignBasement { get; } = WithWallSet(Campaign, BasementPrograms, BasementHeap, BasementIds);

    public static FurnitureGrammar CampaignConcrete { get; } = WithWallSet(Campaign, ConcretePrograms, ConcreteHeap, ConcreteIds);

    public static FurnitureGrammar For(WallSet wallSet) => wallSet switch
    {
        WallSet.Basement => CampaignBasement,
        WallSet.Concrete => CampaignConcrete,
        _ => Campaign
    };

    private static FurnitureGrammar WithWallSet(FurnitureGrammar grammar, Dictionary<R, RoomProgram> programs, HeapRule heap, Dictionary<F, FamilyIds> ids) => grammar with
    {
        Types = grammar.Types.ToDictionary(pair => pair.Key, pair => programs.TryGetValue(pair.Key, out var own) ? own with { Companions = pair.Value.Companions } : pair.Value),
        Heap = heap,
        Families = grammar.Families.ToDictionary(pair => pair.Key, pair => ids.TryGetValue(pair.Key, out var own)
            ? pair.Value with { Ids = own.Ids, MixShare = own.MixShare, MinorityShare = own.MinorityShare }
            : pair.Value)
    };

    private static Dictionary<KnownObject, Dictionary<Angle, Companion[]>> WithCampaignModules(Dictionary<KnownObject, Dictionary<Angle, Companion[]>> modules, R? type)
    {
        var merged = modules.ToDictionary(pair => pair.Key, pair => new Dictionary<Angle, Companion[]>(pair.Value));
        foreach (var row in CampaignModules.Where(row => row.Type == type))
        {
            if (!merged.TryGetValue(row.Module.Anchor, out var directions))
            {
                directions = new Dictionary<Angle, Companion[]>(Default.SharedModules.GetValueOrDefault(row.Module.Anchor) ?? []);
                merged[row.Module.Anchor] = directions;
            }

            directions[row.Module.Direction] = row.Module.Pieces;
        }

        return merged;
    }
}