using System.Drawing;
using System.Runtime.InteropServices;

namespace ASToolkit.Generation.Grammar;

internal sealed class Part
{
    public Part(Label id, int number, Rule rule)
    {
        Id = id;
        Number = number;
        Rule = rule;
    }

    public Label Id { get; }

    public int Number { get; }

    public Rule Rule { get; set; }

    public List<Rectangle> Rects { get; set; } = [];

    public ReadOnlySpan<Rectangle> RectSpan => CollectionsMarshal.AsSpan(Rects);

    public int Depth { get; init; }
}
