using ASToolkit.Formats;
using Spectre.Console;

namespace ASToolkit.Cli.Commands;

internal sealed class InspectObjectCommand : Command<InspectObjectSettings>
{
    private const int MaxLinkDepth = 8;

    public override int Execute(InspectObjectSettings settings, CancellationToken cancellationToken)
    {
        var objects = ObjectTable.Load(Path.Combine(settings.Game, "objects.res"));
        var id = (KnownObject)settings.Id;
        if (!objects.Contains(id))
        {
            AnsiConsole.MarkupLine($"[red]Could not find object {settings.Id}.[/]");
            return 1;
        }

        ref readonly var obj = ref objects[id];

        var table = new Table().HideHeaders().AddColumns("Field", "Value");
        table.AddRow("id", $"{settings.Id} {Markup.Escape(objects.GetName(id))}");
        table.AddRow("file", Markup.Escape(objects.GetPath(id)));
        table.AddRow("type", obj.SpriteType.ToString());
        table.AddRow("class", $"{(int)obj.SpriteClass} {obj.SpriteClass}");
        table.AddRow("properties", obj.Properties.ToString());
        table.AddRow("move mask", $"0x{obj.MoveMask:X}");
        table.AddRow("size", $"{obj.Size.X} x {obj.Size.Y} x {obj.Size.Z}");
        table.AddRow("scale", $"{obj.Scale.X} x {obj.Scale.Y} x {obj.Scale.Z}");
        table.AddRow("hit points", obj.MaxHp.ToString());
        table.AddRow("climb, drop", $"{obj.StepHeight}, {obj.DropHeight}");
        table.AddRow("directions", obj.Directions.ToString());
        table.AddRow("gamma", $"{obj.Gamma.Red} {obj.Gamma.Green} {obj.Gamma.Blue} {obj.Gamma.Alpha}");
        for (int state = 0; state < GameObject.StateCount; state++)
        {
            if (obj.FrameCounts[state] != 0 || obj.FrameDurations[state] != 0)
            {
                table.AddRow($"state {state} {(SpriteAnimation)state}", $"{obj.FrameCounts[state]} frames, duration {obj.FrameDurations[state]}");
            }
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[bold]link chain[/]");
        var currentId = id;
        bool isBlocking = false;
        bool hasPlayer = objects.Contains(KnownObject.SequelPlayer);
        for (int depth = 0; depth < MaxLinkDepth; depth++)
        {
            ref readonly var current = ref objects[currentId];
            bool isBlockingHere = current.IsSolid || (objects.IsAlienShooter2 && hasPlayer && current.Blocks(in objects[KnownObject.SequelPlayer]));
            isBlocking |= isBlockingHere;
            AnsiConsole.MarkupLine($"  {(int)currentId} {Markup.Escape(objects.GetName(currentId))}{(isBlockingHere ? " [yellow]blocks[/]" : "")}");
            if (current.Link == 0 || !objects.Contains(current.Link))
            {
                break;
            }

            AnsiConsole.MarkupLine($"    offset ({current.LinkOffset.X}, {current.LinkOffset.Y}, {current.LinkOffset.Z})");
            currentId = current.Link;
        }

        AnsiConsole.MarkupLine($"blocks the player: {(isBlocking ? "[yellow]yes[/]" : "no")}");
        return 0;
    }
}
