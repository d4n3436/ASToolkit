using ASToolkit.Analysis.Reference;
using ASToolkit.Formats;
using ASToolkit.Generation.Output;

namespace ASToolkit.Generation.Geometry;

/// <summary>
/// Provides the floors, walls, doors, fences and roofs that every kind of generated level shares.
/// </summary>
public abstract partial class LevelBuilder
{
    private protected readonly MapBuilder _map;
    private protected readonly ObjectTable _objects;
    private protected readonly StyleModel _model;

    private protected LevelBuilder(ArmyTable armies, ObjectTable objects, StyleModel model)
    {
        _map = new MapBuilder(armies);
        _objects = objects;
        _model = model;
    }
}
