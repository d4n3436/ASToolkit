using ASToolkit.Formats;
using ASToolkit.Generation.Pipeline;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed class PreviewCommand : Command<PreviewSettings>
{
    public override int Execute(PreviewSettings settings, CancellationToken cancellationToken)
    {
        var pipeline = new LevelPipeline(ObjectTable.Load(Path.Combine(settings.Game, "objects.res")), settings.Style);
        var level = pipeline.Generate(settings.Seed, settings.Level);
        level.Write(settings.Out);
        var summary = level.Summary;
        string layout = summary.Rooms == 0
            ? "outdoor, "
            : $"{summary.Rooms} rooms, {summary.Doors} doors, {summary.Phases} phases, HP {summary.HitPoints}, ";
        AnsiConsole.MarkupLine($"Wrote [green]{Markup.Escape(settings.Out)}[/]: {layout}{level.Map.Sprites.Count} objects.");
        return 0;
    }
}
