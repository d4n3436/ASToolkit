using ASToolkit.Formats;

namespace ASToolkit.Analysis.Navigation;

internal sealed record CollectedElement(ElementKind Kind, MergedMapSprite Sprite, int Cell, SpawnerProgram? Program);
