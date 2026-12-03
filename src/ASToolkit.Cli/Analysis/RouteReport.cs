using ASToolkit.Analysis.Navigation;

namespace ASToolkit.Cli.Analysis;

internal sealed record RouteReport(
    string Map,
    bool Generated,
    string? Image,
    int TourPixels,
    IReadOnlyList<RouteLeg> Legs,
    IReadOnlyList<RouteObjective> Objectives,
    IReadOnlyList<ElementReport> Elements,
    int[][] Tour);
