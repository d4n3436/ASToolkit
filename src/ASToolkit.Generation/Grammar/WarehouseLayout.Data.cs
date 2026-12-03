using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal sealed partial class WarehouseLayout
{
    private const int Draws = 48;
    private const int LargeClear = 2;
    private const int BigRoomCells = 100;
    private const int ExtraArms = 2;
    private const int ExtraArmOdds = 80;
    private const int OfficeOdds = 60;
    private const float BaseAreaShare = 0.85f;
    private const float CompactRoomUnits = 16;
    private const float LargeDepotUnits = 185;
    private const float PocketUnits = 40;
    private const float BayShare = 0.27f;

    private static readonly Sides[] DepotSides = [Sides.East, Sides.South, Sides.North];
    private static readonly RoomType[] StockTypes = [RoomType.Office, RoomType.Depot, RoomType.Bare, RoomType.Storage, RoomType.ComputerRoom];
    private static readonly float[] StockWeights = [0.35f, 0.3f, 0.2f, 0.1f, 0.05f];
}
