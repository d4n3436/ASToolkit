using System.Diagnostics;
using System.Text.Json;
using ASToolkit.Formats;
using ASToolkit.Analysis.Routes;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Bot;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed class PlayCommand : Command<PlaySettings>
{
    public override int Execute(PlaySettings settings, CancellationToken cancellationToken)
    {
        var objects = ObjectTable.Load(Path.Combine(settings.Game, "objects.res"));
        var table = GameTable.LoadCommon(settings.Game);
        var reports = new List<PlayReport>();
        var output = new Table().AddColumns("Campaign", "Completed levels", "Preparation", "Play", "Outcome");
        foreach (var campaign in settings.Campaign is null ? GameType.Originals : [settings.Campaign.Value])
        {
            cancellationToken.ThrowIfCancellationRequested();
            var clock = Stopwatch.StartNew();
            var levels = new List<RouteAnalysis>();
            foreach (var level in campaign.Levels.Skip(settings.Start - 1))
            {
                string path = Path.Combine(settings.Game, level.MapPath);
                var map = MapResourceBuilder.Load(path);
                levels.Add(RouteAnalyzer.Analyze(level, map, LevelScriptReader.Read(Path.ChangeExtension(path, ".lgc"), objects.ScriptVersion), objects)
                    ?? throw new InvalidDataException($"Could not find a route in level '{level}'."));
            }

            var rewards = table.GetArray(GameTable.GetLevelMoneyName(campaign));
            int cash = settings.Money ?? CampaignState.StartingMoney + (settings.Start > 1 ? rewards[settings.Start - 1] : 0);
            var initial = CampaignState.CreateInitial(cash);
            double preparation = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var result = new Playthrough(settings.Game, objects, table).PlayCampaign(levels, rewards.Skip(settings.Start).ToArray(), settings.Seed, initial);
            double play = clock.Elapsed.TotalMilliseconds;
            reports.Add(new PlayReport(campaign.ToString(), settings.Start, initial, preparation, play, result.Levels.Select(LevelReport.FromPlaythrough).ToArray(), result.State, result.IsCompleted));
            output.AddRow(campaign.ToString(), $"{result.Levels.Count(level => level.Survived)}/{levels.Count}", $"{preparation / 1000:F3}s",
                $"{play / 1000:F3}s", result.IsCompleted ? "completed" : $"stopped at level {settings.Start + result.Levels.Count - 1}");
        }

        AnsiConsole.Write(output);

        if (settings.Out is not null)
        {
            File.WriteAllText(settings.Out, JsonSerializer.Serialize(reports, PlayJsonContext.Default.ListPlayReport));
        }

        return reports.All(report => report.IsCompleted) ? 0 : 1;
    }
}
