using System.Drawing;
using ASToolkit.Generation.Model;
using ASToolkit.Generation.Structure;

namespace ASToolkit.Generation.Exterior;

internal sealed record Building(Rectangle[] Rects, HashSet<Point> Cells, float Shift, Finish Finish, int Storeys, float RoofZ, Entrance[] Doors, GridEdge? Breach, GridEdge? Spawn, float BaseZ = 0);
