using ASToolkit.Analysis.Navigation;

namespace ASToolkit.Cli.Analysis;

internal sealed record ElementReport(
    ElementKind Kind,
    int Id,
    int X,
    int Y,
    bool Hidden,
    int CrateItem,
    float Progress,
    int Distance,
    int BranchDepth,
    int[] Trigger);
