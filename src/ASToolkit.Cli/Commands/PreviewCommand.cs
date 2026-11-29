using ASToolkit.Formats;
using ASToolkit.Generation;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed class PreviewCommand : Command<PreviewSettings>
{
    public override int Execute(PreviewSettings settings, CancellationToken cancellationToken)
    {
        var generator = new LevelGenerator(settings.Game, ObjectTable.Load(Path.Combine(settings.Game, "objects.res")), settings.Style);
        var level = generator.Generate(settings.Seed, settings.Level);
        level.Write(settings.Out);
        string layout = level is { Plan: not null, Budget: not null }
            ? $"{level.Plan.Stations.Count} stations, {level.Plan.Regions.Count} regions, gate {level.Plan.Gate}, HP target {level.Budget.TargetHitPoints}, "
            : "outdoor, ";
        AnsiConsole.MarkupLine($"Wrote [green]{Markup.Escape(settings.Out)}[/]: {layout}{level.Map.Sprites.Count} objects.");
        return 0;
    }
}
