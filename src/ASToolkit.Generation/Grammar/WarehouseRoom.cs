using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal readonly record struct WarehouseRoom(Pick Pick, int Cells, RoomType Type, RoomKind Kind, float Share, int Phase);
