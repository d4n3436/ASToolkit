using ASToolkit.Formats;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Style;
using ASToolkit.Patching;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed class GenerateCommand : Command<GenerateSettings>
{
    public override int Execute(GenerateSettings settings, CancellationToken cancellationToken)
    {
        var pipeline = new LevelPipeline(ObjectTable.Load(Path.Combine(settings.Game, "objects.res")), settings.Style);
        var table = new Table().AddColumns("Level", "Building", "Rooms", "Doors", "Phases", "Hit points", "Status");
        int[] levels = settings.IsAddOnStyle
            ? Enumerable.Range(1, GenerationStyle.AddOn.LevelCount).ToArray()
            : Enumerable.Range(settings.First, settings.Last - settings.First + 1).ToArray();
        var generatedLevels = new PipelineLevel?[levels.Length];
        int done = 0;
        AnsiConsole.Status().Start($"Generating {levels.Length} levels", status =>
        {
            var options = new ParallelOptions { CancellationToken = cancellationToken, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, levels.Length, options, i =>
            {
                generatedLevels[i] = pipeline.Generate(settings.Seed, levels[i]);
                status.Status($"Generated {Interlocked.Increment(ref done)} of {levels.Length} levels");
            });
        });

        var installed = new List<PipelineLevel>();
        foreach (var generated in generatedLevels.OfType<PipelineLevel>())
        {
            installed.Add(generated);
            var summary = generated.Summary;
            table.AddRow(generated.GameLevel.MapPath, generated.Building.ToString(), $"{summary.Rooms}", $"{summary.Doors}", $"{summary.Phases}", $"{summary.HitPoints}", "[green]generated[/]");
        }

        RandomAddOnInstaller.InstallLevels(settings.Game, settings.Style, installed, pipeline.PlanCampaign(settings.Seed).Levels.Select(brief => brief.EndMoney).ToArray());
        AnsiConsole.Write(table);
        return 0;
    }
}
