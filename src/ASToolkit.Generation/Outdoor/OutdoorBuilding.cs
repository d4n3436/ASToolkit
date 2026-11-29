using ASToolkit.Analysis.Levels;
using ASToolkit.Generation.Geometry;

namespace ASToolkit.Generation.Outdoor;

internal sealed record OutdoorBuilding(UnitRect[] Rects, HashSet<Cell> Cells, float Shift, WallFinish Finish, int Storeys, float RoofZ, OutdoorDoor[] Doors, EdgeKey? Breach, EdgeKey? Spawn, float BaseZ = 0);
