using System.Numerics;
using System.Text.Json;
using ASToolkit.Analysis.Navigation;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Bot;
using ASToolkit.Bot.Rendering;
using ASToolkit.Cli.Analysis;
using ASToolkit.Formats;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed partial class AnalyzeCommand : LevelCommand<AnalyzeSettings>
{
    private static readonly PngEncoder FastPng = new() { CompressionLevel = PngCompressionLevel.BestSpeed };

    public override int Execute(AnalyzeSettings settings, CancellationToken cancellationToken)
    {
        var objects = ObjectTable.Load(Path.Combine(settings.Game, "objects.res"));
        string[] maps = GetMaps(settings.Maps, settings.Levels);
        Directory.CreateDirectory(settings.Out);
        var reports = new RouteReport?[maps.Length];
        string?[] problems = new string?[maps.Length];
        string?[] images = new string?[maps.Length];
        bool[] noScript = new bool[maps.Length];
        
        AnsiConsole.Status().Start("Analyzing the levels", _ => Parallel.For(0, maps.Length, CreateParallelOptions(cancellationToken), i =>
        {
            (string mapPath, string scriptPath) = Locate(settings, maps[i]);
            if (!File.Exists(mapPath))
            {
                problems[i] = "missing";
                return;
            }

            var file = MapResourceBuilder.Load(mapPath);
            noScript[i] = !File.Exists(scriptPath);
            var script = LevelScriptReader.Read(settings.Game, scriptPath, objects.ScriptVersion);
            var map = Playthrough.LoadMap(settings.Game, objects, mapPath);
            var grid = new WalkGrid(map);
            bool hasRoute = RouteAnalysis.TryCreate(grid, new PathSearch(grid), file, script, IdentifyLevel(maps[i], settings.Levels), out var analysis);

            string? image = null;
            if (!settings.ShouldSkipImages)
            {
                image = (settings.Levels is null ? "" : "gen_") + Path.ChangeExtension(maps[i], null).Replace('/', '_').Replace('\\', '_') + ".png";
                images[i] = image;
                using var rendered = MapImage.RenderMap(map, settings.Scale);
                if (hasRoute)
                {
                    DrawRoute(rendered, analysis!, script);
                }

                rendered.Image.SaveAsPng(Path.Combine(settings.Out, image), FastPng);
            }

            if (!hasRoute)
            {
                problems[i] = "no route";
                return;
            }

            reports[i] = ToReport(maps[i], settings.Levels is not null, image, analysis!, grid);
        }));

        var table = new Table().AddColumns("Map", "Tour", "Objectives", "Image");
        for (int mapIndex = 0; mapIndex < maps.Length; mapIndex++)
        {
            var report = reports[mapIndex];
            string? image = images[mapIndex];
            table.AddRow(Markup.Escape(maps[mapIndex]), report is null ? $"[red]{problems[mapIndex]}[/]" : $"{report.TourPixels} px", report is null ? "" : $"{report.Objectives.Count}",
                image is null ? "" : Markup.Escape(image));
        }

        AnsiConsole.Write(table);
        foreach (int mapIndex in Enumerable.Range(0, maps.Length).Where(i => noScript[i]))
        {
            AnsiConsole.MarkupLine($"[yellow]There is no .lgc script next to {Markup.Escape(maps[mapIndex])}. Its gates, blackout and checkpoints are left out.[/]");
        }

        string json = Path.Combine(settings.Out, settings.Levels is null ? "routes.json" : "routes_generated.json");
        File.WriteAllText(json, JsonSerializer.Serialize(reports.OfType<RouteReport>().ToArray(), AnalyzeJsonContext.Default.RouteReportArray));
        AnsiConsole.MarkupLine($"Wrote [green]{Markup.Escape(json)}[/].");
        return problems.All(p => p is null) ? 0 : 1;
    }

    private static (string Map, string Script) Locate(AnalyzeSettings settings, string map)
    {
        string script = Path.ChangeExtension(map, ".lgc");
        return settings.Levels is null
            ? (Path.Combine(settings.Game, "Maps", map), Path.Combine(settings.Game, "Maps", script))
            : (Path.Combine(settings.Levels, map), Path.Combine(settings.Levels, script));
    }

    private static int[] MeasureWalks(WalkGrid grid, PathSearch search, IEnumerable<Vector2> sources, IReadOnlyList<RouteElement> elements)
    {
        int[] cells = sources
            .Select(point => grid.FindPassableCell(point, WalkGrid.CellSize * 8, ClosedGates.None))
            .Where(cell => cell >= 0)
            .ToArray();

        search.SearchFrom(cells, ClosedGates.None);

        int[] walks = new int[elements.Count];
        for (int i = 0; i < walks.Length; i++)
        {
            int steps = search.GetSteps(grid.FindPassableCell(elements[i].Position, WalkGrid.CellSize * 8, ClosedGates.None));
            walks[i] = steps >= 0 ? steps * WalkGrid.CellSize : -1;
        }

        return walks;
    }

    private static RouteReport ToReport(string map, bool generated, string? image, RouteAnalysis a, WalkGrid grid)
    {
        var search = new PathSearch(grid);
        int[] distances = MeasureWalks(grid, search, [a.Start], a.Elements);
        int[] depths = MeasureWalks(grid, search, a.Legs.SelectMany(leg => leg.Points), a.Elements);
        var elements = a.Elements.Select((e, i) => new ElementReport(e.Kind, (int)e.Id, (int)e.Position.X, (int)e.Position.Y, e.IsHidden, e.Kind == ElementKind.Crate ? (int)e.Item : 0, MathF.Round(e.Progress, 4), distances[i], depths[i],
            e.Trigger is null ? [] : [e.Trigger.Value.Center.X, e.Trigger.Value.Center.Y, e.Trigger.Value.Radius])).ToArray();
        int[][] tour = a.Legs
            .SelectMany(leg => leg.Points)
            .Select(p => new[] { (int)MathF.Round(p.X), (int)MathF.Round(p.Y) })
            .ToArray();

        return new RouteReport(map, generated, image, (int)a.Legs.Sum(leg => leg.Pixels), a.Legs, a.Objectives, elements, tour);
    }
}
